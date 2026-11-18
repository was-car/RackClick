using System.Data;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Native mutations exercise the capture component, not command semantics or HTTP.
public sealed class CompensationJournalEvidenceRepositoryTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static Guid Fixture(string name)
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(Environment.GetEnvironmentVariable("RACKCLICK_GROUP_REPOSITORY_FIXTURE")
            ??throw new InvalidOperationException("Private synthetic fixture required")));return doc.RootElement.GetProperty(name).GetGuid();
    }
    private static async Task<NpgsqlConnection> Open()
    {
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")
            ??throw new InvalidOperationException("Isolated native journal database required"));await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT NOT rolsuper AND current_user<>pg_get_userbyid(datdba) AND NOT has_schema_privilege(current_user,'public','CREATE') FROM pg_roles CROSS JOIN pg_database WHERE rolname=current_user AND datname=current_database()",db);
        Assert.True((bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]args)
    {await using var query=new NpgsqlCommand(sql,db,tx);foreach(var(n,v)in args)query.Parameters.AddWithValue(n,v);return await query.ExecuteScalarAsync(Ct);}
    private static Task<CompensationJournalCapture> Begin(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,Guid request,string command="ports.update")=>
        CompensationJournalEvidenceRepository.BeginAsync(db,tx,Fixture("house"),Fixture("customer"),Fixture("actor"),request,operation,command,Ct);
    private static Task NoAnchors(Guid _,CancellationToken ct){ct.ThrowIfCancellationRequested();return Task.CompletedTask;}
    private static async Task Receipt(NpgsqlConnection db,NpgsqlTransaction tx,Guid operation,Guid request,string command="ports.update")
    {
        await Scalar(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
           VALUES(@op,@h,@a,@q,@action,@d,jsonb_build_object('customerId',@c,'revision',1,'data','{}'::jsonb),
             jsonb_build_object('customerId',@c,'revision',2,'data','{}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
           VALUES(@h,@a,@q,repeat('A',64),jsonb_build_object('customerId',@c,'revision',2,'requestId',@q,'operationId',@op,'result',jsonb_build_object('resourceId',@d)));
          """,("op",operation),("q",request),("h",Fixture("house")),("a",Fixture("actor")),("c",Fixture("customer")),("d",Fixture("device")),("action","inventory."+command));
    }
    private static async Task<CompensationJournalEvidencePublication> Capture(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        var op=Guid.NewGuid();var q=Guid.NewGuid();var draft=await Begin(db,tx,op,q);
        await Scalar(db,tx,"UPDATE inventory_port SET label='Journal Ω' WHERE id=@p",("p",Fixture("port")));await Receipt(db,tx,op,q);
        return await CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,Fixture("device"),1,2,NoAnchors,Ct);
    }
    [Fact]
    public async Task CaptureCommitsThirtySixFramesAndVerifiesInANewTransaction()
    {
        CompensationJournalEvidencePublication publication;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {
            publication=await Capture(db,tx);Assert.Equal(36,publication.Document.Sections.Count);
            Assert.Equal(1L,publication.Document.Sections.Single(s=>s.Context.Section=="before.inventory_port").Context.RowCount);
            Assert.Equal(1L,publication.Document.Sections.Single(s=>s.Context.Section=="after.inventory_port").Context.RowCount);
            await tx.CommitAsync(Ct);
        }
        await using var reopened=await Open();await using var read=await reopened.BeginTransactionAsync(Ct);
        var actual=await CompensationJournalEvidenceRepository.VerifyAsync(reopened,read,publication.Identity,Ct);
        Assert.Equal(publication.Identity,actual.Identity);Assert.Equal(publication.Document.RootSha256,actual.Document.RootSha256);
    }
    [Fact]
    public async Task ForeignIdentityCannotReadAnOwnRoot()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var result=await Capture(db,tx);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalEvidenceRepository.VerifyAsync(db,tx,result.Identity with{ActorId=Guid.NewGuid()},Ct));Assert.Equal(404,error.Status);
        Assert.Equal(result.Document.RootSha256,(await CompensationJournalEvidenceRepository.VerifyAsync(db,tx,result.Identity,Ct)).Document.RootSha256);
    }
    [Fact]
    public async Task MissingReceiptRollsBackTheOriginalMutationAndPreservesCallerTransaction()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var op=Guid.NewGuid();var q=Guid.NewGuid();
        string original=(string)(await Scalar(db,tx,"SELECT label FROM inventory_port WHERE id=@p",("p",Fixture("port"))))!;
        var draft=await Begin(db,tx,op,q);await Scalar(db,tx,"UPDATE inventory_port SET label='Must roll back' WHERE id=@p",("p",Fixture("port")));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,Fixture("device"),1,2,NoAnchors,Ct));Assert.Equal(404,error.Status);
        Assert.Equal(original,await Scalar(db,tx,"SELECT label FROM inventory_port WHERE id=@p",("p",Fixture("port"))));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_journal_event WHERE operation_id=@op",("op",op)));
        Assert.Equal("",await Scalar(db,tx,"SELECT coalesce(current_setting('rackclick.compensation_journal_context',true),'')"));
    }
    [Fact]
    public async Task ContextCaptureFailureRollsBackRowsReceiptAndRootTogether()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var op=Guid.NewGuid();var q=Guid.NewGuid();var draft=await Begin(db,tx,op,q);
        await Scalar(db,tx,"UPDATE inventory_port SET label='Rollback callback' WHERE id=@p",("p",Fixture("port")));await Receipt(db,tx,op,q);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,Fixture("device"),1,2,(_,_)=>throw new InvalidOperationException("forced context failure"),Ct));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM audit_event WHERE id=@op",("op",op)));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_journal_rows_document WHERE evidence_id=@op",("op",op)));
        Assert.Equal(1,await Scalar(db,tx,"SELECT 1"));
    }
    [Fact]
    public async Task NestedCaptureIsRejectedWithoutDestroyingTheOuterDraft()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var op=Guid.NewGuid();var q=Guid.NewGuid();var draft=await Begin(db,tx,op,q);
        var error=await Assert.ThrowsAsync<DomainError>(()=>Begin(db,tx,Guid.NewGuid(),Guid.NewGuid()));Assert.Equal(409,error.Status);
        await CompensationJournalEvidenceRepository.AbortAsync(db,tx,draft,Ct);Assert.Equal("",await Scalar(db,tx,"SELECT current_setting('rackclick.compensation_journal_context',true)"));
        Assert.Equal(1,await Scalar(db,tx,"SELECT 1"));
    }
    [Fact]
    public async Task PreCancelledCompletionStillRollsBackTheCaptureSavepoint()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var op=Guid.NewGuid();var q=Guid.NewGuid();var draft=await Begin(db,tx,op,q);
        await Scalar(db,tx,"UPDATE inventory_port SET label='Cancelled' WHERE id=@p",("p",Fixture("port")));await Receipt(db,tx,op,q);
        using var stopped=new CancellationTokenSource();await stopped.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,Fixture("device"),1,2,NoAnchors,stopped.Token));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM audit_event WHERE id=@op",("op",op)));Assert.Equal(1,await Scalar(db,tx,"SELECT 1"));
    }
    [Fact]
    public async Task UnloggedChangeAfterTheCapturedEffectIsRejectedBeforeSeal()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var op=Guid.NewGuid();var q=Guid.NewGuid();var draft=await Begin(db,tx,op,q);
        await Scalar(db,tx,"UPDATE inventory_port SET label='Captured' WHERE id=@p",("p",Fixture("port")));
        var context=(string)(await Scalar(db,tx,"SELECT current_setting('rackclick.compensation_journal_context')"))!;
        await Scalar(db,tx,"SELECT set_config('rackclick.compensation_journal_context','',true)");
        await Scalar(db,tx,"UPDATE inventory_port SET label='Unlogged later change' WHERE id=@p",("p",Fixture("port")));
        await Scalar(db,tx,"SELECT set_config('rackclick.compensation_journal_context',@value,true)",("value",context));await Receipt(db,tx,op,q);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,Fixture("device"),1,2,NoAnchors,Ct));Assert.Equal(422,error.Status);
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM audit_event WHERE id=@op",("op",op)));
    }
    [Fact]
    public async Task SuccessfulSealKeepsTheJournalFenceUntilCommit()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var result=await Capture(db,tx);
        Assert.NotEqual("",await Scalar(db,tx,"SELECT current_setting('rackclick.compensation_journal_context')"));
        await tx.SaveAsync("after_seal",Ct);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>Scalar(db,tx,"UPDATE inventory_port SET label='Too late' WHERE id=@p",("p",Fixture("port"))));Assert.Equal("23514",error.SqlState);
        await tx.RollbackAsync("after_seal",Ct);await tx.ReleaseAsync("after_seal",Ct);await tx.CommitAsync(Ct);
        await using var next=await db.BeginTransactionAsync(Ct);Assert.Equal("",await Scalar(db,next,"SELECT current_setting('rackclick.compensation_journal_context')"));
        Assert.Equal(result.Document.RootSha256,(await CompensationJournalEvidenceRepository.VerifyAsync(db,next,result.Identity,Ct)).Document.RootSha256);
    }
    [Fact]
    public async Task LargeNativeRowStreamsWithoutTheLegacyEightMiBCeiling()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var op=Guid.NewGuid();var q=Guid.NewGuid();var draft=await Begin(db,tx,op,q,"connections.update");
        string note=new('x',9*1024*1024);note+=" 😀 Ω 東京";
        await Scalar(db,tx,"UPDATE inventory_connection SET note=@note WHERE id=@id",("note",note),("id",Fixture("connection")));await Receipt(db,tx,op,q,"connections.update");
        var result=await CompensationJournalEvidenceRepository.CompleteAsync(db,tx,draft,Fixture("device"),1,2,NoAnchors,Ct);
        var frame=result.Document.Sections.Single(s=>s.Context.Section=="after.inventory_connection");Assert.True(frame.ByteLength>8*1024*1024);Assert.True(frame.PartCount>128);
        Assert.Equal(note,await Scalar(db,tx,"SELECT row_data->>'note' FROM inventory_compensation_journal_rows_row WHERE evidence_id=@op AND phase='after' AND table_name='inventory_connection'",("op",op)));
    }
    [Theory]
    [InlineData("operations.compensate")]
    [InlineData("operations.redo")]
    [InlineData("device.update ")]
    public async Task ControlOrUnknownCommandsCannotStartOriginalCapture(string command)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Assert.ThrowsAsync<DomainError>(()=>Begin(db,tx,Guid.NewGuid(),Guid.NewGuid(),command));Assert.Equal(1,await Scalar(db,tx,"SELECT 1"));
    }
    [Fact]
    public async Task RepeatableReadIsRejectedBeforeChangingContext()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(IsolationLevel.RepeatableRead,Ct);
        var error=await Assert.ThrowsAsync<DomainError>(()=>Begin(db,tx,Guid.NewGuid(),Guid.NewGuid()));Assert.Equal(409,error.Status);
        Assert.Equal("",await Scalar(db,tx,"SELECT coalesce(current_setting('rackclick.compensation_journal_context',true),'')"));
    }
}

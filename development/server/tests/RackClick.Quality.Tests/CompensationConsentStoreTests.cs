using System.Diagnostics;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Runner supplies a new isolated PG17 database with the component SQL applied.
// Owner is used only for deliberate expiry/corruption/lock fixtures, never runtime grants.
public sealed class CompensationConsentStoreTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static string Hash(char value)=>new(value,64);
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        var key=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Isolated consent fixture required"));
        await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[]values)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);foreach(var (name,value)in values)command.Parameters.AddWithValue(name,value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<CompensationConsentContext> Context(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        Guid house,actor;
        await using(var command=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1",db,tx))
        await using(var row=await command.ExecuteReaderAsync(Ct)){Assert.True(await row.ReadAsync(Ct));house=row.GetGuid(0);actor=row.GetGuid(1);}
        var context=new CompensationConsentContext(house,Guid.NewGuid(),actor,Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Hash('a'),"undoV2",2,
            Guid.NewGuid(),Hash('b'),Hash('c'),Hash('d'),Hash('e'));
        await Scalar(db,tx,"INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@customer,@house,'Synthetic consent fixture',2) RETURNING id",("customer",context.CustomerId),("house",house));
        await Receipt(db,tx,context,Guid.NewGuid(),context.OriginalOperationId,1);
        await Receipt(db,tx,context,Guid.NewGuid(),context.CausalOperationId,2);
        return context;
    }
    private static async Task Receipt(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext context,Guid request,Guid operation,long revision=3)
    {
        await Scalar(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@op,@h,@actor,@request,'fixture.consent',@resource,
              jsonb_build_object('customerId',@c,'revision',@prior),jsonb_build_object('customerId',@c,'revision',@revision));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@actor,@request,repeat('f',64),jsonb_build_object('customerId',@c,'requestId',@request,'operationId',@op,'revision',@revision));
          """,("op",operation),("h",context.SystemhausId),("actor",context.ActorId),("request",request),("resource",context.ResourceId),
          ("c",context.CustomerId),("prior",revision-1),("revision",revision));
    }
    private static CompensationConsentAcknowledgement Ack(CompensationConsentPreview p,CompensationConsentContext c,IReadOnlyCollection<Guid>? ports=null)
        =>new(p.PreviewId,c.ExpectedRevision,true,ports??p.ReservedPortIds,p.ReservedPortIds.Count!=0);
    private static async Task<(CompensationConsentContext Context,CompensationConsentPreview Preview,CompensationConsentIssued Consent)> Issued(Guid[]? reserved=null)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var context=await Context(db,tx);
        var preview=await CompensationConsentStore.IssuePreviewAsync(db,tx,context,reserved??[],Ct);
        var consent=await CompensationConsentStore.AcknowledgeAsync(db,tx,context,Ack(preview,context),Ct);await tx.CommitAsync(Ct);
        return(context,preview,consent);
    }
    private static async Task Reject(int status,Func<Task> action)
    {var error=await Assert.ThrowsAsync<DomainError>(action);Assert.Equal(status,error.Status);Assert.DoesNotContain("Session",error.Message,StringComparison.OrdinalIgnoreCase);}
    private static async Task Expire(Guid preview,Guid? consent=null,bool almost=false)
    {
        // Use owner solely to advance stored issuance into the past while preserving 300s TTL.
        await using var owner=await Open(true);await using var tx=await owner.BeginTransactionAsync(Ct);
        var expiry=(DateTime)(await Scalar(owner,tx,almost?"SELECT clock_timestamp()+interval '450 milliseconds'":"SELECT clock_timestamp()-interval '1 second'"))!;
        await Scalar(owner,tx,"UPDATE inventory_compensation_preview SET issued_at=@expires-interval '300 seconds',expires_at=@expires WHERE preview_id=@id RETURNING preview_id",("expires",expiry),("id",preview));
        if(consent.HasValue)await Scalar(owner,tx,"UPDATE inventory_compensation_consent SET acknowledged_at=@expires-interval '1 second',expires_at=@expires WHERE consent_id=@id RETURNING consent_id",("expires",expiry),("id",consent.Value));
        await tx.CommitAsync(Ct);
    }
    [Fact]
    public async Task PreviewAcknowledgementUseAndReceiptCommitTogetherWithoutExtendingTtl()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var context=await Context(db,tx);Guid[] ports=[Guid.NewGuid(),Guid.NewGuid()];
        var p=await CompensationConsentStore.IssuePreviewAsync(db,tx,context,ports,Ct);Assert.Equal(TimeSpan.FromSeconds(300),p.ExpiresAtUtc-p.IssuedAtUtc);
        Assert.Equal(DateTimeKind.Utc,p.IssuedAtUtc.Kind);Assert.Equal(DateTimeKind.Utc,p.ExpiresAtUtc.Kind);Assert.Equal(ports.Order(),p.ReservedPortIds.Order());
        var ack=await CompensationConsentStore.AcknowledgeAsync(db,tx,context,Ack(p,context,[ports[1],ports[0]]),Ct);Assert.Equal(p.ExpiresAtUtc,ack.ExpiresAtUtc);
        Guid request=Guid.NewGuid(),operation=Guid.NewGuid();await Receipt(db,tx,context,request,operation);
        await CompensationConsentStore.ConsumeAsync(db,tx,context,ack.ConsentId,request,operation,Hash('f'),Ct);
        await CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,context,ack.ConsentId,request,operation,Ct);await tx.CommitAsync(Ct);
        await using var other=await Open();Assert.Equal(1L,await Scalar(other,null,"SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",ack.ConsentId)));
    }
    [Fact]
    public async Task UncommittedPreviewIsInvisibleAndRollbackDoesNotPublishIt()
    {
        Guid preview;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {var context=await Context(db,tx);preview=(await CompensationConsentStore.IssuePreviewAsync(db,tx,context,[],Ct)).PreviewId;
         await using var other=await Open();Assert.Equal(0L,await Scalar(other,null,"SELECT count(*) FROM inventory_compensation_preview WHERE preview_id=@id",("id",preview)));await tx.RollbackAsync(Ct);}
        await using var check=await Open();Assert.Equal(0L,await Scalar(check,null,"SELECT count(*) FROM inventory_compensation_preview WHERE preview_id=@id",("id",preview)));
    }
    [Fact]
    public async Task AckRequiresExactReservedSetAndBothAcknowledgements()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);Guid[] ports=[Guid.NewGuid(),Guid.NewGuid()];
        var p=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,ports,Ct);var good=Ack(p,c);
        foreach(var bad in new[]{good with{ReservedPortIds=[]},good with{ReservedPortIds=[ports[0]]},good with{ReservedPortIds=[ports[0],ports[0]]},
            good with{ReservedPortIds=[ports[0],ports[1],Guid.NewGuid()]},good with{AcknowledgedImpact=false},good with{AcknowledgedReserved=false}})
            await Reject(422,()=>CompensationConsentStore.AcknowledgeAsync(db,tx,c,bad,Ct));
        Assert.NotEqual(Guid.Empty,(await CompensationConsentStore.AcknowledgeAsync(db,tx,c,good,Ct)).ConsentId);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task EmptyReservedSetMustNotClaimBlanketAcknowledgement()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);var p=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,[],Ct);
        await Reject(422,()=>CompensationConsentStore.AcknowledgeAsync(db,tx,c,Ack(p,c)with{AcknowledgedReserved=true},Ct));
        Assert.NotEqual(Guid.Empty,(await CompensationConsentStore.AcknowledgeAsync(db,tx,c,Ack(p,c),Ct)).ConsentId);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ActorCustomerHouseSessionAndEpochDoNotRevealForeignPreview()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);var p=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,[],Ct);
        foreach(var wrong in new[]{c with{ActorId=Guid.NewGuid()},c with{CustomerId=Guid.NewGuid()},c with{SystemhausId=Guid.NewGuid()},c with{SessionBindingSha256=Hash('9')},c with{Epoch=Guid.NewGuid()}})
            await Reject(404,()=>CompensationConsentStore.AcknowledgeAsync(db,tx,wrong,Ack(p,c),Ct));
        Assert.NotNull(await CompensationConsentStore.AcknowledgeAsync(db,tx,c,Ack(p,c),Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task OwnPreviewRejectsDifferentCandidateEvidenceImpactResourceCausalAndDirection()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);var p=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,[],Ct);
        foreach(var wrong in new[]{c with{OriginalOperationId=Guid.NewGuid()},c with{CausalOperationId=Guid.NewGuid()},c with{ResourceId=Guid.NewGuid()},
            c with{Direction="redoV2"},c with{ExpectedRevision=3},c with{EvidenceId=Guid.NewGuid()},c with{EvidenceRootSha256=Hash('0')},
            c with{CandidateSha256=Hash('1')},c with{ImpactSha256=Hash('2')},c with{ReservedStateSha256=Hash('3')}})
            await Reject(409,()=>CompensationConsentStore.AcknowledgeAsync(db,tx,wrong,Ack(p,c),Ct));
        await Reject(409,()=>CompensationConsentStore.AcknowledgeAsync(db,tx,c,Ack(p,c)with{ExpectedRevision=3},Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ContextAndReservedBoundsAreCheckedBeforeCreatingRecords()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);
        foreach(var wrong in new[]{c with{Direction="UNDO"},c with{EvidenceRootSha256=Hash('A')},c with{SessionBindingSha256="secret"},
            c with{ExpectedRevision=0},c with{ActorId=Guid.Empty},c with{Epoch=Guid.Empty},c with{EvidenceId=Guid.Empty}})
            await Reject(422,()=>CompensationConsentStore.IssuePreviewAsync(db,tx,wrong,[],Ct));
        var id=Guid.NewGuid();foreach(var bad in new[]{new[]{Guid.Empty},new[]{id,id},Enumerable.Range(0,9217).Select(_=>Guid.NewGuid()).ToArray()})
            await Reject(422,()=>CompensationConsentStore.IssuePreviewAsync(db,tx,c,bad,Ct));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_preview WHERE customer_id=@id",("id",c.CustomerId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task FullNineThousandTwoHundredSixteenReservedIdsAreAcceptedWithoutTruncation()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);var ports=Enumerable.Range(0,9216).Select(_=>Guid.NewGuid()).ToArray();
        var p=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,ports,Ct);Assert.Equal(9216,p.ReservedPortIds.Count);
        var ack=await CompensationConsentStore.AcknowledgeAsync(db,tx,c,Ack(p,c,ports.Reverse().ToArray()),Ct);
        Assert.NotEqual(Guid.Empty,ack.ConsentId);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiredPreviewCannotBeAcknowledgedAndAckNeverRenewsTheClock()
    {
        CompensationConsentContext c;CompensationConsentPreview p;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {c=await Context(db,tx);p=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,[],Ct);await tx.CommitAsync(Ct);}
        await Expire(p.PreviewId);await using var check=await Open();await using var read=await check.BeginTransactionAsync(Ct);
        await Reject(409,()=>CompensationConsentStore.AcknowledgeAsync(check,read,c,Ack(p,c),Ct));
        Assert.Equal(0L,await Scalar(check,read,"SELECT count(*) FROM inventory_compensation_consent WHERE preview_id=@id",("id",p.PreviewId)));await read.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiredConsentCannotBeConsumed()
    {
        var f=await Issued();await Expire(f.Preview.PreviewId,f.Consent.ConsentId);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Reject(409,()=>CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,Guid.NewGuid(),Guid.NewGuid(),Hash('f'),Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RollbackOfFirstUseLeavesTheConsentAvailableToAnotherRequest()
    {
        var f=await Issued();
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {await CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,Guid.NewGuid(),Guid.NewGuid(),Hash('f'),Ct);await tx.RollbackAsync(Ct);}
        await using var second=await Open();await using var commit=await second.BeginTransactionAsync(Ct);Guid request=Guid.NewGuid(),operation=Guid.NewGuid();
        await CompensationConsentStore.ConsumeAsync(second,commit,f.Context,f.Consent.ConsentId,request,operation,Hash('f'),Ct);await Receipt(second,commit,f.Context,request,operation);
        await CompensationConsentStore.ValidateBeforeCommitAsync(second,commit,f.Context,f.Consent.ConsentId,request,operation,Ct);await commit.CommitAsync(Ct);
    }
    [Fact]
    public async Task AlreadyUsedConsentIsRejectedEvenByTheSameRequestBecauseReplayBelongsToCaller()
    {
        var f=await Issued();Guid request=Guid.NewGuid(),operation=Guid.NewGuid();
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {await CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,request,operation,Hash('f'),Ct);await Receipt(db,tx,f.Context,request,operation);await tx.CommitAsync(Ct);}
        await using var again=await Open();await using var retry=await again.BeginTransactionAsync(Ct);
        await Reject(409,()=>CompensationConsentStore.ConsumeAsync(again,retry,f.Context,f.Consent.ConsentId,request,operation,Hash('f'),Ct));
        Assert.Equal(1L,await Scalar(again,retry,"SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",f.Consent.ConsentId)));await retry.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ConcurrentDistinctRequestsHaveOnlyOneWinner()
    {
        var f=await Issued();await using var first=await Open();await using var a=await first.BeginTransactionAsync(Ct);
        Guid request=Guid.NewGuid(),operation=Guid.NewGuid();await CompensationConsentStore.ConsumeAsync(first,a,f.Context,f.Consent.ConsentId,request,operation,Hash('f'),Ct);
        await using var second=await Open();await using var b=await second.BeginTransactionAsync(Ct);int pid=(int)(await Scalar(second,b,"SELECT pg_backend_pid()"))!;
        var waiting=CompensationConsentStore.ConsumeAsync(second,b,f.Context,f.Consent.ConsentId,Guid.NewGuid(),Guid.NewGuid(),Hash('f'),Ct);
        await WaitForLock(pid);await Receipt(first,a,f.Context,request,operation);await a.CommitAsync(Ct);
        await Reject(409,()=>waiting);await b.RollbackAsync(Ct);
        Assert.Equal(1L,await Scalar(second,null,"SELECT count(*) FROM inventory_compensation_consent_use WHERE consent_id=@id",("id",f.Consent.ConsentId)));
    }
    private static async Task WaitForLock(int pid)
    {
        await using var owner=await Open();var watch=Stopwatch.StartNew();
        while(watch.Elapsed<TimeSpan.FromSeconds(5))
        {if(await Scalar(owner,null,"SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE pid=@pid AND wait_event_type='Lock')",("pid",pid))is true)return;await Task.Delay(20,Ct);}
        Assert.Fail("Expected operation never waited for its row lock");
    }
    [Fact]
    public async Task ExpiryIsMeasuredAfterWaitingForTheConsentLock()
    {
        var f=await Issued();await Expire(f.Preview.PreviewId,f.Consent.ConsentId,almost:true);
        await using var owner=await Open(true);await using var hold=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,hold,"SELECT consent_id FROM inventory_compensation_consent WHERE consent_id=@id FOR UPDATE",("id",f.Consent.ConsentId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);int pid=(int)(await Scalar(db,tx,"SELECT pg_backend_pid()"))!;
        var waiting=CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,Guid.NewGuid(),Guid.NewGuid(),Hash('f'),Ct);await WaitForLock(pid);
        await Scalar(owner,hold,"SELECT pg_sleep(0.55)");await hold.CommitAsync(Ct);await Reject(409,()=>waiting);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiryIsRecheckedAfterMutationBeforeCommit()
    {
        var f=await Issued();await Expire(f.Preview.PreviewId,f.Consent.ConsentId,almost:true);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Guid request=Guid.NewGuid(),operation=Guid.NewGuid();
        await CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,request,operation,Hash('f'),Ct);
        await Receipt(db,tx,f.Context,request,operation);await Scalar(db,tx,"SELECT pg_sleep(0.55)");
        await Reject(409,()=>CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,f.Context,f.Consent.ConsentId,request,operation,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ConsumingWrongSessionContextOrRevalidatingWrongReceiptIsRejected()
    {
        var f=await Issued();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);Guid request=Guid.NewGuid(),operation=Guid.NewGuid();
        await Reject(404,()=>CompensationConsentStore.ConsumeAsync(db,tx,f.Context with{SessionBindingSha256=Hash('9')},f.Consent.ConsentId,request,operation,Hash('f'),Ct));
        await Reject(409,()=>CompensationConsentStore.ConsumeAsync(db,tx,f.Context with{ImpactSha256=Hash('9')},f.Consent.ConsentId,request,operation,Hash('f'),Ct));
        await CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,request,operation,Hash('f'),Ct);
        await Reject(409,()=>CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,f.Context,f.Consent.ConsentId,Guid.NewGuid(),operation,Ct));
        await CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,f.Context,f.Consent.ConsentId,request,operation,Ct);await tx.RollbackAsync(Ct);
    }
    [Theory]
    [InlineData("UPDATE inventory_compensation_preview SET direction=direction")]
    [InlineData("DELETE FROM inventory_compensation_consent")]
    [InlineData("UPDATE inventory_compensation_consent_use SET request_id=request_id")]
    public async Task RuntimeCannotRewriteConsentState(string sql)
    {
        var f=await Issued();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await tx.SaveAsync("denied",Ct);await using var command=new NpgsqlCommand(sql,db,tx);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync(Ct));Assert.Equal("42501",error.SqlState);await tx.RollbackAsync("denied",Ct);
        Assert.Equal(1L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_consent WHERE consent_id=@id",("id",f.Consent.ConsentId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task MissingReceiptPreventsCommitOfAUse()
    {
        var f=await Issued();await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await CompensationConsentStore.ConsumeAsync(db,tx,f.Context,f.Consent.ConsentId,Guid.NewGuid(),Guid.NewGuid(),Hash('f'),Ct);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>tx.CommitAsync(Ct));Assert.Equal("23503",error.SqlState);
    }
    [Fact]
    public async Task CancelledIssuanceDoesNotCreateARecord()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);using var stopped=new CancellationTokenSource();await stopped.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CompensationConsentStore.IssuePreviewAsync(db,tx,c,[],stopped.Token));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_preview WHERE customer_id=@id",("id",c.CustomerId)));await tx.RollbackAsync(Ct);
    }
}

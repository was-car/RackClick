using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Native COMPONENT tests, not inventory inverse/HTTP/replay or authorization tests.
// The runner supplies a fresh isolated database and a restricted SELECT/INSERT role.
public sealed class CompensationEvidenceConcurrencyTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static async Task<NpgsqlConnection> Open(CancellationToken ct)
    {
        var connection=Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")
            ?? throw new InvalidOperationException("New isolated component database required");
        var db=new NpgsqlConnection(connection);await db.OpenAsync(ct);
        await using var role=new NpgsqlCommand("""
          SELECT NOT r.rolsuper AND current_user<>pg_get_userbyid(d.datdba)
            AND NOT has_schema_privilege(current_user,'public','CREATE')
            AND current_setting('default_transaction_isolation')='read committed'
          FROM pg_roles r CROSS JOIN pg_database d
          WHERE r.rolname=current_user AND d.datname=current_database()
          """,db);
        Assert.True((bool)(await role.ExecuteScalarAsync(ct))!);
        return db;
    }
    private static async Task<CompensationEvidenceContext> Seed(NpgsqlConnection db,NpgsqlTransaction tx,Guid? existingCustomer=null)
    {
        Guid house,actor;
        await using(var command=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1",db,tx))
        await using(var row=await command.ExecuteReaderAsync(Ct))
        {Assert.True(await row.ReadAsync(Ct));house=row.GetGuid(0);actor=row.GetGuid(1);}
        var customer=existingCustomer??Guid.NewGuid();var operation=Guid.NewGuid();var request=Guid.NewGuid();var resource=Guid.NewGuid();
        if(existingCustomer is null)
        {
            await using var customerInsert=new NpgsqlCommand("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@id,@house,'Synthetic concurrency fixture',1)",db,tx);
            customerInsert.Parameters.AddWithValue("id",customer);customerInsert.Parameters.AddWithValue("house",house);
            await customerInsert.ExecuteNonQueryAsync(Ct);
        }
        await using var seed=new NpgsqlCommand("""
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@house,@actor,@request,@digest,'{}');
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@operation,@house,@actor,@request,'fixture.component-concurrency',@resource,'{}','{}');
          """,db,tx);
        foreach(var (name,value)in new[]{("house",house),("actor",actor),("request",request),("operation",operation),("resource",resource)})
            seed.Parameters.AddWithValue(name,value);
        seed.Parameters.AddWithValue("digest",new string('a',64));await seed.ExecuteNonQueryAsync(Ct);
        return new(Guid.NewGuid(),house,customer,actor,operation,request,resource,"device.editPortGroups","inventory48",1,2,new string('b',64),"beforePorts",1);
    }
    private static MemoryStream Input(string value)=>new(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new[]{value})));
    private static async Task ObserveLock(NpgsqlConnection observer,int pid,Task pending,CancellationToken ct)
    {
        var clock=Stopwatch.StartNew();
        while(clock.Elapsed<TimeSpan.FromSeconds(10))
        {
            Assert.False(pending.IsCompleted,"The second writer must wait for the first transaction's unique key");
            await using var query=new NpgsqlCommand("SELECT wait_event_type='Lock' FROM pg_stat_activity WHERE pid=@pid",observer);
            query.Parameters.AddWithValue("pid",pid);
            if(await query.ExecuteScalarAsync(ct)is true)return;
            await Task.Delay(20,ct);
        }
        Assert.Fail("No real PostgreSQL lock wait observed within the bounded probe");
    }
    private static async Task Settle(Task? task)
    {
        if(task is null)return;
        try{await task.WaitAsync(TimeSpan.FromSeconds(5),Ct);}catch(Exception){/* Cleanup only; original test failure remains. */}
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SameEvidenceKeyWaitsForRealLockThenPreservesCommitOrAllowsAbortedKey(bool firstCommits)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));var ct=deadline.Token;
        await using var seedDb=await Open(ct);CompensationEvidenceContext firstContext,secondContext;
        await using(var seed=await seedDb.BeginTransactionAsync(ct))
        {firstContext=await Seed(seedDb,seed);secondContext=(await Seed(seedDb,seed))with{EvidenceId=firstContext.EvidenceId};await seed.CommitAsync(ct);}
        await using var firstDb=await Open(ct);await using var secondDb=await Open(ct);await using var observer=await Open(ct);
        await using var firstTx=await firstDb.BeginTransactionAsync(ct);await using var secondTx=await secondDb.BeginTransactionAsync(ct);
        await using var gated=new GatedStream();await using var other=Input("second context");
        var first=CompensationEvidenceStore.WriteAsync(firstDb,firstTx,firstContext,gated,ct);
        Task<CompensationEvidenceManifest>? second=null;
        try
        {
            await gated.Blocked.WaitAsync(ct); // First part persisted, final manifest not published.
            await using(var early=await observer.BeginTransactionAsync(ct))
            {var missing=await Assert.ThrowsAsync<DomainError>(()=>CompensationEvidenceStore.VerifyAsync(observer,early,firstContext,ct));Assert.Equal(404,missing.Status);}
            second=CompensationEvidenceStore.WriteAsync(secondDb,secondTx,secondContext,other,ct);
            await ObserveLock(observer,secondDb.ProcessID,second,ct);
            gated.Release();var firstManifest=await first.WaitAsync(ct);
            if(firstCommits)await firstTx.CommitAsync(ct);else await firstTx.RollbackAsync(ct);
            if(firstCommits)
            {
                var rejected=await Assert.ThrowsAsync<DomainError>(()=>second);
                Assert.Equal(409,rejected.Status);Assert.Equal("compensation_evidence_exists",rejected.Code);
                await secondTx.CommitAsync(ct); // Its savepoint is rolled back, not its healthy caller transaction.
                await using var read=await observer.BeginTransactionAsync(ct);
                Assert.Equal(firstManifest,await CompensationEvidenceStore.VerifyAsync(observer,read,firstContext,ct));
                var hidden=await Assert.ThrowsAsync<DomainError>(()=>CompensationEvidenceStore.VerifyAsync(observer,read,secondContext,ct));Assert.Equal(404,hidden.Status);
            }
            else
            {
                var secondManifest=await second.WaitAsync(ct);await secondTx.CommitAsync(ct);
                await using var read=await observer.BeginTransactionAsync(ct);
                Assert.Equal(secondManifest,await CompensationEvidenceStore.VerifyAsync(observer,read,secondContext,ct));
                var hidden=await Assert.ThrowsAsync<DomainError>(()=>CompensationEvidenceStore.VerifyAsync(observer,read,firstContext,ct));Assert.Equal(404,hidden.Status);
            }
            await using var counts=new NpgsqlCommand("SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id AND section=@section",observer);
            counts.Parameters.AddWithValue("id",firstContext.EvidenceId);counts.Parameters.AddWithValue("section",firstContext.Section);
            Assert.Equal(1L,await counts.ExecuteScalarAsync(ct));
        }
        finally{gated.Release();await Settle(first);await Settle(second);}
    }

    [Fact]
    public async Task IndependentEvidenceKeysCanCommitWhileAnotherSectionIsStillProducing()
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));var ct=deadline.Token;
        await using var seedDb=await Open(ct);CompensationEvidenceContext a,b;
        await using(var seed=await seedDb.BeginTransactionAsync(ct))
        {a=await Seed(seedDb,seed);b=await Seed(seedDb,seed,a.CustomerId);await seed.CommitAsync(ct);}
        await using var dbA=await Open(ct);await using var dbB=await Open(ct);
        await using var txA=await dbA.BeginTransactionAsync(ct);await using var txB=await dbB.BeginTransactionAsync(ct);
        await using var source=new GatedStream();var writing=CompensationEvidenceStore.WriteAsync(dbA,txA,a,source,ct);
        try
        {
            await source.Blocked.WaitAsync(ct);await using var input=Input("independent key");
            var stored=await CompensationEvidenceStore.WriteAsync(dbB,txB,b,input,ct).WaitAsync(TimeSpan.FromSeconds(5),ct);
            await txB.CommitAsync(ct);Assert.False(writing.IsCompleted);
            source.Release();await writing.WaitAsync(ct);await txA.CommitAsync(ct);
            await using var read=await dbB.BeginTransactionAsync(ct);
            Assert.Equal(stored,await CompensationEvidenceStore.VerifyAsync(dbB,read,b,ct));
        }
        finally{source.Release();await Settle(writing);}
    }

    [Fact]
    public async Task OuterAuditFailureRollsBackSuccessfulSectionAndCallerEditWithoutChangingPriorEvidence()
    {
        await using var db=await Open(Ct);CompensationEvidenceContext changed,control;CompensationEvidenceManifest controlManifest;
        await using(var seed=await db.BeginTransactionAsync(Ct))
        {
            changed=await Seed(db,seed);control=await Seed(db,seed);
            await using var keep=Input("keep prior evidence");controlManifest=await CompensationEvidenceStore.WriteAsync(db,seed,control,keep,Ct);
            await seed.CommitAsync(Ct);
        }
        async Task<string> CustomerRow()
        {
            await using var row=new NpgsqlCommand("SELECT to_jsonb(c)::text FROM customer c WHERE id=@id",db);
            row.Parameters.AddWithValue("id",changed.CustomerId);return(string)(await row.ExecuteScalarAsync(Ct))!;
        }
        var before=await CustomerRow();
        await using(var caller=await db.BeginTransactionAsync(Ct))
        {
            await using(var edit=new NpgsqlCommand("UPDATE customer SET name='must rollback caller edit' WHERE id=@id",db,caller))
            {edit.Parameters.AddWithValue("id",changed.CustomerId);Assert.Equal(1,await edit.ExecuteNonQueryAsync(Ct));}
            await using var input=Input("will roll back");await CompensationEvidenceStore.WriteAsync(db,caller,changed,input,Ct);
            await using var audit=new NpgsqlCommand("""
              INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,after_json)
              VALUES(@id,@house,@actor,@request,'fixture.outer-audit-failure',@resource,'{}')
              """,db,caller);
            foreach(var (name,value)in new[]{("id",changed.SourceOperationId),("house",changed.SystemhausId),("actor",changed.ActorId),("request",Guid.NewGuid()),("resource",changed.ResourceId)})audit.Parameters.AddWithValue(name,value);
            var failure=await Assert.ThrowsAsync<PostgresException>(()=>audit.ExecuteNonQueryAsync(Ct));Assert.Equal("23505",failure.SqlState);
            await caller.RollbackAsync(Ct);
        }
        Assert.Equal(before,await CustomerRow());
        await using(var counts=new NpgsqlCommand("""
          SELECT (SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id)
             +(SELECT count(*) FROM inventory_compensation_evidence_part WHERE evidence_id=@id)
          """,db))
        {counts.Parameters.AddWithValue("id",changed.EvidenceId);Assert.Equal(0L,await counts.ExecuteScalarAsync(Ct));}
        await using var read=await db.BeginTransactionAsync(Ct);
        Assert.Equal(controlManifest,await CompensationEvidenceStore.VerifyAsync(db,read,control,Ct));
        var missing=await Assert.ThrowsAsync<DomainError>(()=>CompensationEvidenceStore.VerifyAsync(db,read,changed,Ct));Assert.Equal(404,missing.Status);
    }

    private sealed class GatedStream:Stream
    {
        private const int Total=CompensationEvidenceTransport.PartMaxBytes+18;
        private readonly TaskCompletionSource stopped=new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource resume=new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int position;
        public Task Blocked=>stopped.Task;
        public void Release()=>resume.TrySetResult();
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
        {
            if(position>=CompensationEvidenceTransport.PartMaxBytes&&!resume.Task.IsCompleted)
            {stopped.TrySetResult();await resume.Task.WaitAsync(cancellationToken);}
            cancellationToken.ThrowIfCancellationRequested();int count=Math.Min(buffer.Length,Total-position);
            buffer.Span[..count].Fill((byte)'x');
            for(int i=0;i<count;i++)
            {int at=position+i;if(at==0)buffer.Span[i]=(byte)'[';else if(at==1||at==Total-2)buffer.Span[i]=(byte)'"';else if(at==Total-1)buffer.Span[i]=(byte)']';}
            position+=count;return count;
        }
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>Total;public override long Position{get=>position;set=>throw new NotSupportedException();}
        public override void Flush()=>throw new NotSupportedException();public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}

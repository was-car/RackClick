using System.Text;
using System.Text.Json;
using System.Diagnostics;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Trusted synthetic candidate producer is SQL generate_series/gen_random_uuid,
// not a browser declaration or a claim that these are live inventory ports.
public sealed class CompensationNativeConsentStoreTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        string variable=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(variable)??throw new InvalidOperationException("Isolated native consent fixture required"));await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);Assert.Equal(owner,(bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,NpgsqlTransaction? tx,string sql,params(string,object)[]values)
    {
        await using var command=new NpgsqlCommand(sql,db,tx);foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<CompensationConsentContext> Context(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        Guid house,actor;
        await using(var query=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1",db,tx))
        await using(var row=await query.ExecuteReaderAsync(Ct)){Assert.True(await row.ReadAsync(Ct));house=row.GetGuid(0);actor=row.GetGuid(1);}
        Guid operation=Guid.NewGuid();var context=new CompensationConsentContext(house,Guid.NewGuid(),actor,Guid.NewGuid(),operation,operation,Guid.NewGuid(),new string('a',64),"undoV2",2,
            Guid.NewGuid(),new string('b',64),new string('c',64),new string('d',64),new string('e',64));
        await Scalar(db,tx,"INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Synthetic native consent',2)",("c",context.CustomerId),("h",house));
        await Receipt(db,tx,context,Guid.NewGuid(),operation,2);return context;
    }
    private static async Task Receipt(NpgsqlConnection db,NpgsqlTransaction tx,CompensationConsentContext c,Guid request,Guid operation,long revision=3)
    {
        await Scalar(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@op,@h,@a,@request,'fixture.native-consent',@resource,jsonb_build_object('customerId',@c,'revision',@before),jsonb_build_object('customerId',@c,'revision',@after));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@h,@a,@request,repeat('f',64),jsonb_build_object('customerId',@c,'requestId',@request,'operationId',@op,'revision',@after))
          """,("op",operation),("h",c.SystemhausId),("a",c.ActorId),("request",request),("resource",c.ResourceId),("c",c.CustomerId),("before",revision-1),("after",revision));
    }
    private static CompensationNativeReservedProducer Producer(int count)=>async(db,tx,id,ct)=>
    {
        await using var command=new NpgsqlCommand("INSERT INTO inventory_compensation_native_reserved(preview_id,port_id) SELECT @id,gen_random_uuid() FROM generate_series(1,@n)",db,tx);
        command.Parameters.AddWithValue("id",id);command.Parameters.AddWithValue("n",count);await command.ExecuteNonQueryAsync(ct);
    };
    private static async Task<(CompensationConsentContext Context,CompensationNativeConsentPreview Preview)> Preview(int count)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var c=await Context(db,tx);
        var preview=await CompensationNativeConsentStore.IssuePreviewAsync(db,tx,c,Producer(count),Ct);await tx.CommitAsync(Ct);return(c,preview);
    }
    private static async Task<Guid[]> Ids(NpgsqlConnection db,NpgsqlTransaction tx,Guid preview)
    {
        await using var query=new NpgsqlCommand("SELECT port_id FROM inventory_compensation_native_reserved WHERE preview_id=@id ORDER BY port_id",db,tx);query.Parameters.AddWithValue("id",preview);
        await using var row=await query.ExecuteReaderAsync(Ct);var ids=new List<Guid>();while(await row.ReadAsync(Ct))ids.Add(row.GetGuid(0));return ids.ToArray();
    }
    private static byte[] Body(Guid preview,long revision,Guid[] ports,bool impact=true,bool? reserved=null)=>JsonSerializer.SerializeToUtf8Bytes(new
        {previewId=preview,expectedRevision=revision,acknowledgedImpact=impact,reservedPortIds=ports,acknowledgedReserved=reserved??ports.Length!=0});
    private static async Task Reject(int status,Func<Task> action)
    {var error=await Assert.ThrowsAsync<DomainError>(action);Assert.Equal(status,error.Status);}
    [Theory]
    [InlineData(0)][InlineData(2)][InlineData(10001)]
    public async Task NativeSetBeyondTheGroupLimitCommitsTruthfulAcknowledgementAndUsesBaseConsumption(int count)
    {
        var f=await Preview(count);Assert.Equal(count,f.Preview.ReservedCount);Assert.Equal(CompensationNativeConsentStore.Profile,f.Preview.Profile);
        Assert.Equal(TimeSpan.FromSeconds(300),f.Preview.ExpiresAtUtc-f.Preview.IssuedAtUtc);
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var ids=await Ids(db,tx,f.Preview.PreviewId);
        await using var input=new ChunkedStream(Body(f.Preview.PreviewId,2,ids.Reverse().ToArray()),7);
        var consent=await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct);
        Assert.True(input.LargestReadRequest<=65536);Assert.Equal(f.Preview.ExpiresAtUtc,consent.ExpiresAtUtc);
        Assert.Equal(count!=0,await Scalar(db,tx,"SELECT acknowledged_reserved FROM inventory_compensation_consent WHERE consent_id=@id",("id",consent.ConsentId)));
        Assert.Equal(0,await Scalar(db,tx,"SELECT cardinality(acknowledged_reserved_port_ids) FROM inventory_compensation_consent WHERE consent_id=@id",("id",consent.ConsentId)));
        Assert.Equal((long)count,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_native_ack WHERE consent_id=@id",("id",consent.ConsentId)));
        Guid request=Guid.NewGuid(),operation=Guid.NewGuid();await CompensationConsentStore.ConsumeAsync(db,tx,f.Context,consent.ConsentId,request,operation,new string('f',64),Ct);
        await Receipt(db,tx,f.Context,request,operation);await CompensationConsentStore.ValidateBeforeCommitAsync(db,tx,f.Context,consent.ConsentId,request,operation,Ct);await tx.CommitAsync(Ct);
    }
    [Theory]
    [InlineData("missing")][InlineData("extra")][InlineData("duplicate")][InlineData("preview")][InlineData("revision")][InlineData("impact")][InlineData("reserved")]
    public async Task NativeAcknowledgementRequiresTheExactSetAndClosedHeaderWithoutPartialRows(string fault)
    {
        var f=await Preview(1200);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var ids=await Ids(db,tx,f.Preview.PreviewId);
        if(fault=="missing")ids=ids.Take(ids.Length-1).ToArray();
        if(fault=="extra")ids[^1]=Guid.NewGuid();
        if(fault=="duplicate")ids[^1]=ids[0]; // Duplicate across batches while total N stays unchanged.
        await using var input=new ChunkedStream(Body(fault=="preview"?Guid.NewGuid():f.Preview.PreviewId,fault=="revision"?3:2,ids,fault!="impact",fault=="reserved"?false:null),11);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));
        Assert.Contains(error.Status,new[]{409,422});
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_consent WHERE preview_id=@id",("id",f.Preview.PreviewId)));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_native_ack WHERE preview_id=@id",("id",f.Preview.PreviewId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task EscapedUuidTokensAndTokenSplitsAreDecodedIncrementally()
    {
        var f=await Preview(3);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var ids=await Ids(db,tx,f.Preview.PreviewId);
        string json=Encoding.UTF8.GetString(Body(f.Preview.PreviewId,2,ids));string id=ids[0].ToString("D");
        json=json.Replace(id,"\\u"+((int)id[0]).ToString("x4",System.Globalization.CultureInfo.InvariantCulture)+id[1..],StringComparison.Ordinal);
        await using var input=new ChunkedStream(Encoding.UTF8.GetBytes(json),1);Assert.NotNull(await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task EveryKnownJsonPropertyCanBeFullyUnicodeEscapedWithoutChangingTheClosedContract()
    {
        var f=await Preview(2);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        string json=Encoding.UTF8.GetString(Body(f.Preview.PreviewId,2,await Ids(db,tx,f.Preview.PreviewId)));
        foreach(string name in new[]{"previewId","expectedRevision","acknowledgedImpact","reservedPortIds","acknowledgedReserved"})
        {
            string escaped=string.Concat(name.Select(c=>"\\u"+((int)c).ToString("x4",System.Globalization.CultureInfo.InvariantCulture)));
            json=json.Replace("\""+name+"\"","\""+escaped+"\"",StringComparison.Ordinal);
        }
        await using var input=new ChunkedStream(Encoding.UTF8.GetBytes(json),1);
        Assert.NotNull(await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task AnUnpairedUnicodePropertyNameIsRejectedWithoutReflectingTheInput()
    {
        var f=await Preview(0);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        string json=Encoding.UTF8.GetString(Body(f.Preview.PreviewId,2,[])).Insert(1,"\"\\uD800\":true,");
        await using var input=new ChunkedStream(Encoding.UTF8.GetBytes(json),1);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));
        Assert.Equal(422,error.Status);Assert.Equal("compensation_consent_invalid",error.Message);
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_consent WHERE preview_id=@id",("id",f.Preview.PreviewId)));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_native_ack WHERE preview_id=@id",("id",f.Preview.PreviewId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ForeignContextIsRejectedBeforeTheRequestBodyIsRead()
    {
        var f=await Preview(1);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        foreach(var wrong in new[]{f.Context with{ActorId=Guid.NewGuid()},f.Context with{CustomerId=Guid.NewGuid()},f.Context with{SessionBindingSha256=new string('9',64)},f.Context with{Epoch=Guid.NewGuid()}})
        {await using var input=new ChunkedStream(Encoding.UTF8.GetBytes("must not be read"),1);await Reject(404,()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,wrong,f.Preview.PreviewId,input,Ct));Assert.Equal(0,input.BytesRead);}
        await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task GroupAndNativeAcknowledgementsCannotBeInterchanged()
    {
        var f=await Preview(1);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Reject(422,()=>CompensationConsentStore.AcknowledgeAsync(db,tx,f.Context,new(f.Preview.PreviewId,2,true,[],false),Ct));
        var c=await Context(db,tx);var group=await CompensationConsentStore.IssuePreviewAsync(db,tx,c,[],Ct);
        await using var input=new ChunkedStream(Body(group.PreviewId,2,[]),1);await Reject(422,()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,c,group.PreviewId,input,Ct));await tx.RollbackAsync(Ct);
    }
    [Theory]
    [InlineData("truncated")][InlineData("trailing")][InlineData("duplicateField")][InlineData("unknownCount")]
    public async Task MalformedOrInventedNativeEnvelopeNeverPublishesAConsent(string fault)
    {
        var f=await Preview(2);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);string body=Encoding.UTF8.GetString(Body(f.Preview.PreviewId,2,await Ids(db,tx,f.Preview.PreviewId)));
        body=fault switch{"truncated"=>body[..^2],"trailing"=>body+"true","duplicateField"=>body.Insert(1,"\"acknowledgedImpact\":true,"),_=>body.Insert(1,"\"reservedCount\":999999999,")};
        await using var input=new ChunkedStream(Encoding.UTF8.GetBytes(body),13);await Reject(422,()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_native_ack WHERE preview_id=@id",("id",f.Preview.PreviewId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task NativeByteQuotaUsesTheTrustedSqlCountAndDoesNotAllocateFromBrowserDeclarations()
    {
        Assert.Equal(4096,CompensationNativeConsentStore.MaximumAcknowledgementBytes(0));Assert.Equal(4096+256L*10001,CompensationNativeConsentStore.MaximumAcknowledgementBytes(10001));
        Assert.Equal(long.MaxValue,CompensationNativeConsentStore.MaximumAcknowledgementBytes(long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(()=>CompensationNativeConsentStore.MaximumAcknowledgementBytes(-1));
        var f=await Preview(0);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await using var input=new ChunkedStream(Encoding.UTF8.GetBytes(new string(' ',5000)),31);
        await Reject(413,()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task StreamFailureRollsBackStagedAcknowledgementsAndPreservesThePreview()
    {
        var f=await Preview(2000);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var body=Body(f.Preview.PreviewId,2,await Ids(db,tx,f.Preview.PreviewId));
        await using var broken=new ChunkedStream(body,4096,50_000);await Assert.ThrowsAsync<IOException>(()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,broken,Ct));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_native_ack WHERE preview_id=@id",("id",f.Preview.PreviewId)));
        await using var good=new ChunkedStream(body,4096);Assert.NotNull(await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,good,Ct));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiredNativePreviewCannotReadOrAcknowledgeAnInputBody()
    {
        var f=await Preview(1);await using(var owner=await Open(true))await Scalar(owner,null,"""
          WITH stamp AS MATERIALIZED(SELECT clock_timestamp()AS value)
          UPDATE inventory_compensation_preview SET issued_at=stamp.value-interval '301 seconds',
            expires_at=stamp.value-interval '1 second' FROM stamp WHERE preview_id=@id
          """,("id",f.Preview.PreviewId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await using var input=new ChunkedStream(Encoding.UTF8.GetBytes("must not be read"),1);
        await Reject(409,()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));Assert.Equal(0,input.BytesRead);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiryAfterStreamingRollsBackTheWholeAcknowledgement()
    {
        var f=await Preview(2);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var body=Body(f.Preview.PreviewId,2,await Ids(db,tx,f.Preview.PreviewId));
        await using(var owner=await Open(true))await Scalar(owner,null,"""
          WITH stamp AS MATERIALIZED(SELECT clock_timestamp()+interval '600 milliseconds'AS value)
          UPDATE inventory_compensation_preview SET issued_at=stamp.value-interval '300 seconds',expires_at=stamp.value FROM stamp WHERE preview_id=@id
          """,("id",f.Preview.PreviewId));
        await using var input=new ChunkedStream(body,4096,delayAtEndMilliseconds:750);
        await Reject(409,()=>CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_consent WHERE preview_id=@id",("id",f.Preview.PreviewId)));
        Assert.Equal(0L,await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_native_ack WHERE preview_id=@id",("id",f.Preview.PreviewId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ExpiryIsCheckedAfterWaitingForTheNativePreviewRow()
    {
        var f=await Preview(1);await using var owner=await Open(true);await using var hold=await owner.BeginTransactionAsync(Ct);
        await Scalar(owner,hold,"SELECT preview_id FROM inventory_compensation_preview WHERE preview_id=@id FOR UPDATE",("id",f.Preview.PreviewId));
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await using var input=new ChunkedStream(Encoding.UTF8.GetBytes("must not be read"),1);Task? pending=null;
        try
        {
            pending=CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct);
            await using var observer=await Open();var clock=Stopwatch.StartNew();bool waited=false;
            while(clock.Elapsed<TimeSpan.FromSeconds(5))
            {
                if(pending.IsCompleted){await pending;Assert.Fail("Native ACK did not wait for the scoped preview row");}
                if(await Scalar(observer,null,"SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE pid=@pid AND wait_event_type='Lock')",("pid",db.ProcessID))is true){waited=true;break;}
                await Task.Delay(20,Ct);
            }
            Assert.True(waited);await Scalar(owner,hold,"""
              WITH stamp AS MATERIALIZED(SELECT clock_timestamp()-interval '1 second'AS value)
              UPDATE inventory_compensation_preview SET issued_at=stamp.value-interval '300 seconds',expires_at=stamp.value FROM stamp WHERE preview_id=@id
              """,("id",f.Preview.PreviewId));await hold.CommitAsync(Ct);await Reject(409,()=>pending);Assert.Equal(0,input.BytesRead);await tx.RollbackAsync(Ct);
        }
        finally
        {
            try{await hold.RollbackAsync(CancellationToken.None);}catch(Exception){/* Cleanup only. */}
            if(pending is not null)try{await pending.WaitAsync(TimeSpan.FromSeconds(5),Ct);}catch(Exception){/* Cleanup only. */}
        }
    }
    [Fact]
    public async Task PublishedNativeSetsAndAcknowledgementsRejectLateAppend()
    {
        var f=await Preview(2);await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await tx.SaveAsync("lateReserved",Ct);
        await using(var insert=new NpgsqlCommand("INSERT INTO inventory_compensation_native_reserved(preview_id,port_id) VALUES(@id,@port)",db,tx))
        {
            insert.Parameters.AddWithValue("id",f.Preview.PreviewId);insert.Parameters.AddWithValue("port",Guid.NewGuid());
            var error=await Assert.ThrowsAsync<PostgresException>(()=>insert.ExecuteNonQueryAsync(Ct));Assert.Equal("23514",error.SqlState);
        }
        await tx.RollbackAsync("lateReserved",Ct);await tx.ReleaseAsync("lateReserved",Ct);var ids=await Ids(db,tx,f.Preview.PreviewId);
        await using var input=new ChunkedStream(Body(f.Preview.PreviewId,2,ids),4096);var consent=await CompensationNativeConsentStore.AcknowledgeAsync(db,tx,f.Context,f.Preview.PreviewId,input,Ct);
        await tx.SaveAsync("lateAck",Ct);await using(var insert=new NpgsqlCommand("INSERT INTO inventory_compensation_native_ack(consent_id,preview_id,port_id) VALUES(@consent,@preview,@port)",db,tx))
        {
            insert.Parameters.AddWithValue("consent",consent.ConsentId);insert.Parameters.AddWithValue("preview",f.Preview.PreviewId);insert.Parameters.AddWithValue("port",ids[0]);
            var error=await Assert.ThrowsAsync<PostgresException>(()=>insert.ExecuteNonQueryAsync(Ct));Assert.Equal("23514",error.SqlState);
        }
        await tx.RollbackAsync("lateAck",Ct);await tx.RollbackAsync(Ct);
    }
    private sealed class ChunkedStream(byte[] bytes,int chunk,long failAfter=long.MaxValue,int delayAtEndMilliseconds=0):Stream
    {
        private int position;private bool delayed;public int LargestReadRequest{get;private set;}public long BytesRead=>position;
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>position;set=>throw new NotSupportedException();}
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
        {
            cancellationToken.ThrowIfCancellationRequested();LargestReadRequest=Math.Max(LargestReadRequest,buffer.Length);
            if(position==bytes.Length&&!delayed&&delayAtEndMilliseconds>0){delayed=true;await Task.Delay(delayAtEndMilliseconds,cancellationToken);}
            if(position>=failAfter)throw new IOException("Synthetic native input failure");int amount=Math.Min(Math.Min(chunk,buffer.Length),bytes.Length-position);
            bytes.AsMemory(position,amount).CopyTo(buffer);position+=amount;return amount;
        }
        public override int Read(byte[] buffer,int offset,int count)=>throw new NotSupportedException();public override void Flush()=>throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    }
}

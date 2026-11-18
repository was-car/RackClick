using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;

var checks = new List<object>();
async Task Check(string name, Func<Task> run)
{
    try { await run(); checks.Add(new { name, passed = true }); }
    catch (Exception ex) { checks.Add(new { name, passed = false, errorType = ex.GetType().Name, code = ex is DomainError d ? d.Code : ex is PostgresException p ? p.SqlState : "assertion_or_harness" }); }
}
static void Need(bool condition) { if (!condition) throw new InvalidOperationException("Review assertion failed"); }
static async Task Error<T>(Func<Task> run, Func<T,bool>? predicate = null) where T : Exception
{
    try { await run(); }
    catch (T e) { Need(predicate is null || predicate(e)); return; }
    throw new InvalidOperationException("Expected review exception absent");
}
static CompensationEvidenceContext C() => new(
    Guid.Parse("11111111-1111-1111-1111-111111111111"), Guid.Parse("22222222-2222-2222-2222-222222222222"),
    Guid.Parse("33333333-3333-3333-3333-333333333333"), Guid.Parse("44444444-4444-4444-4444-444444444444"),
    Guid.Parse("55555555-5555-5555-5555-555555555555"), Guid.Parse("66666666-6666-6666-6666-666666666666"),
    Guid.Parse("77777777-7777-7777-7777-777777777777"), "device.editPortGroups", "inventory48", 1, 2, new string('a',64), "beforePorts", 1);
static MemoryStream Bytes(byte[] value) => new(value, writable: false);
static async IAsyncEnumerable<CompensationEvidencePart> Parts(IEnumerable<CompensationEvidencePart> parts, [EnumeratorCancellation] CancellationToken ct = default)
{ foreach (var part in parts) { ct.ThrowIfCancellationRequested(); yield return part; await Task.Yield(); } }
static async Task<(CompensationEvidenceManifest manifest,List<CompensationEvidencePart> parts)> Capture(byte[] bytes)
{
    var parts = new List<CompensationEvidencePart>();
    using var source = Bytes(bytes);
    var manifest = await CompensationEvidenceTransport.WriteAsync(C(),source,(p,_)=>{parts.Add(p);return Task.CompletedTask;},default);
    return (manifest,parts);
}

if (args[0] == "unit")
{
    await Check("U01_utf8_scalar_split_boundary_and_short_reads", async () => {
        byte[] bytes=Encoding.UTF8.GetBytes(new string('x',65535)+"🙂漢字"+new string('y',65536));
        var normal=await Capture(bytes); var slowParts=new List<CompensationEvidencePart>();
        using var slow=new ShortStream(bytes,1);
        var other=await CompensationEvidenceTransport.WriteAsync(C(),slow,(p,_)=>{slowParts.Add(p);return Task.CompletedTask;},default);
        Need(other==normal.manifest && normal.parts.Count==3);
        Need(normal.parts.SelectMany(p=>p.Data).SequenceEqual(bytes));
        await CompensationEvidenceTransport.VerifyAsync(other,Parts(slowParts),default);
    });
    await Check("U02_strict_utf8_negative_corpus",async()=> {
        foreach(var bytes in new byte[][]{[0xc0,0x80],[0xed,0xa0,0x80],[0xf4,0x90,0x80,0x80],[0x80],[0xe2,0x82],[0xf0,0x9f,0x99]})
            await Error<DomainError>(()=>Capture(bytes),e=>e.Status==422&&e.Code=="compensation_evidence_invalid");
    });
    await Check("U03_each_context_field_is_root_bound",async()=> {
        var (manifest,parts)=await Capture("[]"u8.ToArray());var c=C();
        foreach(var different in new[]{c with{EvidenceId=Guid.NewGuid()},c with{SystemhausId=Guid.NewGuid()},c with{CustomerId=Guid.NewGuid()},c with{ActorId=Guid.NewGuid()},c with{SourceOperationId=Guid.NewGuid()},c with{SourceRequestId=Guid.NewGuid()},c with{ResourceId=Guid.NewGuid()},c with{SourceCommand="ports.update"},c with{RowSchemaProfile="different"},c with{BeforeRevision=2,AfterRevision=3},c with{SourceResultSha256=new string('b',64)},c with{Section="afterPorts"},c with{RowCount=2}})
            await Error<DomainError>(()=>CompensationEvidenceTransport.VerifyAsync(manifest with{Context=different},Parts(parts),default),e=>e.Status==422);
    });
    await Check("U04_rehashed_altered_payload_does_not_match_original_root",async()=> {
        var (manifest,parts)=await Capture("[]"u8.ToArray()); byte[] changed="{}"u8.ToArray();
        await Error<DomainError>(()=>CompensationEvidenceTransport.VerifyAsync(manifest,Parts([new(0,changed,Convert.ToHexStringLower(SHA256.HashData(changed)))]),default),e=>e.Status==422);
    });
    await Check("U05_missing_duplicate_reordered_parts_rejected",async()=> {
        var (manifest,parts)=await Capture(Encoding.UTF8.GetBytes(new string('x',131073)));
        foreach(var bad in new IEnumerable<CompensationEvidencePart>[]{parts.Take(2),parts.Append(parts[2]),parts.AsEnumerable().Reverse(),new[]{parts[0],parts[0],parts[2]}})
            await Error<DomainError>(()=>CompensationEvidenceTransport.VerifyAsync(manifest,Parts(bad),default),e=>e.Status==422);
    });
    await Check("U06_persist_failure_stops_source_and_returns_no_manifest",async()=> {
        using var source=new GeneratedJsonStream(9*1024*1024+17);int callbacks=0;
        await Error<IOException>(()=>CompensationEvidenceTransport.WriteAsync(C(),source,(_,_)=>{callbacks++;throw new IOException();},default));
        Need(callbacks==1&&source.Sent==65536);
    });
    await Check("U07_real_cancellation_from_last_callback_returns_no_manifest",async()=> {
        using var cancel=new CancellationTokenSource();using var source=Bytes("[]"u8.ToArray());
        await Error<OperationCanceledException>(()=>CompensationEvidenceTransport.WriteAsync(C(),source,(_,_)=>{cancel.Cancel();return Task.CompletedTask;},cancel.Token));
    });
    await Check("U08_mutating_callback_requires_store_reread_validation",async()=> {
        using var source=Bytes("[]"u8.ToArray());var parts=new List<CompensationEvidencePart>();
        var manifest=await CompensationEvidenceTransport.WriteAsync(C(),source,(p,_)=>{p.Data[0]=(byte)'{';parts.Add(p);return Task.CompletedTask;},default);
        await Error<DomainError>(()=>CompensationEvidenceTransport.VerifyAsync(manifest,Parts(parts),default),e=>e.Status==422);
    });
    await Check("U09_constructed_metadata_is_not_authority",()=> {
        var fabricated=new CompensationEffectProfile("rack.create",CompensationEffectKind.EditGroups);
        Need(fabricated.RequiredCapability(false)=="inventory.edit");
        Need(InventoryCompensationEffects.Get(fabricated.Command).RequiredCapability(false)=="inventory.delete");
        return Task.CompletedTask;
    });
    await Check("U10_transport_accepts_utf8_without_json_or_declared_row_semantics",async()=> {
        var (manifest,parts)=await Capture("this is UTF8, not a JSON row"u8.ToArray());
        await CompensationEvidenceTransport.VerifyAsync(manifest,Parts(parts),default);
    });
    await Check("U11_canonical_root_independent_pin",async()=> {
        var (manifest,_)=await Capture("[]"u8.ToArray());
        // Produced independently with Python json.dumps + hashlib, reviewed framing below.
        string expected=Environment.GetEnvironmentVariable("REVIEW_EXPECTED_ROOT")!;
        Need(manifest.RootSha256==expected);
    });
    await Check("U12_async_persist_is_awaited_before_next_read",async()=> {
        using var source=new GeneratedJsonStream(131073);int callbacks=0;
        await CompensationEvidenceTransport.WriteAsync(C(),source,async(p,_)=>{long read=source.Sent;await Task.Yield();Need(source.Sent==read);callbacks++;},default);
        Need(callbacks==3);
    });
}
else
{
    string connection=Environment.GetEnvironmentVariable("REVIEW_OWN_PG")??throw new InvalidOperationException("Own lab connection required");
    async Task<NpgsqlConnection> Open(){var db=new NpgsqlConnection(connection);await db.OpenAsync();return db;}
    async Task<long> Count(NpgsqlConnection db,NpgsqlTransaction? tx,Guid id){await using var q=new NpgsqlCommand("SELECT (SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id)+(SELECT count(*) FROM inventory_compensation_evidence_part WHERE evidence_id=@id)",db,tx);q.Parameters.AddWithValue("id",id);return (long)(await q.ExecuteScalarAsync())!;}
    async Task<CompensationEvidenceContext> Seed(NpgsqlConnection db,NpgsqlTransaction tx){
        await using var q=new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id LIMIT 1",db,tx);
        Guid h,a;await using(var r=await q.ExecuteReaderAsync()){Need(await r.ReadAsync());h=r.GetGuid(0);a=r.GetGuid(1);}
        var c=C() with{EvidenceId=Guid.NewGuid(),SystemhausId=h,ActorId=a,CustomerId=Guid.NewGuid(),SourceOperationId=Guid.NewGuid(),SourceRequestId=Guid.NewGuid(),ResourceId=Guid.NewGuid()};
        await using var seed=new NpgsqlCommand("INSERT INTO customer(id,systemhaus_id,name,revision)VALUES(@customer,@house,'Independent synthetic review',1); INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)VALUES(@house,@actor,@request,@hash,'{}'); INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)VALUES(@operation,@house,@actor,@request,'review.transport',@resource,'{}','{}')",db,tx);
        seed.Parameters.AddWithValue("customer",c.CustomerId);seed.Parameters.AddWithValue("house",c.SystemhausId);seed.Parameters.AddWithValue("actor",c.ActorId);seed.Parameters.AddWithValue("request",c.SourceRequestId);seed.Parameters.AddWithValue("operation",c.SourceOperationId);seed.Parameters.AddWithValue("resource",c.ResourceId);seed.Parameters.AddWithValue("hash",new string('a',64));await seed.ExecuteNonQueryAsync();return c;
    }
    async Task Sql(NpgsqlConnection db,NpgsqlTransaction tx,string sql){await using var q=new NpgsqlCommand(sql,db,tx);await q.ExecuteNonQueryAsync();}
    await Check("P01_more_than_8MiB_generated_stream_commit_visibility_and_reread",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);
        using var source=new GeneratedJsonStream(9*1024*1024+17);var manifest=await CompensationEvidenceStore.WriteAsync(db,tx,c,source,default);
        Need(manifest.ByteLength==source.Length&&manifest.ByteLength>8388608&&manifest.PartCount==145);
        await using var other=await Open();Need(await Count(other,null,c.EvidenceId)==0);
        await tx.CommitAsync();await using var readTx=await other.BeginTransactionAsync();Need(await CompensationEvidenceStore.VerifyAsync(other,readTx,c,default)==manifest);
        Need(await Count(other,readTx,c.EvidenceId)==146);
    });
    await Check("P02_invalid_utf8_after_two_persisted_parts_rolls_back_savepoint",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);
        using var source=new FailingStream(false);await Error<DomainError>(()=>CompensationEvidenceStore.WriteAsync(db,tx,c,source,default),e=>e.Status==422);
        Need(await Count(db,tx,c.EvidenceId)==0);await tx.CommitAsync();await using var other=await Open();Need(await Count(other,null,c.EvidenceId)==0);
    });
    await Check("P03_real_token_cancel_after_two_parts_rolls_back_savepoint",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);using var cancel=new CancellationTokenSource();
        using var source=new FailingStream(true,cancel);await Error<OperationCanceledException>(()=>CompensationEvidenceStore.WriteAsync(db,tx,c,source,cancel.Token));
        Need(await Count(db,tx,c.EvidenceId)==0);await tx.CommitAsync();
    });
    await Check("P04_cross_context_lookup_returns_404_for_each_trusted_context_field",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);using var source=Bytes("[]"u8.ToArray());var manifest=await CompensationEvidenceStore.WriteAsync(db,tx,c,source,default);
        foreach(var wrong in new[]{c with{SystemhausId=Guid.NewGuid()},c with{ActorId=Guid.NewGuid()},c with{CustomerId=Guid.NewGuid()},c with{SourceOperationId=Guid.NewGuid()},c with{SourceRequestId=Guid.NewGuid()},c with{ResourceId=Guid.NewGuid()},c with{SourceCommand="ports.update"},c with{RowSchemaProfile="other"},c with{BeforeRevision=2,AfterRevision=3},c with{SourceResultSha256=new string('b',64)},c with{RowCount=2},c with{Section="afterPorts"}})
            await Error<DomainError>(()=>CompensationEvidenceStore.VerifyAsync(db,tx,wrong,default),e=>e.Status==404);
        Need(manifest==await CompensationEvidenceStore.VerifyAsync(db,tx,c,default));
    });
    await Check("P05_global_duplicate_key_never_adopts_or_overwrites_other_context",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);using var source=Bytes("[]"u8.ToArray());var manifest=await CompensationEvidenceStore.WriteAsync(db,tx,c,source,default);
        using var replace=Bytes("{}"u8.ToArray());await Error<DomainError>(()=>CompensationEvidenceStore.WriteAsync(db,tx,c with{CustomerId=Guid.NewGuid()},replace,default),e=>e.Status==409);
        Need(manifest==await CompensationEvidenceStore.VerifyAsync(db,tx,c,default));
    });
    await Check("P06_runtime_is_not_owner_or_superuser_and_cannot_mutate_or_ddl",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();
        await using(var q=new NpgsqlCommand("SELECT NOT r.rolsuper AND NOT r.rolcreatedb AND NOT r.rolcreaterole AND r.oid<>c.relowner FROM pg_roles r CROSS JOIN pg_class c WHERE r.rolname=current_user AND c.oid='inventory_compensation_evidence_manifest'::regclass",db,tx))Need((bool)(await q.ExecuteScalarAsync())!);
        foreach(var sql in new[]{"UPDATE inventory_compensation_evidence_manifest SET byte_length=byte_length","DELETE FROM inventory_compensation_evidence_manifest","UPDATE inventory_compensation_evidence_part SET data=data","DELETE FROM inventory_compensation_evidence_part","TRUNCATE inventory_compensation_evidence_part","CREATE TABLE review_forbidden_ddl(id integer)"}){await tx.SaveAsync("permission_review");await Error<PostgresException>(()=>Sql(db,tx,sql),e=>e.SqlState=="42501");await tx.RollbackAsync("permission_review");}
    });
    await Check("P07_publish_sql_failure_rolls_back_all_parts_but_not_outer_work",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);await Sql(db,tx,"SET LOCAL review.fail_manifest='on'");
        using var source=new GeneratedJsonStream(131073);await Error<PostgresException>(()=>CompensationEvidenceStore.WriteAsync(db,tx,c,source,default),e=>e.SqlState=="P0001");
        Need(await Count(db,tx,c.EvidenceId)==0);await tx.CommitAsync();
    });
    await Check("P08_valid_part_hash_with_trigger_mutation_fails_root_reread_and_rolls_back",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);await Sql(db,tx,"SET LOCAL review.mutate_part='on'");
        using var source=Bytes("[]"u8.ToArray());await Error<DomainError>(()=>CompensationEvidenceStore.WriteAsync(db,tx,c,source,default),e=>e.Status==422);
        Need(await Count(db,tx,c.EvidenceId)==0);await tx.CommitAsync();
    });
    await Check("P09_source_fk_is_deferred_until_caller_commit_not_a_saved_confirmation",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=(await Seed(db,tx)) with{SourceOperationId=Guid.NewGuid()};
        using var source=Bytes("[]"u8.ToArray());await CompensationEvidenceStore.WriteAsync(db,tx,c,source,default);
        await Error<PostgresException>(()=>tx.CommitAsync(),e=>e.SqlState=="23503");await using var other=await Open();Need(await Count(other,null,c.EvidenceId)==0);
    });
    await Check("P10_immediate_constraints_fail_safely_without_partial_parts",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);await Sql(db,tx,"SET CONSTRAINTS ALL IMMEDIATE");
        using var source=Bytes("[]"u8.ToArray());await Error<PostgresException>(()=>CompensationEvidenceStore.WriteAsync(db,tx,c,source,default),e=>e.SqlState=="23503");
        Need(await Count(db,tx,c.EvidenceId)==0);await tx.CommitAsync();
    });
    await Check("P11_appending_extra_part_after_valid_section_cannot_commit",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=await Seed(db,tx);using var source=Bytes("[]"u8.ToArray());await CompensationEvidenceStore.WriteAsync(db,tx,c,source,default);
        await using var q=new NpgsqlCommand("INSERT INTO inventory_compensation_evidence_part(evidence_id,section,part_index,data,part_sha256)VALUES(@id,@section,1,'x'::bytea,encode(sha256('x'::bytea),'hex'))",db,tx);q.Parameters.AddWithValue("id",c.EvidenceId);q.Parameters.AddWithValue("section",c.Section);await q.ExecuteNonQueryAsync();
        await Error<PostgresException>(()=>tx.CommitAsync(),e=>e.SqlState=="23514");await using var other=await Open();Need(await Count(other,null,c.EvidenceId)==0);
    });
    await Check("P12_context_does_not_authorize_or_validate_customer_or_row_semantics",async()=>{
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync();var c=(await Seed(db,tx)) with{CustomerId=Guid.NewGuid(),ResourceId=Guid.NewGuid()};
        using var source=Bytes("UTF8 without JSON"u8.ToArray());var m=await CompensationEvidenceStore.WriteAsync(db,tx,c,source,default);Need(m==await CompensationEvidenceStore.VerifyAsync(db,tx,c,default));await tx.CommitAsync();
    });
}
Console.WriteLine(JsonSerializer.Serialize(new{mode=args[0],checks,total=checks.Count,failed=checks.Count(x=>!(bool)x.GetType().GetProperty("passed")!.GetValue(x)!)}));
return checks.All(x=>(bool)x.GetType().GetProperty("passed")!.GetValue(x)!)?0:1;

sealed class ShortStream(byte[] data,int maximum):MemoryStream(data,false)
{public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken ct=default)=>base.ReadAsync(buffer[..Math.Min(buffer.Length,maximum)],ct);}

sealed class GeneratedJsonStream(long length):Stream
{
    public long Sent {get;private set;}
    public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken ct=default){ct.ThrowIfCancellationRequested();int n=(int)Math.Min(buffer.Length,length-Sent);buffer.Span[..n].Fill((byte)'x');for(int i=0;i<n;i++){long pos=Sent+i;if(pos==0)buffer.Span[i]=(byte)'[';else if(pos==1||pos==length-2)buffer.Span[i]=(byte)'"';else if(pos==length-1)buffer.Span[i]=(byte)']';}Sent+=n;return ValueTask.FromResult(n);}
    public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
    public override long Length=>length;public override long Position{get=>Sent;set=>throw new NotSupportedException();}
    public override void Flush()=>throw new NotSupportedException();public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();public override long Seek(long o,SeekOrigin k)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
}
sealed class FailingStream(bool cancel,CancellationTokenSource? cts=null):Stream
{
    int sent;
    public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken ct=default){if(sent>=131072){if(cancel){cts!.Cancel();ct.ThrowIfCancellationRequested();}buffer.Span[0]=0xe2;sent++;return sent==131073?ValueTask.FromResult(1):ValueTask.FromResult(0);}int n=Math.Min(buffer.Length,65536);buffer.Span[..n].Fill((byte)'x');sent+=n;return ValueTask.FromResult(n);}
    public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
    public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
    public override void Flush()=>throw new NotSupportedException();public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();public override long Seek(long o,SeekOrigin k)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
}

using System.Text;
using System.Text.Json;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// The runner provides a NEW isolated PG17 database and applies the component DDL explicitly.
// This fixture never runs migration/DDL and never discovers a production connection.
public sealed class CompensationEvidenceStoreTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static async Task<NpgsqlConnection> Open()
    {
        string connection = Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")
            ?? throw new InvalidOperationException("Isolated compensation PostgreSQL fixture required");
        var db = new NpgsqlConnection(connection);
        await db.OpenAsync(Ct);
        return db;
    }
    private static async Task<CompensationEvidenceContext> Context(NpgsqlConnection db, NpgsqlTransaction tx)
    {
        await using var identity = new NpgsqlCommand("SELECT h.id,u.id FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1", db, tx);
        Guid house, actor;
        await using (var row = await identity.ExecuteReaderAsync(Ct))
        { Assert.True(await row.ReadAsync(Ct)); house = row.GetGuid(0); actor = row.GetGuid(1); }
        Guid customer = Guid.NewGuid(), operation = Guid.NewGuid(), request = Guid.NewGuid(), resource = Guid.NewGuid();
        await using var seed = new NpgsqlCommand("""
            INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@customer,@house,'Synthetic evidence fixture',1);
            INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
              VALUES(@house,@actor,@request,@digest,'{}');
            INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
              VALUES(@operation,@house,@actor,@request,'fixture.transport',@resource,'{}','{}');
            """, db, tx);
        seed.Parameters.AddWithValue("customer", customer); seed.Parameters.AddWithValue("house", house);
        seed.Parameters.AddWithValue("actor", actor); seed.Parameters.AddWithValue("request", request);
        seed.Parameters.AddWithValue("operation", operation); seed.Parameters.AddWithValue("digest", new string('a',64));
        seed.Parameters.AddWithValue("resource", resource);
        await seed.ExecuteNonQueryAsync(Ct);
        return new(Guid.NewGuid(),house,customer,actor,operation,request,resource,"device.editPortGroups","inventory48",1,2,new string('b',64),"beforePorts",2);
    }
    private static MemoryStream Input(int padding = 0) => new(Encoding.UTF8.GetBytes("[\"synthetic 漢字🙂"+new string('x',padding)+"\",null]"));
    private static async Task<long> Count(NpgsqlConnection db, NpgsqlTransaction? tx, Guid id, string kind)
    {
        string table = kind == "manifest" ? "inventory_compensation_evidence_manifest" : "inventory_compensation_evidence_part";
        await using var cmd = new NpgsqlCommand($"SELECT count(*) FROM {table} WHERE evidence_id=@id",db,tx);
        cmd.Parameters.AddWithValue("id",id); return (long)(await cmd.ExecuteScalarAsync(Ct))!;
    }

    [Fact]
    public async Task PartsAndManifestRoundTripUnderRestrictedRuntimeAndRemainInvisibleUntilCommit()
    {
        await using var db = await Open(); await using var tx = await db.BeginTransactionAsync(Ct);
        var context = await Context(db,tx);
        await using var input = Input(200_000);
        var manifest = await CompensationEvidenceStore.WriteAsync(db,tx,context,input,Ct);
        Assert.True(manifest.PartCount >= 4);
        var read = await CompensationEvidenceStore.VerifyAsync(db,tx,context,Ct);
        Assert.Equal(manifest,read);
        await using var other = await Open(); Assert.Equal(0,await Count(other,null,context.EvidenceId,"manifest"));
        await tx.CommitAsync(Ct);
        Assert.Equal(1,await Count(other,null,context.EvidenceId,"manifest"));
        await using var readTx = await other.BeginTransactionAsync(Ct);
        Assert.Equal(manifest,await CompensationEvidenceStore.VerifyAsync(other,readTx,context,Ct));
    }

    [Fact]
    public async Task ContextMustMatchActorCustomerOriginAndResultNotMerelyEvidenceId()
    {
        await using var db = await Open(); await using var tx = await db.BeginTransactionAsync(Ct);
        var context = await Context(db,tx); await using var input = Input();
        var manifest = await CompensationEvidenceStore.WriteAsync(db,tx,context,input,Ct);
        foreach(var wrong in new[]{context with{ActorId=Guid.NewGuid()},context with{CustomerId=Guid.NewGuid()},
            context with{SourceOperationId=Guid.NewGuid()},context with{SourceResultSha256=new string('c',64)}})
        {
            var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationEvidenceStore.VerifyAsync(db,tx,wrong,Ct));
            Assert.Equal(404,error.Status);
        }
        Assert.Equal(manifest,await CompensationEvidenceStore.VerifyAsync(db,tx,context,Ct));
    }

    [Fact]
    public async Task FailedSourceRollsBackOnlyItsSavepointAndOuterTransactionCanStillCommit()
    {
        await using var db = await Open(); await using var tx = await db.BeginTransactionAsync(Ct);
        var context = await Context(db,tx); await using var input = new FailingStream(false);
        await Assert.ThrowsAsync<IOException>(()=>CompensationEvidenceStore.WriteAsync(db,tx,context,input,Ct));
        Assert.Equal(0,await Count(db,tx,context.EvidenceId,"parts"));
        Assert.Equal(0,await Count(db,tx,context.EvidenceId,"manifest"));
        await tx.CommitAsync(Ct);
        await using var other = await Open(); Assert.Equal(0,await Count(other,null,context.EvidenceId,"parts"));
    }

    [Fact]
    public async Task CancelledSourceDoesNotLeavePartsInHealthyOuterTransaction()
    {
        await using var db = await Open(); await using var tx = await db.BeginTransactionAsync(Ct);
        var context = await Context(db,tx); await using var input = new FailingStream(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CompensationEvidenceStore.WriteAsync(db,tx,context,input,Ct));
        Assert.Equal(0,await Count(db,tx,context.EvidenceId,"parts")); await tx.CommitAsync(Ct);
    }

    [Fact]
    public async Task ExistingEvidenceIsRejectedAndItsBytesAndManifestStayUntouched()
    {
        await using var db = await Open(); await using var tx = await db.BeginTransactionAsync(Ct);
        var context = await Context(db,tx); await using var input = Input(70000);
        var manifest = await CompensationEvidenceStore.WriteAsync(db,tx,context,input,Ct);
        await using var replacement = Input();
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationEvidenceStore.WriteAsync(db,tx,context,replacement,Ct));
        Assert.Equal(409,error.Status);Assert.Equal(manifest,await CompensationEvidenceStore.VerifyAsync(db,tx,context,Ct));
        Assert.Equal(manifest.PartCount,await Count(db,tx,context.EvidenceId,"parts"));
    }

    [Theory]
    [InlineData("UPDATE inventory_compensation_evidence_manifest SET byte_length=byte_length")]
    [InlineData("DELETE FROM inventory_compensation_evidence_part")]
    [InlineData("CREATE TABLE must_not_create_ddl(id integer)")]
    public async Task RuntimeCannotRewriteDeleteOrRunDdl(string sql)
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var context=await Context(db,tx);await using var input=Input();await CompensationEvidenceStore.WriteAsync(db,tx,context,input,Ct);
        await tx.SaveAsync("permission_probe",Ct);
        await using var command=new NpgsqlCommand(sql,db,tx);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>command.ExecuteNonQueryAsync(Ct));
        Assert.Equal("42501",error.SqlState);await tx.RollbackAsync("permission_probe",Ct);
        Assert.NotNull(await CompensationEvidenceStore.VerifyAsync(db,tx,context,Ct));
    }

    [Fact]
    public async Task IncompleteManifestCannotBeCommittedEvenThroughDirectSql()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var context=await Context(db,tx);
        await using var command=new NpgsqlCommand("""
          INSERT INTO inventory_compensation_evidence_manifest(evidence_id,section,systemhaus_id,customer_id,actor_id,
            source_operation_id,source_request_id,context_json,byte_length,part_count,root_sha256)
          VALUES(@id,@section,@house,@customer,@actor,@operation,@request,CAST(@context AS jsonb),2,1,@root)
          """,db,tx);
        command.Parameters.AddWithValue("id",context.EvidenceId);command.Parameters.AddWithValue("section",context.Section);
        command.Parameters.AddWithValue("house",context.SystemhausId);command.Parameters.AddWithValue("customer",context.CustomerId);
        command.Parameters.AddWithValue("actor",context.ActorId);command.Parameters.AddWithValue("operation",context.SourceOperationId);
        command.Parameters.AddWithValue("request",context.SourceRequestId);command.Parameters.AddWithValue("context",JsonSerializer.Serialize(context,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        command.Parameters.AddWithValue("root",new string('e',64));await command.ExecuteNonQueryAsync(Ct);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>tx.CommitAsync(Ct));
        Assert.Equal("23514",error.SqlState);
        await using var other=await Open();Assert.Equal(0,await Count(other,null,context.EvidenceId,"manifest"));
    }

    private sealed class FailingStream(bool cancelled):Stream
    {
        private int sent;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken cancellationToken=default)
        {
            if(sent>=131072)throw cancelled?new OperationCanceledException():new IOException("synthetic source failure");
            int n=Math.Min(buffer.Length,65536);buffer.Span[..n].Fill((byte)'a');sent+=n;return ValueTask.FromResult(n);
        }
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override void Flush()=>throw new NotSupportedException();public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override long Seek(long o,SeekOrigin x)=>throw new NotSupportedException();public override void SetLength(long v)=>throw new NotSupportedException();
        public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}

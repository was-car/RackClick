using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationGroupEvidenceRepositoryTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static Guid Fixture(string name)
    {
        var path=Environment.GetEnvironmentVariable("RACKCLICK_GROUP_REPOSITORY_FIXTURE")??throw new InvalidOperationException("Private synthetic fixture required");
        using var doc=JsonDocument.Parse(File.ReadAllText(path));return doc.RootElement.GetProperty(name).GetGuid();
    }
    private static async Task<NpgsqlConnection> Open(bool owner=false)
    {
        var key=owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG";
        var connection=Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Fresh isolated repository database required");
        var db=new NpgsqlConnection(connection);await db.OpenAsync(Ct);
        if(!owner)
        {
            await using var guard=new NpgsqlCommand("""
              SELECT NOT r.rolsuper AND current_user<>pg_get_userbyid(d.datdba)
               AND NOT has_schema_privilege(current_user,'public','CREATE')
              FROM pg_roles r CROSS JOIN pg_database d WHERE r.rolname=current_user AND d.datname=current_database()
              """,db);
            Assert.True((bool)(await guard.ExecuteScalarAsync(Ct))!);
        }
        else
        {
            await using var guard=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
            Assert.True((bool)(await guard.ExecuteScalarAsync(Ct))!);
        }
        return db;
    }
    private static async Task<string> Scalar(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {
        await using var query=new NpgsqlCommand(sql,db,tx);foreach(var (name,value)in values)query.Parameters.AddWithValue(name,value);
        return Convert.ToString(await query.ExecuteScalarAsync(Ct),System.Globalization.CultureInfo.InvariantCulture)!;
    }
    private static async Task<(Guid Op,Guid Request,long Before,long After)> Receipt(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        var operation=Guid.NewGuid();var request=Guid.NewGuid();
        long before=long.Parse(await Scalar(db,tx,"SELECT revision FROM customer WHERE id=@id",("id",Fixture("customer"))),System.Globalization.CultureInfo.InvariantCulture);
        await using var insert=new NpgsqlCommand("""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
          VALUES(@operation,@house,@actor,@request,'inventory.device.editPortGroups',@device,
            jsonb_build_object('customerId',@customer,'revision',@before,'data','{}'::jsonb),
            jsonb_build_object('customerId',@customer,'revision',@after,'data','{}'::jsonb));
          INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
          VALUES(@house,@actor,@request,repeat('a',64),jsonb_build_object('customerId',@customer,'revision',@after,
            'requestId',@request,'operationId',@operation,'result',jsonb_build_object('resourceId',@device,'createdIds','[]'::jsonb,'removedIds','[]'::jsonb)));
          UPDATE customer SET revision=@after WHERE id=@customer;
          """,db,tx);
        foreach(var (name,value)in new[]{("operation",operation),("request",request),("house",Fixture("house")),("actor",Fixture("actor")),("customer",Fixture("customer")),("device",Fixture("device"))})insert.Parameters.AddWithValue(name,value);
        insert.Parameters.AddWithValue("before",before);insert.Parameters.AddWithValue("after",before+1);await insert.ExecuteNonQueryAsync(Ct);
        return(operation,request,before,before+1);
    }
    private static async Task<CompensationGroupEvidencePublication> Capture(NpgsqlConnection db,NpgsqlTransaction tx)
    {
        var draft=await CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,Fixture("house"),Fixture("customer"),Fixture("device"),Ct);
        await Scalar(db,tx,"UPDATE inventory_port_group SET name='Renamed Ω' WHERE id=@id RETURNING name",("id",Fixture("group")));
        await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,draft,Ct);
        var receipt=await Receipt(db,tx);
        return await CompensationGroupEvidenceRepository.SealAsync(db,tx,draft,Fixture("actor"),receipt.Op,receipt.Request,receipt.Before,receipt.After,Ct);
    }
    [Fact]
    public async Task ServerRowsCommitAsTwelveBoundSectionsAndVerifyAfterReopen()
    {
        CompensationGroupEvidencePublication published;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {published=await Capture(db,tx);Assert.Equal(12,published.Document.Sections.Count);await tx.CommitAsync(Ct);}
        await using var reopened=await Open();await using var read=await reopened.BeginTransactionAsync(Ct);
        var actual=await CompensationGroupEvidenceRepository.VerifyAsync(reopened,read,published.Identity,Ct);
        Assert.Equal(published.Document.RootSha256,actual.Document.RootSha256);Assert.Equal(published.Identity,actual.Identity);
        Assert.Equal("12",await Scalar(reopened,read,"SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id",("id",actual.Identity.EvidenceId)));
    }
    [Fact]
    public async Task ForeignContextIsHiddenAndOriginalBytesRemainUnchanged()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);var published=await Capture(db,tx);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationGroupEvidenceRepository.VerifyAsync(db,tx,published.Identity with{CustomerId=Guid.NewGuid()},Ct));Assert.Equal(404,error.Status);
        var original=await CompensationGroupEvidenceRepository.VerifyAsync(db,tx,published.Identity,Ct);Assert.Equal(published.Document.RootSha256,original.Document.RootSha256);
        await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task OuterRollbackRemovesRowsPartsRootAndOriginalReceiptTogether()
    {
        Guid evidence,operation;
        await using(var db=await Open())await using(var tx=await db.BeginTransactionAsync(Ct))
        {var value=await Capture(db,tx);evidence=value.Identity.EvidenceId;operation=value.Identity.SourceOperationId;await tx.RollbackAsync(Ct);}
        await using var check=await Open();await using var read=await check.BeginTransactionAsync(Ct);
        Assert.Equal("0",await Scalar(check,read,"SELECT count(*) FROM inventory_compensation_group_document WHERE evidence_id=@id",("id",evidence)));
        Assert.Equal("0",await Scalar(check,read,"SELECT count(*) FROM inventory_compensation_group_row WHERE evidence_id=@id",("id",evidence)));
        Assert.Equal("0",await Scalar(check,read,"SELECT count(*) FROM audit_event WHERE id=@id",("id",operation)));
    }
    [Fact]
    public async Task CorruptedCanonicalSourceIsRejectedBeforeAnyManifestIsPublished()
    {
        // Owner token is deliberate adversarial fixture access, not the production role.
        await using var db=await Open(owner:true);await using var tx=await db.BeginTransactionAsync(Ct);
        var draft=await CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,Fixture("house"),Fixture("customer"),Fixture("device"),Ct);
        await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,draft,Ct);var receipt=await Receipt(db,tx);
        await Scalar(db,tx,"UPDATE inventory_compensation_group_row_part SET data=set_byte(data,0,120) WHERE evidence_id=@id AND section='beforeGroups' RETURNING part_index",("id",draft.EvidenceId));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationGroupEvidenceRepository.SealAsync(db,tx,draft,Fixture("actor"),receipt.Op,receipt.Request,receipt.Before,receipt.After,Ct));Assert.Equal(422,error.Status);
        Assert.Equal("0",await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_evidence_manifest WHERE evidence_id=@id",("id",draft.EvidenceId)));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CorruptedPublishedTransportCannotBeAcceptedFromValidSourceRows()
    {
        await using var db=await Open(owner:true);await using var tx=await db.BeginTransactionAsync(Ct);var published=await Capture(db,tx);
        await Scalar(db,tx,"""
          UPDATE inventory_compensation_evidence_part SET data=set_byte(data,0,120),part_sha256=encode(sha256(set_byte(data,0,120)),'hex')
          WHERE evidence_id=@id AND section='beforeGroups' AND part_index=0 RETURNING part_index
          """,("id",published.Identity.EvidenceId));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationGroupEvidenceRepository.VerifyAsync(db,tx,published.Identity,Ct));Assert.Equal(422,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task MoreThanEightMiBInOneNativeRowStreamsAndRetainsMultibyteText()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        // A native row larger than legacy8MiB proves no inherited evidence ceiling.
        string note=new string('x',9*1024*1024)+"😀 Ω 東京";
        await using(var update=new NpgsqlCommand("UPDATE inventory_connection SET note=@note WHERE id=@id",db,tx))
        {update.Parameters.AddWithValue("note",note);update.Parameters.AddWithValue("id",Fixture("connection"));await update.ExecuteNonQueryAsync(Ct);}
        var published=await Capture(db,tx);var before=published.Document.Sections.Single(x=>x.Context.Section=="beforeConnections");
        Assert.True(before.ByteLength>8*1024*1024);Assert.True(before.PartCount>128);
        var verified=await CompensationGroupEvidenceRepository.VerifyAsync(db,tx,published.Identity,Ct);Assert.Equal(published.Document.RootSha256,verified.Document.RootSha256);
        Assert.Equal(note,await Scalar(db,tx,"SELECT row_data->>'note' FROM inventory_compensation_group_row WHERE evidence_id=@id AND section='beforeConnections'",("id",published.Identity.EvidenceId)));
        await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ValidTransportCannotAuthorizeAnImpossibleForwardDelta()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var draft=await CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,Fixture("house"),Fixture("customer"),Fixture("device"),Ct);
        // editPortGroups cannot change the literal label of a retained port.
        await Scalar(db,tx,"UPDATE inventory_port SET label='impossible editor mutation' WHERE id=@id RETURNING label",("id",Fixture("port")));
        await CompensationGroupEvidenceRepository.CaptureAfterAsync(db,tx,draft,Ct);var receipt=await Receipt(db,tx);
        Assert.Equal("True",await Scalar(db,tx,"SELECT rc_comp_group_source_valid(@ev,@h,@c,@d)",("ev",draft.EvidenceId),("h",Fixture("house")),("c",Fixture("customer")),("d",Fixture("device"))));
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationGroupEvidenceRepository.SealAsync(db,tx,draft,Fixture("actor"),receipt.Op,receipt.Request,receipt.Before,receipt.After,Ct));
        Assert.Equal(422,error.Status);Assert.Equal("0",await Scalar(db,tx,"SELECT count(*) FROM inventory_compensation_group_document WHERE evidence_id=@id",("id",draft.EvidenceId)));
    }
    [Fact]
    public async Task PreCancelledCaptureDoesNotWriteRowsOrDamageTheCallerTransaction()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);using var stopped=new CancellationTokenSource();await stopped.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>CompensationGroupEvidenceRepository.CaptureBeforeAsync(db,tx,Fixture("house"),Fixture("customer"),Fixture("device"),stopped.Token));
        Assert.Equal("1",await Scalar(db,tx,"SELECT 1"));await tx.RollbackAsync(Ct);
    }
}

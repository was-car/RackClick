using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

// Independent reviewer probes. Only the coordinator runs these against a new
// disposable PG cluster; all commands use the actual HTTP host and runtime role.
[Collection("MfaHttp")]
public sealed class InventoryGlobalRestoreReviewTests
{
    private const string Root="/api/v1/admin/inventory-data/replacement";
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static string S(JsonNode n,string k)=>n[k]!.GetValue<string>();
    private static string Base(Guid c)=>$"/api/v1/customers/{c:D}";
    private static readonly string[] Collections=["sites","buildings","rooms","racks","devices","portGroups","ports","connections"];
    private sealed record Scope(Guid Customer,Guid Rack);
    private static JsonObject EmptyCustomer(Guid id)
    {
        var inventory=new JsonObject();foreach(string collection in Collections)inventory[collection]=new JsonArray();
        return new JsonObject{["id"]=id.ToString("D"),["name"]="Independent native source",["revision"]=1,["inventory"]=inventory};
    }
    private static JsonObject Native(JsonObject customer)=>new(){["formatVersion"]=1,["kind"]="RackClickInventoryBackup",["schemaVersion"]=48,["createdAt"]="2026-12-02T00:00:00Z",["customers"]=new JsonArray(customer)};
    private static JsonObject Input(JsonObject native)
    {
        byte[] bytes=Encoding.UTF8.GetBytes(native.ToJsonString());
        return new JsonObject{["contentBase64"]=Convert.ToBase64String(bytes),["archiveSha256"]=Convert.ToHexStringLower(SHA256.HashData(bytes))};
    }
    private static async Task<Scope> Seed(Harness h)
    {
        var c=Guid.NewGuid();var r=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Independent restore customer',1); INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u,properties) VALUES(@r,@h,@c,'Before command','',24,'{}')",("c",c),("r",r),("h",h.Lab.House));
        return new(c,r);
    }
    private static async Task<JsonObject> Archive(Harness h)
    {
        using var r=await h.Send("POST","/backup",new{},await h.Revision());
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));
        var data=(await h.Json(r))["archive"]!;
        return new JsonObject{["contentBase64"]=data["contentBase64"]!.DeepClone(),["archiveSha256"]=data["sha256"]!.DeepClone()};
    }
    private static async Task<JsonObject> Plan(Harness h,JsonObject archive,long revision)
    {
        using var r=await h.Send("POST",Root+"/preview",archive,revision);
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);
    }
    private static Task<HttpResponseMessage> Commit(Harness h,JsonObject plan)
        =>h.Send("POST",Root+"/plans/"+S(plan,"planId")+"/commit",new{planSha256=S(plan,"planSha256"),archiveSha256=S(plan,"archiveSha256"),rescueSha256=S(plan["rescue"]!,"sha256"),confirmation="REPLACE GLOBAL INVENTORY"},plan["systemhausRevision"]!.GetValue<long>());
    private static async Task<JsonObject> Command(Harness h,Scope f,string type,object payload,long revision)
    {
        using var r=await h.Send("POST",Base(f.Customer)+"/commands",new{type,payload},revision);
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));return await h.Json(r);
    }
    private static async Task<JsonObject> Consent(Harness h,Scope f,Guid operation,long revision,bool redo=false)
    {
        // Existing lab bootstrap omits this production-authorized seven-argument
        // function grant. Add only the exact grant, not DDL rights or ownership.
        var runtime=new NpgsqlConnectionStringBuilder(h.Lab.RuntimeConnection).Username!;
        using var quote=new NpgsqlCommandBuilder();
        await h.Lab.Execute("GRANT EXECUTE ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO "+quote.QuoteIdentifier(runtime));
        string type=redo?"operations.redo":"operations.compensate";
        using var r=await h.Send("POST",Base(f.Customer)+"/commands/preview",new{type,payload=new{operationId=operation}},revision);
        Assert.True(r.StatusCode==HttpStatusCode.OK,await r.Content.ReadAsStringAsync(Ct));var p=await h.Json(r);
        using var ack=await h.Send("POST",Base(f.Customer)+"/compensation/previews/"+S(p,"previewId")+"/ack",new{previewId=S(p,"previewId"),expectedRevision=revision,acknowledgedImpact=true,reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false},revision);
        Assert.True(ack.StatusCode==HttpStatusCode.OK,await ack.Content.ReadAsStringAsync(Ct));return await h.Json(ack);
    }
    private static async Task<string> State(Harness h)
    {
        string[] tables=["systemhaus","customer","inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group","inventory_port","inventory_connection","inventory_connection_endpoint","operation","audit_event","inventory_compensation_operation_metadata","inventory_compensation_consent_use"];
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var db=await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach(string table in tables)
        {
            await using var q=new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM "+table+" t",db);
            hash.AppendData(Encoding.UTF8.GetBytes(table+":"+await q.ExecuteScalarAsync(Ct)+"\n"));
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    [Theory]
    [InlineData("preview",false)]
    [InlineData("commit",false)]
    [InlineData("preview",true)]
    [InlineData("commit",true)]
    public async Task CurrentAuthorityAndExpiryAreRecheckedAfterAnObservedHouseLockWait(string step,bool expireSession)
    {
        await using var h=await Harness.Create();_=await Seed(h);var archive=await Archive(h);long revision=await h.Revision();
        JsonObject? p=step=="commit"?await Plan(h,archive,revision):null;
        await using var blocker=await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);await using var tx=await blocker.BeginTransactionAsync(Ct);
        await using(var hold=new NpgsqlCommand("SELECT id FROM systemhaus WHERE id=@h FOR UPDATE",blocker,tx))
        {hold.Parameters.AddWithValue("h",h.Lab.House);await hold.ExecuteScalarAsync(Ct);}
        Task<HttpResponseMessage> pending=step=="preview"?h.Send("POST",Root+"/preview",archive,revision):Commit(h,p!);
        bool observed=false;
        try
        {
            for(int i=0;i<200;i++)
            {
                await using var q=new NpgsqlCommand("SELECT count(*) FROM pg_locks WHERE NOT granted AND pg_backend_pid()=ANY(pg_blocking_pids(pid))",blocker,tx);
                if(Convert.ToInt64(await q.ExecuteScalarAsync(Ct))>0){observed=true;break;}await Task.Delay(20,Ct);
            }
            Assert.True(observed,"Actual runtime request must wait on the retained House lock before revocation/expiry");
            if(expireSession)await h.Lab.Execute("UPDATE app_session SET expires_at=clock_timestamp()-interval '1 second' WHERE user_id=@a",("a",h.Lab.Admin.Id));
            else await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='reports.export'");
        }
        finally{await tx.RollbackAsync(CancellationToken.None);}
        string before=await State(h);using var denied=await pending;
        Assert.Equal(expireSession?HttpStatusCode.Unauthorized:HttpStatusCode.Forbidden,denied.StatusCode);
        Assert.Equal(before,await State(h));
    }

    [Fact]
    public async Task FailedGlobalCommitLeavesAnActualPreviouslyIssuedUndoConsentUsable()
    {
        await using var h=await Harness.Create();var f=await Seed(h);
        var change=await Command(h,f,"rack.update",new{id=f.Rack,name="After command"},1);Guid operation=Guid.Parse(S(change,"operationId"));
        var consent=await Consent(h,f,operation,2);var archive=await Archive(h);var plan=await Plan(h,archive,await h.Revision());
        await h.Lab.Execute("CREATE FUNCTION review_reject_global_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action='inventory.global.restore.commit' THEN RAISE EXCEPTION 'synthetic review rejection'; END IF; RETURN NEW; END $$; CREATE TRIGGER review_reject_global_audit BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION review_reject_global_audit()");
        string before=await State(h);using(var rejected=await Commit(h,plan))Assert.Equal(HttpStatusCode.ServiceUnavailable,rejected.StatusCode);Assert.Equal(before,await State(h));
        await h.Lab.Execute("DROP TRIGGER review_reject_global_audit ON audit_event; DROP FUNCTION review_reject_global_audit()");
        h.Client.DefaultRequestHeaders.Add("X-RackClick-Consent-Id",S(consent,"consentId"));
        try
        {
            var undone=await Command(h,f,"operations.compensate",new{operationId=operation},2);Assert.Equal(3,undone["revision"]!.GetValue<long>());
            Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM inventory_rack WHERE id=@r AND name='Before command'",("r",f.Rack)));
        }
        finally{h.Client.DefaultRequestHeaders.Remove("X-RackClick-Consent-Id");}
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessfulGlobalCommitInvalidatesActualPendingUndoOrRedoAndKeepsThePersistentCausalFence(bool redo)
    {
        await using var h=await Harness.Create();var f=await Seed(h);
        var change=await Command(h,f,"rack.update",new{id=f.Rack,name="After command"},1);Guid operation=Guid.Parse(S(change,"operationId"));long revision=2;
        if(redo)
        {
            var undoConsent=await Consent(h,f,operation,revision);
            h.Client.DefaultRequestHeaders.Add("X-RackClick-Consent-Id",S(undoConsent,"consentId"));
            try{operation=Guid.Parse(S(await Command(h,f,"operations.compensate",new{operationId=operation},revision),"operationId"));}
            finally{h.Client.DefaultRequestHeaders.Remove("X-RackClick-Consent-Id");}
            revision++;
        }
        var consent=await Consent(h,f,operation,revision,redo);var archive=await Archive(h);var plan=await Plan(h,archive,await h.Revision());
        using(var restored=await Commit(h,plan))Assert.True(restored.StatusCode==HttpStatusCode.OK,await restored.Content.ReadAsStringAsync(Ct));
        long after=revision+1;Assert.Equal(after,await h.Lab.Count("SELECT revision FROM customer WHERE id=@c",("c",f.Customer)));
        string before=await State(h);string type=redo?"operations.redo":"operations.compensate";
        h.Client.DefaultRequestHeaders.Add("X-RackClick-Consent-Id",S(consent,"consentId"));
        try
        {
            // Deliberately use the CURRENT revision: this must reject the old
            // consent itself, rather than only the stale If-Match header.
            using var oldConsent=await h.Send("POST",Base(f.Customer)+"/commands",new{type,payload=new{operationId=operation}},after);
            Assert.Equal(HttpStatusCode.NotFound,oldConsent.StatusCode);
        }
        finally{h.Client.DefaultRequestHeaders.Remove("X-RackClick-Consent-Id");}
        using var resurrect=await h.Send("POST",Base(f.Customer)+"/commands/preview",new{type,payload=new{operationId=operation}},after);
        Assert.Equal(HttpStatusCode.Conflict,resurrect.StatusCode);Assert.Equal(before,await State(h));
    }

    [Fact]
    public async Task FinalUnionOfFiveHundredAndOneCustomersIsRejectedBeforePublishingThePlanOrChangingData()
    {
        await using var h=await Harness.Create();_=await Seed(h);
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) SELECT gen_random_uuid(),@h,'Current retained '||n,1 FROM generate_series(1,499) n",("h",h.Lab.House));
        Assert.Equal(500,await h.Lab.Count("SELECT count(*) FROM customer"));
        var input=Input(Native(EmptyCustomer(Guid.NewGuid())));long revision=await h.Revision();string before=await State(h);
        using var rejected=await h.Send("POST",Root+"/preview",input,revision);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,rejected.StatusCode);Assert.Equal("inventory_archive_too_large",S(await h.Json(rejected),"error"));Assert.Equal(before,await State(h));
    }

    [Fact]
    public async Task IncomingInventoryIdentityCannotReuseAnAbsentRetainedCustomerIdentity()
    {
        await using var h=await Harness.Create();var f=await Seed(h);Guid absent=Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Absent retained customer',1)",("c",absent),("h",h.Lab.House));
        var customer=EmptyCustomer(f.Customer);customer["inventory"]!["sites"]!.AsArray().Add(new JsonObject{["id"]=absent.ToString("D"),["name"]="Colliding native site",["properties"]=new JsonObject()});
        long revision=await h.Revision();string before=await State(h);
        using var rejected=await h.Send("POST",Root+"/preview",Input(Native(customer)),revision);
        Assert.Equal(HttpStatusCode.Conflict,rejected.StatusCode);Assert.Equal("inventory_global_restore_conflict",S(await h.Json(rejected),"error"));Assert.Equal(before,await State(h));
    }

    [Fact]
    public async Task InstalledSchemaRejectsASecondHouseWithoutRelaxingItsBoundaryForTheFixture()
    {
        await using var h=await Harness.Create();_=await Seed(h);string before=await State(h);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>h.Lab.Execute("INSERT INTO systemhaus(id,name,revision) VALUES(@h,'Foreign review House',1)",("h",Guid.NewGuid())));
        Assert.Equal("23505",error.SqlState);Assert.Equal("one_systemhaus_per_installation",error.ConstraintName);Assert.Equal(before,await State(h));
        // A second House is structurally impossible in an installation. The
        // backend's foreign-House collision predicate remains defense in depth,
        // not an HTTP branch exercised by weakening this production constraint.
    }

    [Fact]
    public async Task AForeignHouseClaimIsRejectedByTheForeignKeyAndTheClosedNativeInput()
    {
        await using var h=await Harness.Create();var f=await Seed(h);Guid foreignHouse=Guid.NewGuid();long revision=await h.Revision();string before=await State(h);
        var error=await Assert.ThrowsAsync<PostgresException>(()=>h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Foreign review customer',1)",("c",Guid.NewGuid()),("h",foreignHouse)));
        Assert.Equal("23503",error.SqlState);Assert.Equal(before,await State(h));
        var customer=EmptyCustomer(f.Customer);customer["systemhausId"]=foreignHouse.ToString("D");
        using var rejected=await h.Send("POST",Root+"/preview",Input(Native(customer)),revision);
        Assert.Equal(HttpStatusCode.UnprocessableEntity,rejected.StatusCode);Assert.Equal(before,await State(h));
    }
}

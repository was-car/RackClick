using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventoryRc9CsvExportFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private const string Route = "/api/v1/exports/rc9-connections-csv";
    private sealed record Scope(Guid Customer, Guid Rack, string Name);
    private static object Intent(IEnumerable<Scope> scopes, string scope = "customers", string language = "en") => new
    { formatVersion = 1, scope, language, customers = scopes.OrderBy(item => item.Customer.ToString("D"), StringComparer.Ordinal).Select(item => new { customerId = item.Customer, revision = 1 }).ToArray() };
    private static string Digest(Harness h, IEnumerable<Scope> scopes, string scope = "customers", string language = "en")
    {
        // Independent, literal canonical-key order matching the documented profile.
        var value = new JsonObject { ["action"] = "reports.rc9Csv.export", ["actorId"] = h.Lab.Admin.Id.ToString("D"), ["houseId"] = h.Lab.House.ToString("D"),
            ["intent"] = new JsonObject { ["customers"] = new JsonArray(scopes.OrderBy(item => item.Customer.ToString("D"), StringComparer.Ordinal).Select(item => (JsonNode)new JsonObject { ["customerId"] = item.Customer.ToString("D"), ["revision"] = 1 }).ToArray()),
                ["formatVersion"] = 1, ["language"] = language, ["scope"] = scope }, ["version"] = 1 };
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value.ToJsonString())));
    }
    private static async Task OnlyScopeGrants(Harness h, params Scope[] scopes)
    {
        Guid group = Guid.NewGuid();
        await h.Lab.Execute("DELETE FROM permission_grant WHERE systemhaus_id=@h; INSERT INTO user_group(id,systemhaus_id,name) VALUES(@g,@h,'CSV scoped export'); INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@h,@a,@g)", ("h", h.Lab.House), ("g", group), ("a", h.Lab.Admin.Id));
        foreach (var target in scopes)
            foreach (string capability in new[] { "inventory.read", "reports.export" })
                await h.Lab.Execute("INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) VALUES(@id,@h,@g,@cap,@c)", ("id", Guid.NewGuid()), ("h", h.Lab.House), ("g", group), ("cap", capability), ("c", target.Customer));
    }
    private static async Task<Scope> Seed(Harness h, string name)
    {
        Guid customer = Guid.NewGuid(), rack = Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,@name,1)", ("c", customer), ("h", h.Lab.House), ("name", name));
        await h.Lab.Execute("INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u,properties) VALUES(@r,@h,@c,'Rack','',24,'{}')", ("r", rack), ("h", h.Lab.House), ("c", customer));
        var ports = new List<Guid>();
        foreach (var item in new[] { (Name: "A", Order: 0), (Name: "B", Order: 1) })
        {
            Guid device = Guid.NewGuid(), group = Guid.NewGuid(), port = Guid.NewGuid(); ports.Add(port);
            await h.Lab.Execute("INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties) VALUES(@d,@h,@c,'rackEquipment',@r,@n,1,@o,'{}')", ("d", device), ("h", h.Lab.House), ("c", customer), ("r", rack), ("n", item.Name), ("o", item.Order));
            await h.Lab.Execute("INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@g,@h,@c,@d,'rj45','Main','',0)", ("g", group), ("h", h.Lab.House), ("c", customer), ("d", device));
            await h.Lab.Execute("INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,power_role,properties) VALUES(@p,@h,@c,@d,@g,'rj45',1,0,'','free',false,'front','unspecified','{}')", ("p", port), ("h", h.Lab.House), ("c", customer), ("d", device), ("g", group));
        }
        Guid connection = Guid.NewGuid();
        // The two-endpoint constraint is deferred to commit. Seed the physical
        // cable and both endpoints together, just as a product transaction does.
        await h.Lab.Execute("BEGIN; INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,color,patch,properties) VALUES(@id,@h,@c,'CSV fixture',NULL,'planned','{}'); INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id) VALUES(@h,@c,@id,0,@a),(@h,@c,@id,1,@b); COMMIT", ("h", h.Lab.House), ("c", customer), ("id", connection), ("a", ports[0]), ("b", ports[1]));
        return new(customer, rack, name);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidCustomerAndExplicitTwoCustomerUnionHaveTheIntegratedProfile(bool union)
    {
        await using var h = await Harness.Create(); var first = await Seed(h, "First Ω"); var second = await Seed(h, "Second Ä");
        var targets = (union ? new[] { first, second } : new[] { first }).OrderBy(item => item.Customer).Select(item => new { customerId = item.Customer, revision = 1 }).ToArray();
        using var response = await h.Send("POST", Route, new { formatVersion = 1, scope = union ? "customers" : "customer", language = "es", customers = targets });
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var receipt = await h.Json(response); Assert.Equal("inventoryRc9CsvExport", receipt["kind"]!.GetValue<string>());
        var report = receipt["report"]!; Assert.Equal(union ? 2 : 1, report["rowCount"]!.GetValue<int>());
        Assert.Equal("rc9-integrated-connections-v1", report["format"]!.GetValue<string>()); Assert.Equal("spreadsheet-safe-apostrophe-v1", report["csvValueEncoding"]!.GetValue<string>());
        byte[] bytes = Convert.FromBase64String(report["contentBase64"]!.GetValue<string>()); Assert.Equal(new byte[] { 0xef, 0xbb, 0xbf }, bytes[..3]);
        Assert.StartsWith(union ? "\"Cliente\",\"Rack\",\"From Device\"" : "\"Rack\",\"From Device\"", Encoding.UTF8.GetString(bytes[3..]));
        Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM inventory_connection")); Assert.Equal(2, await h.Lab.Count("SELECT sum(revision)::bigint FROM customer"));
    }

    [Fact]
    public async Task ScopedExporterWithoutGlobalAdministrationCanExportAndRecoverBothAuthorizedCustomers()
    {
        await using var h = await Harness.Create(); var first = await Seed(h, "First"); var second = await Seed(h, "Second"); var scopes = new[] { first, second };
        await OnlyScopeGrants(h, scopes); Guid key = Guid.NewGuid(); string digest = Digest(h, scopes);
        using var response = await h.Send("POST", Route, Intent(scopes), requestId: key); Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var receipt = await h.Json(response); Assert.Equal(digest, receipt["intentSha256"]!.GetValue<string>());
        await h.Lab.Execute("UPDATE customer SET revision=revision+1 WHERE systemhaus_id=@h", ("h", h.Lab.House));
        using var historical = await h.Send("GET", Route + $"/operations/{key:D}?intentSha256={digest}"); Assert.Equal(HttpStatusCode.OK, historical.StatusCode);
        Assert.True(JsonNode.DeepEquals(receipt, (await h.Json(historical))["operation"]));
        using var replay = await h.Send("POST", Route, Intent(scopes), requestId: key); Assert.Equal(HttpStatusCode.OK, replay.StatusCode); Assert.True(JsonNode.DeepEquals(receipt, await h.Json(replay)));
    }
    [Fact]
    public async Task OneDeniedUnionScopeCreatesNoArtifactAuditOrPartialReportAndRevocationBlocksHistoricalBytes()
    {
        await using var h = await Harness.Create(); var first = await Seed(h, "First"); var second = await Seed(h, "Second"); var scopes = new[] { first, second };
        await OnlyScopeGrants(h, first); long operations = await h.Lab.Count("SELECT count(*) FROM operation"), audits = await h.Lab.Count("SELECT count(*) FROM audit_event");
        using var denied = await h.Send("POST", Route, Intent(scopes)); Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        Assert.Equal(operations, await h.Lab.Count("SELECT count(*) FROM operation")); Assert.Equal(audits, await h.Lab.Count("SELECT count(*) FROM audit_event"));
        await OnlyScopeGrants(h, scopes); Guid key = Guid.NewGuid(); string digest = Digest(h, scopes);
        using var created = await h.Send("POST", Route, Intent(scopes), requestId: key); Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        await h.Lab.Execute("DELETE FROM permission_grant WHERE systemhaus_id=@h AND customer_id=@c AND capability='reports.export'", ("h", h.Lab.House), ("c", second.Customer));
        using var forbidden = await h.Send("GET", Route + $"/operations/{key:D}?intentSha256={digest}"); Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.DoesNotContain("contentBase64", await forbidden.Content.ReadAsStringAsync(Ct));
        using var generic = await h.Send("GET", $"/api/v1/customers/{first.Customer:D}/operations/{key:D}"); Assert.Equal(HttpStatusCode.NotFound, generic.StatusCode);
    }
    [Fact]
    public async Task CancellationFencesTheOriginalIntentAndCannotUndoAnAlreadyGeneratedReport()
    {
        await using var h = await Harness.Create(); var first = await Seed(h, "First"); var scopes = new[] { first }; var body = Intent(scopes, "customer"); string hash = Digest(h, scopes, "customer"); Guid key = Guid.NewGuid();
        string cancel = Route + $"/operations/{key:D}/cancel?intentSha256={hash}";
        using var cancelled = await h.Send("POST", cancel, body, requestId: key); Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode); Assert.Equal("cancelled", (await h.Json(cancelled))["state"]!.GetValue<string>());
        using var attempted = await h.Send("POST", Route, body, requestId: key); Assert.Equal(HttpStatusCode.Conflict, attempted.StatusCode); Assert.Equal("operation_cancelled", (await h.Json(attempted))["error"]!.GetValue<string>());
        using var recovered = await h.Send("GET", Route + $"/operations/{key:D}?intentSha256={hash}"); Assert.Equal("cancelled", (await h.Json(recovered))["state"]!.GetValue<string>());
        Guid committed = Guid.NewGuid(); using var generated = await h.Send("POST", Route, body, requestId: committed); Assert.Equal(HttpStatusCode.OK, generated.StatusCode); var receipt = await h.Json(generated);
        using var after = await h.Send("POST", Route + $"/operations/{committed:D}/cancel?intentSha256={hash}", body, requestId: committed); Assert.Equal(HttpStatusCode.OK, after.StatusCode); Assert.True(JsonNode.DeepEquals(receipt, (await h.Json(after))["operation"]));
    }
    [Fact]
    public async Task SourceRevisionAndAuditFailureLeaveNoReportReceiptOrInventoryMutation()
    {
        await using var h = await Harness.Create(); var first = await Seed(h, "First"); var scopes = new[] { first }; var body = Intent(scopes, "customer");
        await h.Lab.Execute("UPDATE customer SET revision=2 WHERE id=@c", ("c", first.Customer));
        long operations = await h.Lab.Count("SELECT count(*) FROM operation");
        using var stale = await h.Send("POST", Route, body); Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode); Assert.Equal(operations, await h.Lab.Count("SELECT count(*) FROM operation"));
        await h.Lab.Execute("UPDATE customer SET revision=1 WHERE id=@c; CREATE FUNCTION rc9_csv_fixture_fail() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action='reports.rc9Csv.generate' THEN RAISE EXCEPTION 'synthetic report audit failure'; END IF; RETURN NEW; END $$; CREATE TRIGGER rc9_csv_fixture_fail BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION rc9_csv_fixture_fail()", ("c", first.Customer));
        using var failed = await h.Send("POST", Route, body); Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal(operations, await h.Lab.Count("SELECT count(*) FROM operation")); Assert.Equal(1, await h.Lab.Count("SELECT revision FROM customer WHERE id=@c", ("c", first.Customer))); Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM inventory_connection"));
    }
    [Fact]
    public async Task FiveHundredReferencesUseTheDeclaredBodyBudgetAndFiveHundredAndOneAreRejected()
    {
        await using var h = await Harness.Create(); await OnlyScopeGrants(h);
        var targets = Enumerable.Range(0, 500).Select(_ => new { customerId = Guid.NewGuid(), revision = 1 }).ToArray();
        using var acceptedBudget = await h.Send("POST", Route, new { formatVersion = 1, scope = "customers", language = "en", customers = targets }); Assert.Equal(HttpStatusCode.NotFound, acceptedBudget.StatusCode);
        using var tooMany = await h.Send("POST", Route, new { formatVersion = 1, scope = "customers", language = "en", customers = targets.Append(new { customerId = Guid.NewGuid(), revision = 1 }).ToArray() }); Assert.Equal(HttpStatusCode.UnprocessableEntity, tooMany.StatusCode);
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation"));
    }
}

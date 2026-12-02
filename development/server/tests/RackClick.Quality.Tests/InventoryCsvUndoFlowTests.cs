using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Server;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventoryCsvUndoFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static string S(JsonNode node, string key) => node[key]!.GetValue<string>();
    private static async Task GrantConsentFixture(Harness h)
    {
        // AccountLab creates its own restricted runtime role. Bootstrap as owner
        // cannot grant this private function to a role it was not given.
        const string prefix = "rc_mfa_dashboard_runtime_";
        string role = new NpgsqlConnectionStringBuilder(h.Lab.RuntimeConnection).Username ?? "";
        Assert.StartsWith(prefix, role); Assert.True(Guid.TryParseExact(role[prefix.Length..], "N", out _));
        using var identifier = new NpgsqlCommandBuilder();
        await h.Lab.Execute("GRANT EXECUTE ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO " + identifier.QuoteIdentifier(role));
    }
    private static async Task<JsonObject> Ok(Harness h, string method, string path, object? body = null, long? revision = null, Guid? requestId = null)
    {
        using var response = await h.Send(method, path, body, revision, requestId);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct)); return await h.Json(response);
    }
    private static async Task<JsonObject> Inverse(Harness h, string path, Guid operation, long revision, bool redo)
    {
        string type = redo ? "operations.redo" : "operations.compensate"; var body = new { type, payload = new { operationId = operation } };
        var preview = await Ok(h, "POST", path + "/commands/preview", body, revision); string previewId = S(preview, "previewId");
        var ack = await Ok(h, "POST", path + "/compensation/previews/" + previewId + "/ack", new
        {
            previewId, expectedRevision = revision, acknowledgedImpact = true, reservedPortIds = Array.Empty<Guid>(), acknowledgedReserved = false
        }, revision);
        h.Client.DefaultRequestHeaders.Add(InventoryCompensationEndpoints.ConsentHeader, S(ack, "consentId"));
        try { return await Ok(h, "POST", path + "/commands", body, revision); }
        finally { h.Client.DefaultRequestHeaders.Remove(InventoryCompensationEndpoints.ConsentHeader); }
    }

    [Fact]
    public async Task CsvCommitHasTheExistingBatchUndoRedoWithStableCableIdentityAndLiteralNote()
    {
        await using var h = await Harness.Create(); Guid customer = Guid.NewGuid(), rack = Guid.NewGuid();
        await GrantConsentFixture(h);
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'CSV undo fixture',1)", ("c", customer), ("h", h.Lab.House));
        await h.Lab.Execute("INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u,properties) VALUES(@r,@h,@c,'CSV rack','',24,'{}')", ("r", rack), ("h", h.Lab.House), ("c", customer));
        foreach (var item in new[] { (Name: "A", Order: 0), (Name: "B", Order: 1) })
        {
            Guid device = Guid.NewGuid(), group = Guid.NewGuid(), port = Guid.NewGuid();
            await h.Lab.Execute("INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,properties) VALUES(@d,@h,@c,'rackEquipment',@r,@n,1,@o,'{}')", ("d", device), ("h", h.Lab.House), ("c", customer), ("r", rack), ("n", item.Name), ("o", item.Order));
            await h.Lab.Execute("INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order) VALUES(@g,@h,@c,@d,'rj45','Main','',0)", ("g", group), ("h", h.Lab.House), ("c", customer), ("d", device));
            await h.Lab.Execute("INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,face,power_role,properties) VALUES(@p,@h,@c,@d,@g,'rj45',1,0,'','free',false,'front','unspecified','{}')", ("p", port), ("h", h.Lab.House), ("c", customer), ("d", device), ("g", group));
        }
        byte[] source = Encoding.UTF8.GetBytes("From Device,From Port#,To Device,To Port#,Cable/Note\r\nA,1,B,1,\"  literal note  \"\r\n");
        var stage = await Ok(h, "POST", "/api/v1/imports/stage", new { contentBase64 = Convert.ToBase64String(source) }, await h.Revision());
        string path = $"/api/v1/customers/{customer:D}"; Guid request = Guid.NewGuid();
        var csv = new { type = "connections.importCsv", payload = new { rackId = rack, stageId = S(stage, "stageId"), originalSha256 = Convert.ToHexStringLower(SHA256.HashData(source)), confirmedReservedPortIds = Array.Empty<Guid>() } };
        var committed = await Ok(h, "POST", path + "/commands", csv, 1, request); Guid operation = Guid.Parse(S(committed, "operationId"));
        string cable = committed["result"]!["createdIds"]![0]!.GetValue<string>();
        var eligibility = await Ok(h, "GET", path + "/compensation/eligibility");
        Assert.True(eligibility["canUndo"]!.GetValue<bool>()); Assert.Equal("connections.createBatch", S(eligibility, "sourceCommand"));
        var undone = await Inverse(h, path, operation, 2, false);
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM inventory_connection WHERE customer_id=@c", ("c", customer)));
        eligibility = await Ok(h, "GET", path + "/compensation/eligibility"); Assert.True(eligibility["canRedo"]!.GetValue<bool>());
        await Inverse(h, path, Guid.Parse(S(undone, "operationId")), 3, true);
        Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM inventory_connection WHERE customer_id=@c AND id=@id AND note=@note", ("c", customer), ("id", Guid.Parse(cable)), ("note", "  literal note  ")));
        Assert.Equal(4, await h.Lab.Count("SELECT revision FROM customer WHERE id=@c", ("c", customer)));
        var replay = await Ok(h, "POST", path + "/commands", csv, 1, request);
        Assert.True(JsonNode.DeepEquals(committed, replay)); Assert.Equal(4, await h.Lab.Count("SELECT revision FROM customer WHERE id=@c", ("c", customer)));
    }
}

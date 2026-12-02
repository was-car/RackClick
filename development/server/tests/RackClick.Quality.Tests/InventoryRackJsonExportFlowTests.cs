using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;
using AccountLab = RackClick.Quality.Tests.MfaAccountManagementTests.Laboratory;

namespace RackClick.Quality.Tests;

// Every feature assertion crosses HTTP. Owner SQL seeds synthetic fixtures,
// injects a failure/lock/revocation, or independently observes durable state.
[Collection("MfaHttp")]
public sealed class InventoryRackJsonExportFlowTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string[] Collections = ["sites", "buildings", "rooms", "racks", "devices", "portGroups", "ports", "connections"];
    private static readonly object Body = new { formatVersion = 1, scope = "rack" };

    [Fact]
    public async Task RackExportsConnectedCrossRackAndRoomObjectsWithStableIdentitiesAndExactMetadata()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var security = Hash(await h.Security());
        var before = await Snapshot(h, f.Customer); var receipt = await Export(h, f, f.Rack);
        var document = Decode(receipt, f, f.Rack);
        Assert.Equal("connectedComponentV1", S(document, "closure"));
        Assert.Equal("RackClickInventoryRack", S(document, "kind"));
        Assert.Equal("rack", S(document, "scope"));
        var expected = new Dictionary<string, HashSet<string>>
        {
            ["sites"] = [f.Site], ["buildings"] = [f.Building], ["rooms"] = [f.Room], ["racks"] = [f.Rack, f.OtherRack],
            ["devices"] = [f.Device, f.OtherDevice, f.RoomDevice], ["portGroups"] = [f.Group, f.OtherGroup, f.RoomGroup],
            ["ports"] = f.Ports.Take(6).ToHashSet(), ["connections"] = f.Connections.ToHashSet()
        };
        foreach (string collection in Collections)
        {
            var actual = document["inventory"]![collection]!.AsArray();
            Assert.Equal(expected[collection].Order(), actual.Select(v => S(v!, "id")).Order());
            var sourceRows = before[collection]!.AsArray().Where(v => expected[collection].Contains(S(v!, "id"))).ToArray();
            Assert.Equal(sourceRows.Length, actual.Count);
            foreach (var row in actual) Assert.True(JsonNode.DeepEquals(sourceRows.Single(v => S(v!, "id") == S(row!, "id")), row));
        }
        var ports = document["inventory"]!["ports"]!.AsArray().Select(p => S(p!, "id")).ToHashSet();
        foreach (var cable in document["inventory"]!["connections"]!.AsArray())
        { Assert.Contains(S(cable!, "fromPortId"), ports); Assert.Contains(S(cable!, "toPortId"), ports); }
        Assert.False(document.ToJsonString().Contains("password_hash", StringComparison.OrdinalIgnoreCase));
        Assert.False(document.ToJsonString().Contains("app_session", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(security, Hash(await h.Security())); Assert.True(JsonNode.DeepEquals(before, await Snapshot(h, f.Customer)));
        Assert.Equal(19, receipt["archive"]!["rowCount"]!.GetValue<int>());
    }

    [Fact]
    public async Task EmptyRackKeepsItsHierarchyWithoutPullingUnconnectedDevices()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h);
        var doc = Decode(await Export(h, f, f.EmptyRack), f, f.EmptyRack);
        Assert.Equal(new[] { f.EmptyRack }, doc["inventory"]!["racks"]!.AsArray().Select(r => S(r!, "id")));
        foreach (string name in new[] { "devices", "portGroups", "ports", "connections" }) Assert.Empty(doc["inventory"]![name]!.AsArray());
        foreach (string name in new[] { "sites", "buildings", "rooms" }) Assert.Single(doc["inventory"]![name]!.AsArray());
    }

    [Fact]
    public async Task ConnectedMountedChildBringsItsOtherwiseDisconnectedParent()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h);
        var shelf = await Command(h, f.Customer, "device.createHardware", new { profileKey = "shelf-2u", profileVersion = "hw-reference-v1", rackId = f.OtherRack, name = "Shelf parent" });
        string parent = S(shelf["result"]!, "resourceId");
        var child = await Command(h, f.Customer, "device.createHardware", new { profileKey = "desktop-firewall-6", profileVersion = "hw-reference-v1", rackId = f.OtherRack, mountParentId = parent, mountSlotKey = "main", name = "Mounted child" });
        string childId = S(child["result"]!, "resourceId");
        var snapshot = await Snapshot(h, f.Customer);
        string target = S(snapshot["ports"]!.AsArray().First(p => S(p!, "deviceId") == childId && S(p!, "type") == "rj45")!, "id");
        await Command(h, f.Customer, "connections.create", new { fromPortId = f.Ports[1], toPortId = target });
        var doc = Decode(await Export(h, f, f.Rack), f, f.Rack);
        var ids = doc["inventory"]!["devices"]!.AsArray().Select(v => S(v!, "id")).ToHashSet();
        Assert.Contains(parent, ids); Assert.Contains(childId, ids);
        var row = doc["inventory"]!["devices"]!.AsArray().Single(v => S(v!, "id") == childId)!;
        Assert.Equal(parent, S(row, "mountParentId")); Assert.Equal("main", S(row, "mountSlotKey"));
    }

    [Fact]
    public async Task RackNativeArchiveStagesAndImportsIntoNewCustomerWithAnExplicitIdentityMap()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h);
        var receipt = await Export(h, f, f.Rack); var bytes = Bytes(receipt);
        var stage = await Stage(h, bytes); Assert.Empty(stage["blockingCodes"]!.AsArray());
        Assert.Equal("RackClickInventoryRack-v1", S(stage, "format"));
        var source = stage["sources"]![0]!; long revision = await h.Revision();
        var mapping = new { customers = new[] { new { key = "new", name = "Copied component" } }, assignments = new[] { new { sourceKey = S(source, "sourceKey"), customerKey = "new" } } };
        using var preview = await h.Send("POST", "/api/v1/imports/" + S(stage, "stageId") + "/preview", new { mapping }, revision);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode); var plan = await h.Json(preview);
        var ids = plan["identityMap"]!.AsArray(); Assert.NotEmpty(ids);
        Assert.All(ids, entry => Assert.NotEqual(S(entry!, "sourceId"), S(entry!, "targetId")));
        using var committed = await h.Send("POST", "/api/v1/imports/" + S(plan, "planId") + "/commit", new { planSha256 = S(plan, "planSha256"), originalSha256 = S(stage, "originalSha256"), confirmation = "IMPORT NEW CUSTOMERS" }, revision);
        Assert.Equal(HttpStatusCode.OK, committed.StatusCode);
        var current = await Snapshot(h, S(plan["customers"]![0]!, "id"));
        Assert.Equal(2, current["racks"]!.AsArray().Count); Assert.Equal(3, current["devices"]!.AsArray().Count); Assert.Equal(2, current["connections"]!.AsArray().Count);
        await Original(h, stage, bytes);
        Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM customer"));
    }

    [Fact]
    public async Task CurrentCustomerRackAndGlobalBackupChangeAfterACommitWhileImportedOriginalDoesNot()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h);
        byte[] source = Encoding.UTF8.GetBytes(" \r\n{\"version\":\"unknown-fixture\",\"literal\":\"original not current\"}\r\n");
        var stage = await Stage(h, source); var first = await Export(h, f, f.Rack);
        var customer = await CustomerExport(h, f.Customer); long revision = await CustomerRevision(h, f.Customer);
        await Command(h, f.Customer, "rack.update", new { id = f.Rack, name = "Changed Ω <img> rack", location = "changed aisle", sizeU = 24 });
        var next = await Export(h, f, f.Rack); Assert.NotEqual(S(first["archive"]!, "sha256"), S(next["archive"]!, "sha256"));
        Assert.Equal(revision + 1, next["revision"]!.GetValue<long>());
        var latestCustomer = await CustomerExport(h, f.Customer);
        Assert.NotEqual(S(customer["archive"]!, "sha256"), S(latestCustomer["archive"]!, "sha256"));
        Assert.Contains("Changed Ω <img> rack", Decode(next, f, f.Rack)["inventory"]!["racks"]!.AsArray().Select(r => S(r!, "name")));
        using var backup = await h.Send("POST", "/backup", new { }, await h.Revision()); Assert.Equal(HttpStatusCode.OK, backup.StatusCode);
        var backupDoc = JsonNode.Parse(Bytes(await h.Json(backup)))!;
        Assert.Equal("Changed Ω <img> rack", S(backupDoc["customers"]![0]!["inventory"]!["racks"]!.AsArray().Single(r => S(r!, "id") == f.Rack)!, "name"));
        await Original(h, stage, source);
    }

    [Fact]
    public async Task HeadersClosedBodyAndStaleRevisionRejectWithoutChangingDurableState()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); string before = await State(h); long revision = await CustomerRevision(h, f.Customer);
        foreach (var request in new (object Body, HttpStatusCode Status)[] {
            (Body: (object)new { }, Status: HttpStatusCode.UnprocessableEntity),
            ((object)new { formatVersion = 1, scope = "customer" }, HttpStatusCode.UnprocessableEntity),
            ((object)new { formatVersion = 2, scope = "rack" }, HttpStatusCode.UnprocessableEntity),
            ((object)new { formatVersion = 1, scope = "rack", includeUsers = true }, HttpStatusCode.UnprocessableEntity) })
        { using var response = await h.Send("POST", Route(f, f.Rack), request.Body, revision); Assert.Equal(request.Status, response.StatusCode); }
        using (var csrf = await h.Send("POST", Route(f, f.Rack), Body, revision, csrf: "wrong")) Assert.Equal(HttpStatusCode.Forbidden, csrf.StatusCode);
        using (var origin = await h.Send("POST", Route(f, f.Rack), Body, revision, origin: "https://foreign.invalid")) Assert.Equal(HttpStatusCode.Forbidden, origin.StatusCode);
        using (var actor = await h.Send("POST", Route(f, f.Rack), Body, revision, actor: Guid.NewGuid())) Assert.Equal(HttpStatusCode.Conflict, actor.StatusCode);
        using (var stale = await h.Send("POST", Route(f, f.Rack), Body, revision + 1)) Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(before, await State(h));
    }

    [Fact]
    public async Task MissingForeignRackAndCustomerNeverGenerateAnArtifact()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); long revision = await CustomerRevision(h, f.Customer); string before = await State(h);
        foreach (string path in new[] { Route(f, Guid.NewGuid().ToString()), "/api/v1/customers/" + Guid.NewGuid() + "/racks/" + f.Rack + "/exports/inventory-json" })
        { using var r = await h.Send("POST", path, Body, revision); Assert.Equal(HttpStatusCode.NotFound, r.StatusCode); }
        Assert.Equal(before, await State(h));
    }

    [Fact]
    public async Task ReplayAndSimultaneousRequestKeepOneHistoricalReceiptAndOneAudit()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); long revision = await CustomerRevision(h, f.Customer); Guid request = Guid.NewGuid();
        var responses = await Task.WhenAll(h.Send("POST", Route(f, f.Rack), Body, revision, request), h.Send("POST", Route(f, f.Rack), Body, revision, request));
        try
        {
            Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
            var first = await h.Json(responses[0]); Assert.True(JsonNode.DeepEquals(first, await h.Json(responses[1])));
            await Command(h, f.Customer, "site.create", new { name = "A later revision" });
            using var replay = await h.Send("POST", Route(f, f.Rack), Body, revision, request); Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.True(JsonNode.DeepEquals(first, await h.Json(replay)));
            using var lookup = await h.Send("GET", Route(f, f.Rack) + "/operations/" + request); Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
            Assert.True(JsonNode.DeepEquals(first, (await h.Json(lookup))["operation"]));
            Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@r", ("r", request)));
            Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@r", ("r", request)));
        }
        finally { foreach (var response in responses) response.Dispose(); }
    }

    [Fact]
    public async Task ReusingRequestForAnotherRackAndGenericRecoveryRoutesCannotExposeRackArtifact()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var receipt = await Export(h, f, f.Rack); Guid key = Guid.Parse(S(receipt, "requestId")); long revision = receipt["revision"]!.GetValue<long>();
        using (var reused = await h.Send("POST", Route(f, f.OtherRack), Body, revision, key)) Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        string state = await State(h);
        foreach (string route in new[] { "/api/v1/customers/" + f.Customer + "/operations/" + key,
            "/api/v1/customers/" + f.Customer + "/exports/inventory-json/operations/" + key,
            "/api/v1/imports/operations/" + key, "/api/v1/admin/inventory-data/operations/" + key })
        { using var r = await h.Send("GET", route); Assert.Equal(HttpStatusCode.NotFound, r.StatusCode); }
        Assert.Equal(state, await State(h));
    }

    [Fact]
    public async Task TamperedPersistedArchiveCannotBeReturnedAsAValidHistoricalReceipt()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var receipt = await Export(h, f, f.Rack);
        Guid key = Guid.Parse(S(receipt, "requestId"));
        await h.Lab.Execute("UPDATE operation SET result_json=jsonb_set(result_json,'{archive,sha256}',CAST(@value AS jsonb)) WHERE request_id=@r",
            ("value", JsonSerializer.Serialize(new string('0', 64))), ("r", key));
        string before = await State(h);
        using var status = await h.Send("GET", Route(f, f.Rack) + "/operations/" + key); Assert.Equal(HttpStatusCode.NotFound, status.StatusCode);
        using var replay = await h.Send("POST", Route(f, f.Rack), Body, receipt["revision"]!.GetValue<long>(), key); Assert.Equal(HttpStatusCode.NotFound, replay.StatusCode);
        Assert.Equal(before, await State(h));
    }

    [Fact]
    public async Task ReportsOnlyReadOnlyOtherActorAndRevocationStayAuthoritativeForReceiptQueries()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var receipt = await Export(h, f, f.Rack); Guid key = Guid.Parse(S(receipt, "requestId"));
        var limited = await User(h, f.Customer, "p03-limited", ["inventory.read"]);
        using (var denied = await SendAs(h, limited, "POST", Route(f, f.Rack), Body, await CustomerRevision(h, f.Customer))) Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        using (var denied = await SendAs(h, limited, "GET", Route(f, f.Rack) + "/operations/" + key)) Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var reportOnly = await User(h, f.Customer, "p03-report-only", ["reports.export"]);
        using (var denied = await SendAs(h, reportOnly, "POST", Route(f, f.Rack), Body, await CustomerRevision(h, f.Customer))) Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
        var other = await User(h, f.Customer, "p03-authorized-other", ["inventory.read", "reports.export"]);
        using (var ownUnknown = await SendAs(h, other, "GET", Route(f, f.Rack) + "/operations/" + key))
        { Assert.Equal(HttpStatusCode.OK, ownUnknown.StatusCode); var v = await h.Json(ownUnknown); Assert.Equal("notRecorded", S(v, "state")); Assert.Null(v["operation"]); }
        var otherReceiptResponse = await SendAs(h, other, "POST", Route(f, f.Rack), Body, await CustomerRevision(h, f.Customer));
        using (otherReceiptResponse)
        {
            Assert.Equal(HttpStatusCode.OK, otherReceiptResponse.StatusCode); string otherKey = S(await h.Json(otherReceiptResponse), "requestId");
            await h.Lab.Execute("DELETE FROM permission_grant WHERE user_group_id=@g AND capability='reports.export'", ("g", other.Group));
            using var revoked = await SendAs(h, other, "GET", Route(f, f.Rack) + "/operations/" + otherKey); Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        }
    }

    [Fact]
    public async Task SessionRevocationRejectsHistoricalExportAndOriginalWithoutNewArtifacts()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var receipt = await Export(h, f, f.Rack);
        var original = await Stage(h, Encoding.UTF8.GetBytes("{\"fixture\":\"kept original\"}"));
        await h.Lab.Execute("DELETE FROM app_session WHERE user_id=@u", ("u", h.Lab.Admin.Id)); string before = await State(h);
        using var denied = await h.Send("GET", Route(f, f.Rack) + "/operations/" + S(receipt, "requestId")); Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var source = await h.Send("GET", "/api/v1/imports/" + S(original, "stageId") + "/original"); Assert.Equal(HttpStatusCode.Unauthorized, source.StatusCode);
        Assert.Equal(before, await State(h));
    }

    [Fact]
    public async Task AuditFailureRollsBackGenerationAndKeepsOriginalAndInventoryExact()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var stage = await Stage(h, Encoding.UTF8.GetBytes("{\"auditFixture\":true}"));
        await h.Lab.Execute("CREATE FUNCTION p03_reject_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action LIKE 'inventory.%export%' THEN RAISE EXCEPTION 'p03 synthetic audit failure'; END IF; RETURN NEW; END $$; CREATE TRIGGER p03_reject_audit BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION p03_reject_audit()");
        string before = await State(h); Guid key = Guid.NewGuid();
        using var failed = await h.Send("POST", Route(f, f.Rack), Body, await CustomerRevision(h, f.Customer), key); Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal(before, await State(h));
        using var status = await h.Send("GET", Route(f, f.Rack) + "/operations/" + key); Assert.Equal(HttpStatusCode.OK, status.StatusCode); Assert.Equal("notRecorded", S(await h.Json(status), "state"));
        await Original(h, stage, Encoding.UTF8.GetBytes("{\"auditFixture\":true}"));
    }

    [Fact]
    public async Task OversizeDoesNotTruncateAndCannotLeaveReceiptOrAudit()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h);
        await h.Lab.Execute("UPDATE inventory_port SET label=repeat('Ω',2200000) WHERE id=@id", ("id", Guid.Parse(f.Ports[0])));
        string before = await State(h); Guid key = Guid.NewGuid();
        using var rejected = await h.Send("POST", Route(f, f.Rack), Body, await CustomerRevision(h, f.Customer), key);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode); Assert.Equal("report_too_large", S(await h.Json(rejected), "error"));
        Assert.Equal(before, await State(h)); Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@id", ("id", key)));
    }

    [Fact]
    public async Task PermissionRevokedWhileCustomerLockIsWaitingIsRecheckedBeforeArtifactCreation()
    {
        await using var h = await Harness.Create(); var f = await Fixture.Create(h); var user = await User(h, f.Customer, "p03-waiter", ["inventory.read", "reports.export"]);
        long revision = await CustomerRevision(h, f.Customer);
        await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct); await using var tx = await db.BeginTransactionAsync(Ct);
        await using (var locked = new NpgsqlCommand("SELECT revision FROM customer WHERE id=@id FOR UPDATE", db, tx)) { locked.Parameters.AddWithValue("id", Guid.Parse(f.Customer)); await locked.ExecuteScalarAsync(Ct); }
        var key = Guid.NewGuid();
        var pending = SendAs(h, user, "POST", Route(f, f.Rack), Body, revision, key);
        if (await Task.WhenAny(pending, Task.Delay(150, Ct)) == pending)
        {
            using var early = await pending;
            Assert.Equal(HttpStatusCode.Forbidden, early.StatusCode);
            Assert.Fail("Synthetic export returned before its customer-lock wait.");
        }
        await WaitForLock(h, db.ProcessID); await h.Lab.Execute("DELETE FROM permission_grant WHERE user_group_id=@g AND capability='reports.export'", ("g", user.Group));
        await tx.CommitAsync(Ct); using var response = await pending; Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@r", ("r", key)));
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@r", ("r", key)));
    }

    private sealed record Fixture(string Customer, string Site, string Building, string Room, string Rack, string OtherRack, string SeparateRack, string EmptyRack,
        string Device, string OtherDevice, string RoomDevice, string SeparateDevice, string Group, string OtherGroup, string RoomGroup, string[] Ports, string[] Connections)
    {
        public static async Task<Fixture> Create(Harness h)
        {
            string Id() => Guid.NewGuid().ToString();
            var f = new Fixture(Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Id(), Enumerable.Range(0, 8).Select(_ => Id()).ToArray(), [Id(), Id()]);
            var racks = new JsonArray(); foreach (var pair in new[] { (f.Rack, "Root rack"), (f.OtherRack, "Connected rack"), (f.SeparateRack, "Separate rack"), (f.EmptyRack, "Empty rack") })
                racks.Add(new JsonObject { ["id"] = pair.Item1, ["roomId"] = f.Room, ["name"] = pair.Item2, ["location"] = "Aisle Ω <&>", ["sizeU"] = 24, ["properties"] = new JsonObject { ["untrusted"] = "literal </script><img src=x>" } });
            var devices = new JsonArray(); var groups = new JsonArray(); var ports = new JsonArray();
            string[] deviceIds = [f.Device, f.OtherDevice, f.RoomDevice, f.SeparateDevice], groupIds = [f.Group, f.OtherGroup, f.RoomGroup, Id()];
            string?[] rackIds = [f.Rack, f.OtherRack, null, f.SeparateRack];
            for (int d = 0; d < 4; d++)
            {
                devices.Add(new JsonObject { ["id"] = deviceIds[d], ["kind"] = d == 2 ? "dose" : "rackEquipment", ["rackId"] = rackIds[d], ["roomId"] = d == 2 ? f.Room : null,
                    ["name"] = "Device " + d, ["sizeU"] = d == 2 ? null : 1, ["sortOrder"] = 0, ["poeBudget"] = null,
                    ["hardwareProfileKey"] = null, ["mountParentId"] = null, ["mountSlotKey"] = null,
                    ["properties"] = new JsonObject { ["unknown"] = new JsonObject { ["literalId"] = f.Ports[0], ["value"] = "Ω <&>" } } });
                groups.Add(new JsonObject { ["id"] = groupIds[d], ["deviceId"] = deviceIds[d], ["type"] = "rj45", ["name"] = "Copper", ["prefix"] = "P", ["sortOrder"] = 0 });
                for (int p = 0; p < 2; p++) ports.Add(new JsonObject { ["id"] = f.Ports[d * 2 + p], ["deviceId"] = deviceIds[d], ["groupId"] = groupIds[d], ["type"] = "rj45", ["gn"] = p + 1,
                    ["sortOrder"] = p, ["label"] = "Port Ω " + p, ["status"] = "free", ["poe"] = false, ["watts"] = null, ["color"] = null, ["face"] = p == 0 ? "front" : "rear", ["powerRole"] = "unspecified", ["properties"] = new JsonObject() });
            }
            JsonObject Cable(string id, string a, string b) => new() { ["id"] = id, ["fromPortId"] = a, ["toPortId"] = b, ["note"] = "Literal cable Ω <&>", ["color"] = "#123456", ["patch"] = "tested", ["createdAt"] = "2026-12-01T10:00:00Z", ["properties"] = new JsonObject { ["unknownCable"] = true } };
            var inventory = new JsonObject {
                ["sites"] = new JsonArray(new JsonObject { ["id"] = f.Site, ["name"] = "Site Ω", ["properties"] = new JsonObject() }),
                ["buildings"] = new JsonArray(new JsonObject { ["id"] = f.Building, ["siteId"] = f.Site, ["name"] = "Building", ["properties"] = new JsonObject() }),
                ["rooms"] = new JsonArray(new JsonObject { ["id"] = f.Room, ["buildingId"] = f.Building, ["name"] = "Room", ["properties"] = new JsonObject() }),
                ["racks"] = racks, ["devices"] = devices, ["portGroups"] = groups, ["ports"] = ports,
                ["connections"] = new JsonArray(Cable(f.Connections[0], f.Ports[0], f.Ports[2]), Cable(f.Connections[1], f.Ports[3], f.Ports[4])) };
            var archive = new JsonObject { ["formatVersion"] = 1, ["kind"] = "RackClickInventoryBackup", ["schemaVersion"] = 48, ["createdAt"] = "2026-12-01T10:00:00Z",
                ["customers"] = new JsonArray(new JsonObject { ["id"] = f.Customer, ["name"] = "P03 synthetic company", ["revision"] = 1, ["inventory"] = inventory }) };
            byte[] bytes = Encoding.UTF8.GetBytes(archive.ToJsonString());
            using var restored = await h.Send("POST", "/restore", new { contentBase64 = Convert.ToBase64String(bytes), archiveSha256 = Hash(bytes), confirmation = "RESTORE INVENTORY" }, await h.Revision());
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode); return f;
        }
    }

    private static string Route(Fixture f, string rack) => "/api/v1/customers/" + f.Customer + "/racks/" + rack + "/exports/inventory-json";
    private static string S(JsonNode node, string key) => node[key]!.GetValue<string>();
    private static string Hash(string value) => Hash(Encoding.UTF8.GetBytes(value));
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
    private static byte[] Bytes(JsonObject receipt) => Convert.FromBase64String(S(receipt["archive"]!, "contentBase64"));
    private static async Task<JsonObject> Export(Harness h, Fixture f, string rack)
    {
        using var response = await h.Send("POST", Route(f, rack), Body, await CustomerRevision(h, f.Customer));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); return await h.Json(response);
    }
    private static JsonObject Decode(JsonObject receipt, Fixture f, string rack)
    {
        Assert.Equal("inventoryRackExport", S(receipt, "kind")); Assert.Equal(f.Customer, S(receipt, "customerId")); Assert.Equal(rack, S(receipt, "rackId"));
        var archive = receipt["archive"]!; byte[] bytes = Bytes(receipt);
        Assert.Equal(Hash(bytes), S(archive, "sha256")); Assert.Equal(bytes.Length, archive["byteLength"]!.GetValue<int>()); Assert.InRange(bytes.Length, 1, 4194304);
        Assert.False(bytes.AsSpan().StartsWith(new byte[] { 0xef, 0xbb, 0xbf })); Assert.Equal("rack", S(archive, "scope"));
        Assert.Equal("rackclick-rack-" + rack + "-r" + receipt["revision"]!.GetValue<long>() + ".json", S(archive, "filename"));
        var document = JsonNode.Parse(bytes)!.AsObject(); Assert.Equal(rack, S(document, "rackId")); Assert.Equal(f.Customer, S(document, "customerId"));
        Assert.Equal(receipt["revision"]!.GetValue<long>(), document["revision"]!.GetValue<long>());
        Assert.Equal(archive["rowCount"]!.GetValue<int>(), Collections.Sum(k => document["inventory"]![k]!.AsArray().Count)); return document;
    }
    private static async Task<JsonObject> Snapshot(Harness h, string customer)
    { using var response = await h.Send("GET", "/api/v1/customers/" + customer + "/project"); Assert.Equal(HttpStatusCode.OK, response.StatusCode); return await h.Json(response); }
    private static async Task<long> CustomerRevision(Harness h, string customer) => (await Snapshot(h, customer))["revision"]!.GetValue<long>();
    private static async Task<JsonObject> Command(Harness h, string customer, string type, object payload)
    { using var response = await h.Send("POST", "/api/v1/customers/" + customer + "/commands", new { type, payload }, await CustomerRevision(h, customer)); Assert.Equal(HttpStatusCode.OK, response.StatusCode); return await h.Json(response); }
    private static async Task<JsonObject> CustomerExport(Harness h, string customer)
    { using var response = await h.Send("POST", "/api/v1/customers/" + customer + "/exports/inventory-json", new { formatVersion = 1, scope = "customer" }, await CustomerRevision(h, customer)); Assert.Equal(HttpStatusCode.OK, response.StatusCode); return await h.Json(response); }
    private static async Task<JsonObject> Stage(Harness h, byte[] bytes)
    { using var response = await h.Send("POST", "/api/v1/imports/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, await h.Revision()); Assert.Equal(HttpStatusCode.OK, response.StatusCode); return await h.Json(response); }
    private static async Task Original(Harness h, JsonObject stage, byte[] bytes)
    { using var response = await h.Send("GET", "/api/v1/imports/" + S(stage, "stageId") + "/original"); Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal(bytes, await response.Content.ReadAsByteArrayAsync(Ct)); Assert.Equal(Hash(bytes), S(stage, "originalSha256")); }
    private static async Task<string> State(Harness h)
    {
        var rows = new List<string>(); await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach (string table in new[] { "systemhaus", "customer", "inventory_site", "inventory_building", "inventory_room", "inventory_rack", "inventory_device", "inventory_port_group", "inventory_port", "inventory_connection", "inventory_connection_endpoint", "operation", "audit_event" })
        { await using var q = new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM " + table + " t", db); rows.Add(table + ":" + await q.ExecuteScalarAsync(Ct)); }
        return Hash(string.Join("\n", rows));
    }
    private sealed record UserSession(Guid Id, Guid Group, string Cookie, string Csrf);
    private static async Task<UserSession> User(Harness h, string customer, string name, string[] capabilities)
    {
        var user = await h.Lab.AddUser(name); Guid group = Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO user_group(id,systemhaus_id,name) VALUES(@g,@h,@name); INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@h,@u,@g)", ("g", group), ("h", h.Lab.House), ("name", name), ("u", user.Id));
        foreach (string capability in capabilities) await h.Lab.Execute("INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) VALUES(@id,@h,@g,@cap,@customer)", ("id", Guid.NewGuid()), ("h", h.Lab.House), ("g", group), ("cap", capability), ("customer", Guid.Parse(customer)));
        using var login = await h.Send("POST", "/api/v1/auth/login", new { username = name, password = AccountLab.Password }); Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        string cookie = login.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("RackClick.Session=", StringComparison.Ordinal)).Split(';')[0];
        return new(user.Id, group, cookie, S(await h.Json(login), "csrf"));
    }
    private static Task<HttpResponseMessage> SendAs(Harness h, UserSession user, string method, string route, object? body = null, long? revision = null, Guid? requestId = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), route); request.Headers.Add("Cookie", user.Cookie); request.Headers.Add("Origin", Harness.Origin);
        request.Headers.Add("X-RackClick-CSRF", user.Csrf); request.Headers.Add("X-RackClick-Actor", user.Id.ToString()); request.Headers.Add("Idempotency-Key", (requestId ?? Guid.NewGuid()).ToString());
        if (revision.HasValue) request.Headers.TryAddWithoutValidation("If-Match", "\"" + revision.Value + "\"");
        if (body is not null) request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"); return h.Client.SendAsync(request, Ct);
    }
    private static async Task WaitForLock(Harness h, int ownBlockerPid)
    {
        for (int i = 0; i < 100; i++)
        { if (await h.Lab.Count("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND @blocker=ANY(pg_blocking_pids(pid))", ("blocker", ownBlockerPid)) > 0) return; await Task.Delay(50, Ct); }
        Assert.Fail("Synthetic export did not reach the customer-lock wait.");
    }
}

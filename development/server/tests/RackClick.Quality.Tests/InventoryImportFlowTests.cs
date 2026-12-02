using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

// Every request crosses the HTTP boundary; SQL below only seeds isolated fixtures,
// injects failures/locks, or independently observes committed PostgreSQL state.
[Collection("MfaHttp")]
public sealed class InventoryImportFlowTests
{
    private const string Root = "/api/v1/imports";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StagePersistsExactBomAndWhitespaceOriginalBeforeAnyInventoryCommit()
    {
        await using var h = await Harness.Create();
        Assert.Equal(17, await h.Lab.Count("SELECT current_setting('server_version_num')::int/10000"));
        var revision = await h.Revision();
        var source = Project(10);
        byte[] bytes = [0xef, 0xbb, 0xbf, .. Encoding.UTF8.GetBytes(" \r\n" + source.ToJsonString() + "\r\n  ")];
        var request = Guid.NewGuid();
        using var response = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, revision, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stage = await h.Json(response);
        Assert.Equal(request.ToString(), stage["requestId"]!.GetValue<string>());
        Assert.Equal(Hash(bytes), stage["originalSha256"]!.GetValue<string>());
        Assert.Equal(bytes.Length, stage["byteLength"]!.GetValue<int>());
        Assert.Equal("rc9-project-0.8", stage["format"]!.GetValue<string>());
        Assert.Empty(stage["blockingCodes"]!.AsArray());
        Assert.Equal(10, stage["sources"]!.AsArray().Count);
        using (var replay = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.True(JsonNode.DeepEquals(stage, await h.Json(replay)));
        }
        using (var reused = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(Bytes(Project(1))) }, revision, request)) Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        await AssertOriginal(h, stage, bytes);
        Assert.Equal(revision, await h.Revision());
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM customer"));
        using var query = await h.Send("GET", Root + "/operations/" + request);
        Assert.Equal(HttpStatusCode.OK, query.StatusCode);
        Assert.DoesNotContain("contentBase64", await query.Content.ReadAsStringAsync(Ct), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StagePreservesOriginalWhenUnsupportedMetadataContainsNul()
    {
        await using var h = await Harness.Create(); var source = Project(1);
        source["racks"]![0]!["name"] = "Unsupported\0rack metadata";
        var bytes = Bytes(source); long revision = await h.Revision();
        var stage = await Stage(h, bytes, revision);
        Assert.NotEmpty(stage["blockingCodes"]!.AsArray());
        Assert.Equal(Hash(bytes), stage["originalSha256"]!.GetValue<string>());
        Assert.Equal(bytes.Length, stage["byteLength"]!.GetValue<int>());
        await AssertOriginal(h, stage, bytes);
        await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Assert.Equal(revision, await h.Revision());
    }

    [Fact]
    public async Task TenCustomerRc9PlanCommitsEveryHierarchyIdentityPortAndCableWithoutChangingSecurity()
    {
        await using var h = await Harness.Create();
        var source = Project(10);
        var security = Hash(await h.Security());
        var house = await HouseName(h);
        var draft = await Prepare(h, source);
        using (var previewReplay = await h.Send("POST", Root + "/" + StageId(draft.Stage) + "/preview", new { mapping = Mapping(draft.Stage) }, draft.Revision, Guid.Parse(PlanId(draft.Plan))))
        {
            Assert.Equal(HttpStatusCode.OK, previewReplay.StatusCode);
            Assert.True(JsonNode.DeepEquals(draft.Plan, await h.Json(previewReplay)));
        }
        Counts(draft.Plan["counts"]!, 10, 10, 10, 10, 10, 20, 20, 40, 10);
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM customer"));
        var key = Guid.NewGuid();
        using var response = await Commit(h, draft, key);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var receipt = await h.Json(response);
        Counts(receipt["counts"]!, 10, 10, 10, 10, 10, 20, 20, 40, 10);
        Assert.True(JsonNode.DeepEquals(draft.Plan["customers"], receipt["customers"]));
        Assert.Equal(draft.Revision + 1, receipt["systemhausRevision"]!.GetValue<long>());
        Assert.Equal(security, Hash(await h.Security()));
        Assert.Equal(house, await HouseName(h));
        var customers = await Customers(h);
        Assert.Equal(10, customers.Count);
        var allIds = new HashSet<Guid>();
        foreach (var item in customers)
        {
            var customer = item!;
            var i = int.Parse(customer["name"]!.GetValue<string>().Split(' ').Last(), System.Globalization.CultureInfo.InvariantCulture);
            Guid id = Guid.Parse(customer["id"]!.GetValue<string>());
            Assert.True(allIds.Add(id));
            var inventory = await Inventory(h, id);
            CountsForInventory(inventory, 1, 1, 1, 1, 2, 2, 4, 1);
            foreach (var name in Collections)
            foreach (var row in inventory[name]!.AsArray()) Assert.True(allIds.Add(Guid.Parse(row!["id"]!.GetValue<string>())));
            var site = inventory["sites"]![0]!; var building = inventory["buildings"]![0]!; var room = inventory["rooms"]![0]!; var rack = inventory["racks"]![0]!;
            Assert.Equal($"Site {i}", site["name"]!.GetValue<string>());
            Assert.Equal($"Building {i}", building["name"]!.GetValue<string>());
            Assert.Equal(site["id"]!.GetValue<string>(), building["siteId"]!.GetValue<string>());
            Assert.Equal($"Room {i}", room["name"]!.GetValue<string>());
            Assert.Equal(building["id"]!.GetValue<string>(), room["buildingId"]!.GetValue<string>());
            Assert.Equal($"Destination rack {i}", rack["name"]!.GetValue<string>());
            Assert.Equal(room["id"]!.GetValue<string>(), rack["roomId"]!.GetValue<string>());
            Assert.Equal(24, rack["sizeU"]!.GetValue<int>());
            var devices = inventory["devices"]!.AsArray(); var ports = inventory["ports"]!.AsArray();
            foreach (var row in devices)
            {
                Assert.Equal(rack["id"]!.GetValue<string>(), row!["rackId"]!.GetValue<string>());
                Assert.Equal("port-0-0-0", row["properties"]!["custom"]!["literalId"]!.GetValue<string>());
            }
            foreach (var node in ports)
            {
                var port = node!;
                string original = port["properties"]!["rc9OriginalId"]!.GetValue<string>();
                var parts = original.Split('-'); int d = int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture); int p = int.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture);
                Assert.Equal($"Port {i}/{d}/{p} <&>", port["label"]!.GetValue<string>());
                Assert.Equal(p == 0 ? "free" : "reserved", port["status"]!.GetValue<string>());
                Assert.Equal(p == 0 ? "rj45_poe" : "rj45", port["type"]!.GetValue<string>());
                Assert.Equal(p == 0, port["poe"]!.GetValue<bool>());
                Assert.Equal(p == 0 ? "front" : "rear", port["face"]!.GetValue<string>());
                Assert.Equal("unspecified", port["powerRole"]!.GetValue<string>());
                Assert.Equal("#A1B2C3", port["color"]!.GetValue<string>());
                Assert.Equal("Keep literal port-0-0-0", port["properties"]!["userNote"]!.GetValue<string>());
                var owner = devices.Single(n => n!["properties"]!["rc9OriginalId"]!.GetValue<string>() == $"device-{i}-{d}")!;
                Assert.Equal(owner["id"]!.GetValue<string>(), port["deviceId"]!.GetValue<string>());
                var group = inventory["portGroups"]!.AsArray().Single(n => n!["id"]!.GetValue<string>() == port["groupId"]!.GetValue<string>())!;
                Assert.Equal(owner["id"]!.GetValue<string>(), group["deviceId"]!.GetValue<string>());
                Assert.Equal("Copper <literal>", group["name"]!.GetValue<string>());
                Assert.Equal("P-", group["prefix"]!.GetValue<string>());
                if (p == 0) Assert.Equal(6.5, port["watts"]!.GetValue<double>()); else Assert.Null(port["watts"]);
            }
            var cable = inventory["connections"]![0]!;
            Assert.Equal($"Cable {i} <&>", cable["note"]!.GetValue<string>());
            Assert.Equal("#123456", cable["color"]!.GetValue<string>());
            Assert.Equal("tested", cable["patch"]!.GetValue<string>());
            Assert.Equal(2.5, cable["properties"]!["lengthMetres"]!.GetValue<double>());
            var first = ports.Single(p => p!["properties"]!["rc9OriginalId"]!.GetValue<string>() == $"port-{i}-0-0")!;
            var second = ports.Single(p => p!["properties"]!["rc9OriginalId"]!.GetValue<string>() == $"port-{i}-1-0")!;
            Assert.Equal(first["id"]!.GetValue<string>(), cable["fromPortId"]!.GetValue<string>());
            Assert.Equal(second["id"]!.GetValue<string>(), cable["toPortId"]!.GetValue<string>());
        }
        Assert.True(allIds.SetEquals(draft.Plan["identityMap"]!.AsArray().Select(row => Guid.Parse(row!["targetId"]!.GetValue<string>()))));
        await AssertDatabaseCounts(h, 10, 10, 10, 10, 10, 20, 20, 40, 10);
        Assert.Equal(20, await h.Lab.Count("SELECT count(*) FROM inventory_connection_endpoint"));
        using var status = await h.Send("GET", Root + "/operations/" + key);
        Assert.Equal("committed", (await h.Json(status))["state"]!.GetValue<string>());
        Assert.Equal(draft.Revision + 1, await h.Revision());
        await AssertOriginal(h, draft.Stage, draft.Bytes);
    }

    [Fact]
    public async Task HomonymousCustomerKeysCreateSeparateCustomersAndLeaveExistingInventoryUnchanged()
    {
        await using var h = await Harness.Create();
        var existingId = Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@id,@house,@name,7)",
            ("id", existingId), ("house", h.Lab.House), ("name", "Homonym"));
        var existing = Hash((await Inventory(h, existingId)).ToJsonString());
        var draft = await Prepare(h, Project(2), (map, _) =>
        {
            foreach (var customer in map["customers"]!.AsArray()) customer!["name"] = "Homonym";
        });
        using var response = await Commit(h, draft, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var customers = await Customers(h);
        Assert.Equal(3, customers.Count);
        Assert.All(customers, c => Assert.Equal("Homonym", c!["name"]!.GetValue<string>()));
        Assert.Equal(3, customers.Select(c => c!["id"]!.GetValue<string>()).Distinct().Count());
        Assert.Equal(existing, Hash((await Inventory(h, existingId)).ToJsonString()));
        Assert.Equal(7, await h.Lab.Count("SELECT revision FROM customer WHERE id=@id", ("id", existingId)));
        foreach (var customer in customers.Where(c => c!["id"]!.GetValue<string>() != existingId.ToString()))
            CountsForInventory(await Inventory(h, Guid.Parse(customer!["id"]!.GetValue<string>())), 1, 1, 1, 1, 2, 2, 4, 1);
    }

    [Fact]
    public async Task BlockedVersionsMalformedGroupsCollisionsAndSqlRetainOriginalWithoutInventoryWrites()
    {
        await using var h = await Harness.Create();
        var future = Project(1); future["version"] = "99.0";
        var group = Project(1); group["racks"]![0]!["devs"]![0]!["ports"]![1]!["gn"] = 1;
        var unsupportedGroup = Project(1); unsupportedGroup["racks"]![0]!["devs"]![0]!["groups"] = new JsonArray();
        var collision = Project(1); var duplicate = collision["racks"]![0]!["conns"]![0]!.DeepClone(); duplicate["id"] = "second-cable"; collision["racks"]![0]!["conns"]!.AsArray().Add(duplicate);
        var unknown = NativeBackup(1); unknown["users"] = new JsonArray();
        byte[][] sources = [Bytes(future), Bytes(group), Bytes(unsupportedGroup), Bytes(collision), Bytes(unknown), Encoding.UTF8.GetBytes("SELECT pg_sleep(60); DROP TABLE customer;"), Encoding.UTF8.GetBytes("{bad json")];
        var revision = await h.Revision(); var security = Hash(await h.Security());
        foreach (var bytes in sources)
        {
            var stage = await Stage(h, bytes, revision);
            Assert.NotEmpty(stage["blockingCodes"]!.AsArray());
            await AssertOriginal(h, stage, bytes);
            using var preview = await h.Send("POST", Root + "/" + stage["stageId"]!.GetValue<string>() + "/preview", new { mapping = Mapping(stage) }, revision);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, preview.StatusCode);
        }
        await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Assert.Equal(revision, await h.Revision()); Assert.Equal(security, Hash(await h.Security()));
    }

    [Fact]
    public async Task MappingMustCoverEachStagedSourceOnceAndSqlNamesRemainLiteral()
    {
        await using var h = await Harness.Create(); var revision = await h.Revision();
        var bytes = Bytes(Project(2)); var stage = await Stage(h, bytes, revision); var mapping = Mapping(stage);
        var missing = (JsonObject)mapping.DeepClone(); missing["assignments"]!.AsArray().RemoveAt(1);
        var duplicate = (JsonObject)mapping.DeepClone(); duplicate["assignments"]!.AsArray().Add(duplicate["assignments"]![0]!.DeepClone());
        var unknownSource = (JsonObject)mapping.DeepClone(); unknownSource["assignments"]![0]!["sourceKey"] = "unknown-source";
        var unknownCustomer = (JsonObject)mapping.DeepClone(); unknownCustomer["assignments"]![0]!["customerKey"] = "unknown-customer";
        foreach (var invalid in new[] { missing, duplicate, unknownSource, unknownCustomer })
        {
            using var preview = await h.Send("POST", Root + "/" + stage["stageId"]!.GetValue<string>() + "/preview", new { mapping = invalid }, revision);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, preview.StatusCode);
        }
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM customer")); await AssertOriginal(h, stage, bytes);
        const string literal = "O'Brien; DROP TABLE customer; -- <&>";
        mapping["customers"]![0]!["name"] = literal; mapping["assignments"]![0]!["site"] = literal;
        var draft = await Preview(h, stage, mapping, revision, bytes);
        using var commit = await Commit(h, draft, Guid.NewGuid()); Assert.Equal(HttpStatusCode.OK, commit.StatusCode);
        var customers = await Customers(h); var customer = customers.Single(c => c!["name"]!.GetValue<string>() == literal)!;
        var inventory = await Inventory(h, Guid.Parse(customer["id"]!.GetValue<string>()));
        Assert.Equal(literal, inventory["sites"]![0]!["name"]!.GetValue<string>());
        Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM customer"));
    }

    [Fact]
    public async Task NativeBackupCustomerAndStandaloneRackShapesKeepStructureAndRemapOnlyIdentityReferences()
    {
        foreach (var shape in new[] { "native-backup", "native-customer", "rc9-rack" })
        {
            await using var h = await Harness.Create();
            var backup = NativeBackup(shape == "native-backup" ? 2 : 1);
            var originalCustomer = backup["customers"]![0]!;
            var originalInventory = originalCustomer["inventory"]!;
            var sourcePort = originalInventory["ports"]![0]!["id"]!.GetValue<string>();
            var sourceNode = originalInventory["devices"]![0]!["properties"]!["rackclickInternalTopologyV1"]!["nodes"]![0]!["id"]!.GetValue<string>();
            JsonObject source = shape switch
            {
                "native-customer" => new JsonObject { ["formatVersion"] = 2, ["kind"] = "RackClickInventory", ["scope"] = "customer",
                    ["customerId"] = originalCustomer["id"]!.DeepClone(), ["revision"] = 4, ["features"] = new JsonArray("internalTopologyV1"), ["inventory"] = originalInventory.DeepClone() },
                "rc9-rack" => new JsonObject { ["version"] = "0.8-rack", ["note"] = "Standalone rack <&>", ["rackSize"] = 24,
                    ["devs"] = Project(1)["racks"]![0]!["devs"]!.DeepClone(), ["conns"] = Project(1)["racks"]![0]!["conns"]!.DeepClone() },
                _ => backup
            };
            var bytes = Bytes(source); var originalIds = IdentityValues(source).ToHashSet(StringComparer.Ordinal);
            var draft = await Prepare(h, source);
            await AssertOriginal(h, draft.Stage, bytes);
            using var response = await Commit(h, draft, Guid.NewGuid()); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var customers = await Customers(h); Assert.Equal(shape == "native-backup" ? 2 : 1, customers.Count);
            foreach (var customer in customers)
            {
                Assert.DoesNotContain(customer!["id"]!.GetValue<string>(), originalIds);
                Assert.StartsWith("Destination client ", customer["name"]!.GetValue<string>(), StringComparison.Ordinal);
                var inventory = await Inventory(h, Guid.Parse(customer["id"]!.GetValue<string>()));
                foreach (var name in Collections)
                foreach (var row in inventory[name]!.AsArray()) Assert.DoesNotContain(row!["id"]!.GetValue<string>(), originalIds);
                if (shape == "rc9-rack")
                {
                    CountsForInventory(inventory, 1, 1, 1, 1, 2, 2, 4, 1);
                    Assert.Equal("Destination rack 0", inventory["racks"]![0]!["name"]!.GetValue<string>());
                    Assert.Equal("Site 0", inventory["sites"]![0]!["name"]!.GetValue<string>());
                }
                else
                {
                    CountsForInventory(inventory, 1, 1, 1, 1, 1, 1, 2, 1);
                    var device = inventory["devices"]![0]!;
                    var topology = device["properties"]!["rackclickInternalTopologyV1"]!["nodes"]![0]!;
                    Assert.NotEqual(sourceNode, topology["id"]!.GetValue<string>());
                    Assert.DoesNotContain(topology["id"]!.GetValue<string>(), originalIds);
                    var targetPorts = inventory["ports"]!.AsArray().Select(p => p!["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
                    Assert.True(targetPorts.SetEquals(topology["ports"]!.AsArray().Select(p => p!.GetValue<string>())));
                    var sourceCustomer = backup["customers"]!.AsArray().Single(c => c!["inventory"]!["devices"]![0]!["name"]!.GetValue<string>() == device["name"]!.GetValue<string>())!;
                    var literal = sourceCustomer["inventory"]!["ports"]![0]!["id"]!.GetValue<string>();
                    Assert.Equal(literal, device["properties"]!["literalUuid"]!.GetValue<string>());
                    Assert.Equal("Native site", inventory["sites"]![0]!["name"]!.GetValue<string>());
                    Assert.Equal("Native rack", inventory["racks"]![0]!["name"]!.GetValue<string>());
                    Assert.Equal("Native cable <&>", inventory["connections"]![0]!["note"]!.GetValue<string>());
                    Assert.Equal("rear", inventory["ports"]![0]!["face"]!.GetValue<string>());
                    Assert.NotEqual(sourcePort, inventory["ports"]![0]!["id"]!.GetValue<string>());
                }
            }
        }
    }

    [Fact]
    public async Task StagePreviewCommitEnforceHeadersAndAllFiveCapabilitiesMustBeGlobal()
    {
        await using var h = await Harness.Create(); var source = Project(1); var revision = await h.Revision();
        var stageBody = new { contentBase64 = Convert.ToBase64String(Bytes(source)) };
        using (var anonymousRequest = new HttpRequestMessage(HttpMethod.Post, Root + "/stage") { Content = new StringContent("{}", Encoding.UTF8, "application/json") })
        {
            anonymousRequest.Headers.Add("Origin", Harness.Origin);
            using var anonymous = await h.Client.SendAsync(anonymousRequest, Ct); Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }
        using (var missingRevision = await h.Send("POST", Root + "/stage", stageBody)) Assert.Equal((HttpStatusCode)428, missingRevision.StatusCode);
        using (var stale = await h.Send("POST", Root + "/stage", stageBody, revision + 1)) Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        var draft = await Prepare(h, source); var previewBody = new { mapping = Mapping(draft.Stage) };
        var commitBody = CommitBody(draft);
        foreach (var (path, body) in new (string, object)[] { (Root + "/stage", stageBody), (Root + "/" + StageId(draft.Stage) + "/preview", previewBody), (Root + "/" + PlanId(draft.Plan) + "/commit", commitBody) })
        {
            using (var foreign = await h.Send("POST", path, body, revision, origin: "https://foreign.invalid")) Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
            using (var csrf = await h.Send("POST", path, body, revision, csrf: "wrong")) Assert.Equal(HttpStatusCode.Forbidden, csrf.StatusCode);
            using (var actor = await h.Send("POST", path, body, revision, actor: Guid.NewGuid())) Assert.Equal(HttpStatusCode.Conflict, actor.StatusCode);
        }
        var scope = Guid.NewGuid(); await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name) VALUES(@id,@house,'Scope fixture')", ("id", scope), ("house", h.Lab.House));
        var state = await DataState(h);
        foreach (var capability in new[] { "systemhaus.manage", "security.manage", "customer.create", "inventory.edit", "reports.export" })
        {
            Assert.True(await h.Lab.Execute("UPDATE permission_grant SET customer_id=@customer WHERE capability=@cap AND customer_group_id IS NULL", ("customer", scope), ("cap", capability)) > 0);
            using (var deniedStage = await h.Send("POST", Root + "/stage", stageBody, revision)) Assert.Equal(HttpStatusCode.Forbidden, deniedStage.StatusCode);
            using (var deniedPreview = await h.Send("POST", Root + "/" + StageId(draft.Stage) + "/preview", previewBody, revision)) Assert.Equal(HttpStatusCode.Forbidden, deniedPreview.StatusCode);
            using (var deniedCommit = await Commit(h, draft, Guid.NewGuid())) Assert.Equal(HttpStatusCode.Forbidden, deniedCommit.StatusCode);
            using (var deniedOriginal = await h.Send("GET", Root + "/" + StageId(draft.Stage) + "/original")) Assert.Equal(HttpStatusCode.Forbidden, deniedOriginal.StatusCode);
            using (var deniedStatus = await h.Send("GET", Root + "/operations/" + draft.Stage["requestId"]!.GetValue<string>())) Assert.Equal(HttpStatusCode.Forbidden, deniedStatus.StatusCode);
            await h.Lab.Execute("UPDATE permission_grant SET customer_id=NULL WHERE capability=@cap", ("cap", capability));
            Assert.Equal(state, await DataState(h));
        }
        var other = await h.Lab.AddUser("another.import.administrator");
        await h.Lab.Execute("INSERT INTO user_group_member(systemhaus_id,user_id,group_id) SELECT systemhaus_id,@other,group_id FROM user_group_member WHERE user_id=@admin", ("other", other.Id), ("admin", h.Lab.Admin.Id));
        using var login = await h.Send("POST", "/api/v1/auth/login", new { username = other.UserName, password = MfaAccountManagementTests.Laboratory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        string cookie = login.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("RackClick.Session=", StringComparison.Ordinal)).Split(';')[0];
        using var foreignOriginalRequest = new HttpRequestMessage(HttpMethod.Get, Root + "/" + StageId(draft.Stage) + "/original"); foreignOriginalRequest.Headers.Add("Cookie", cookie);
        using var foreignOriginal = await h.Client.SendAsync(foreignOriginalRequest, Ct); Assert.Equal(HttpStatusCode.NotFound, foreignOriginal.StatusCode);
        using var foreignStatusRequest = new HttpRequestMessage(HttpMethod.Get, Root + "/operations/" + draft.Stage["requestId"]!.GetValue<string>()); foreignStatusRequest.Headers.Add("Cookie", cookie);
        using var foreignStatus = await h.Client.SendAsync(foreignStatusRequest, Ct); Assert.Equal(HttpStatusCode.OK, foreignStatus.StatusCode);
        var foreignResult = await h.Json(foreignStatus); Assert.Equal("notRecorded", foreignResult["state"]!.GetValue<string>()); Assert.Null(foreignResult["operation"]);
    }

    [Fact]
    public async Task ReplayUsesSameUuidLostResponseCanBeQueriedAndCancellationFencesUnrecordedCommit()
    {
        await using var h = await Harness.Create(); var draft = await Prepare(h, Project(1)); var request = Guid.NewGuid();
        using (var notRecorded = await h.Send("GET", Root + "/operations/" + request)) Assert.Equal("notRecorded", (await h.Json(notRecorded))["state"]!.GetValue<string>());
        var intent = CancelBody(draft);
        using (var cancel = await h.Send("POST", Root + "/operations/" + request + "/cancel", intent, draft.Revision, request)) Assert.Equal("cancelled", (await h.Json(cancel))["state"]!.GetValue<string>());
        using (var replayCancel = await h.Send("POST", Root + "/operations/" + request + "/cancel", intent, draft.Revision, request)) Assert.Equal("cancelled", (await h.Json(replayCancel))["state"]!.GetValue<string>());
        using (var fenced = await Commit(h, draft, request)) Assert.Equal(HttpStatusCode.Conflict, fenced.StatusCode);
        using (var reusedCancel = await h.Send("POST", Root + "/operations/" + request + "/cancel", new { planId = PlanId(draft.Plan), planSha256 = new string('0', 64), originalSha256 = draft.Stage["originalSha256"]!.GetValue<string>() }, draft.Revision, request)) Assert.Equal(HttpStatusCode.Conflict, reusedCancel.StatusCode);
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM customer"));
        var committedRequest = Guid.NewGuid();
        // Dispose the first response without consuming it, then recover the same durable intent.
        using (var lost = await Commit(h, draft, committedRequest)) Assert.Equal(HttpStatusCode.OK, lost.StatusCode);
        using var status = await h.Send("GET", Root + "/operations/" + committedRequest);
        Assert.Equal(HttpStatusCode.OK, status.StatusCode); var recovered = await h.Json(status); Assert.Equal("committed", recovered["state"]!.GetValue<string>());
        using var replay = await Commit(h, draft, committedRequest); Assert.Equal(HttpStatusCode.OK, replay.StatusCode); var receipt = await h.Json(replay);
        using var replayAgain = await Commit(h, draft, committedRequest); Assert.Equal(receipt.ToJsonString(), (await h.Json(replayAgain)).ToJsonString());
        using (var lateCancel = await h.Send("POST", Root + "/operations/" + committedRequest + "/cancel", intent, draft.Revision, committedRequest)) Assert.Equal("committed", (await h.Json(lateCancel))["state"]!.GetValue<string>());
        var altered = CommitBody(draft); altered["planSha256"] = new string('0', 64);
        using (var reused = await h.Send("POST", Root + "/" + PlanId(draft.Plan) + "/commit", altered, draft.Revision, committedRequest)) Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        using (var stale = await Commit(h, draft, Guid.NewGuid())) Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM customer"));
        Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@request", ("request", committedRequest)));
        Assert.DoesNotContain("contentBase64", recovered.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        var customer = Guid.Parse((await Customers(h))[0]!["id"]!.GetValue<string>());
        foreach (var key in new[] { Guid.Parse(draft.Stage["requestId"]!.GetValue<string>()), Guid.Parse(PlanId(draft.Plan)), committedRequest })
        {
            using var generic = await h.Send("GET", "/api/v1/customers/" + customer + "/operations/" + key);
            Assert.Equal(HttpStatusCode.NotFound, generic.StatusCode);
            Assert.DoesNotContain("contentBase64", await generic.Content.ReadAsStringAsync(Ct), StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE to_jsonb(audit_event)::text LIKE '%contentBase64%'"));
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE strpos(to_jsonb(audit_event)::text,@original)>0", ("original", Convert.ToBase64String(draft.Bytes))));
    }

    [Fact]
    public async Task AuditAfterInsertAndMidDeviceFailureRollbackEverythingButPreviouslyStagedOriginalAndPlan()
    {
        foreach (bool auditFailure in new[] { true, false })
        {
            await using var h = await Harness.Create(); var draft = await Prepare(h, Project(10)); var request = Guid.NewGuid();
            var state = await DataState(h); var security = Hash(await h.Security());
            await h.Lab.Execute(auditFailure
                ? "CREATE FUNCTION import_failure_fixture() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'fixture_after_audit'; RETURN NEW; END $$; CREATE TRIGGER import_failure_fixture AFTER INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION import_failure_fixture()"
                : "CREATE FUNCTION import_failure_fixture() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF (SELECT count(*) FROM inventory_device)>=5 THEN RAISE EXCEPTION 'fixture_mid_insert'; END IF; RETURN NEW; END $$; CREATE TRIGGER import_failure_fixture AFTER INSERT ON inventory_device FOR EACH ROW EXECUTE FUNCTION import_failure_fixture()");
            using (var failed = await Commit(h, draft, request)) Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            Assert.Equal(state, await DataState(h)); Assert.Equal(security, Hash(await h.Security()));
            await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM inventory_connection_endpoint"));
            using (var status = await h.Send("GET", Root + "/operations/" + request)) Assert.Equal("notRecorded", (await h.Json(status))["state"]!.GetValue<string>());
            await AssertOriginal(h, draft.Stage, draft.Bytes);
            await h.Lab.Execute(auditFailure ? "DROP TRIGGER import_failure_fixture ON audit_event; DROP FUNCTION import_failure_fixture()" : "DROP TRIGGER import_failure_fixture ON inventory_device; DROP FUNCTION import_failure_fixture()");
            using var retry = await Commit(h, draft, request); Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            await AssertDatabaseCounts(h, 10, 10, 10, 10, 10, 20, 20, 40, 10);
        }
    }

    [Fact]
    public async Task CommitRechecksRevokedCapabilityAndCurrentSessionAfterWaitingForHouseLock()
    {
        foreach (bool revokeSession in new[] { false, true })
        {
            await using var h = await Harness.Create(); var draft = await Prepare(h, Project(1)); var request = Guid.NewGuid();
            await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct); await using var tx = await db.BeginTransactionAsync(Ct);
            await using (var hold = new NpgsqlCommand("SELECT id FROM systemhaus FOR UPDATE", db, tx)) await hold.ExecuteNonQueryAsync(Ct);
            var pending = Commit(h, draft, request); bool waiting = false;
            for (int i = 0; i < 250; i++)
            {
                if (await h.Lab.Count("SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND cardinality(pg_blocking_pids(pid))>0") > 0) { waiting = true; break; }
                await Task.Delay(20, Ct);
            }
            Assert.True(waiting, "HTTP commit reached the held PostgreSQL row lock before revocation.");
            await h.Lab.Execute(revokeSession ? "DELETE FROM app_session WHERE user_id=@user" : "DELETE FROM permission_grant WHERE capability='reports.export'", ("user", h.Lab.Admin.Id));
            await tx.CommitAsync(Ct);
            using var denied = await pending;
            Assert.Equal(revokeSession ? HttpStatusCode.Unauthorized : HttpStatusCode.Forbidden, denied.StatusCode);
            await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            Assert.Equal(draft.Revision, await h.Lab.Count("SELECT revision FROM systemhaus"));
            Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@request", ("request", request)));
            Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@request", ("request", request)));
            Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM operation"));
        }
    }

    [Fact]
    public async Task UnrecordedStageCancellationFencesDelayedOriginalWithoutKeepingAnImportArtifact()
    {
        await using var h = await Harness.Create(); long revision = await h.Revision(); var request = Guid.NewGuid();
        var bytes = Bytes(Project(1)); string originalSha256 = Hash(bytes);
        var intent = new { step = "stage", originalSha256 };
        using (var absent = await h.Send("GET", Root + "/operations/" + request))
        {
            Assert.Equal(HttpStatusCode.OK, absent.StatusCode); Assert.Equal("notRecorded", (await h.Json(absent))["state"]!.GetValue<string>());
        }
        using (var cancel = await h.Send("POST", Root + "/operations/" + request + "/cancel", intent, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, cancel.StatusCode); Assert.Equal("cancelled", (await h.Json(cancel))["state"]!.GetValue<string>());
        }
        using (var replay = await h.Send("POST", Root + "/operations/" + request + "/cancel", intent, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode); Assert.Equal("cancelled", (await h.Json(replay))["state"]!.GetValue<string>());
        }
        var state = await DataState(h);
        using (var delayed = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, revision, request))
        {
            Assert.Equal(HttpStatusCode.Conflict, delayed.StatusCode); Assert.Equal("operation_cancelled", (await h.Json(delayed))["error"]!.GetValue<string>());
        }
        using (var reused = await h.Send("POST", Root + "/operations/" + request + "/cancel", new { step = "stage", originalSha256 = new string('0', 64) }, revision, request)) Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        using (var status = await h.Send("GET", Root + "/operations/" + request))
        {
            Assert.Equal(HttpStatusCode.OK, status.StatusCode); var projection = await h.Json(status); Assert.Equal("cancelled", projection["state"]!.GetValue<string>()); Assert.Null(projection["operation"]);
            Assert.DoesNotContain("Base64", projection.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        }
        using (var original = await h.Send("GET", Root + "/" + request + "/original")) Assert.Equal(HttpStatusCode.NotFound, original.StatusCode);
        Assert.Equal(state, await DataState(h)); await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        Assert.Equal(revision, await h.Revision());
        Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM operation"));
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE result_json->>'kind' IN ('inventoryImportStage','inventoryImportPlan','inventoryImport')"));
    }

    [Fact]
    public async Task UnrecordedPreviewCancellationFencesTheExactMappingFragmentAndKeepsOnlyThePriorOriginal()
    {
        await using var h = await Harness.Create(); long revision = await h.Revision(); var request = Guid.NewGuid(); var bytes = Bytes(Project(1));
        var stage = await Stage(h, bytes, revision); var mapping = Mapping(stage);
        mapping["customers"]![0]!["name"] = "Literal <&> España \"one\"";
        mapping["assignments"]![0]!["site"] = "München <&>";
        // Harness.Send serializes new { mapping } with System.Text.Json. Hash the
        // same JSON fragment (including escapes), not a parsed/sorted mapping.
        string mappingSha256 = Hash(mapping.ToJsonString(new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var intent = new { step = "preview", stageId = StageId(stage), mappingSha256 };
        using (var cancel = await h.Send("POST", Root + "/operations/" + request + "/cancel", intent, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, cancel.StatusCode); Assert.Equal("cancelled", (await h.Json(cancel))["state"]!.GetValue<string>());
        }
        using (var replay = await h.Send("POST", Root + "/operations/" + request + "/cancel", intent, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode); Assert.Equal("cancelled", (await h.Json(replay))["state"]!.GetValue<string>());
        }
        var state = await DataState(h);
        using (var delayed = await h.Send("POST", Root + "/" + StageId(stage) + "/preview", new { mapping }, revision, request))
        {
            Assert.Equal(HttpStatusCode.Conflict, delayed.StatusCode); Assert.Equal("operation_cancelled", (await h.Json(delayed))["error"]!.GetValue<string>());
        }
        using (var reused = await h.Send("POST", Root + "/operations/" + request + "/cancel", new { step = "preview", stageId = StageId(stage), mappingSha256 = new string('0', 64) }, revision, request)) Assert.Equal(HttpStatusCode.Conflict, reused.StatusCode);
        using (var status = await h.Send("GET", Root + "/operations/" + request))
        {
            Assert.Equal(HttpStatusCode.OK, status.StatusCode); var projection = await h.Json(status); Assert.Equal("cancelled", projection["state"]!.GetValue<string>()); Assert.Null(projection["operation"]);
        }
        await AssertOriginal(h, stage, bytes); Assert.Equal(state, await DataState(h));
        await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0); Assert.Equal(revision, await h.Revision());
        Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM operation"));
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE result_json->>'kind' IN ('inventoryImportPlan','inventoryImport')"));
    }

    [Fact]
    public async Task DistinctNativeCustomerSourcesCannotBeFlattenedIntoOneDestinationCustomerKey()
    {
        await using var h = await Harness.Create(); long revision = await h.Revision(); var request = Guid.NewGuid();
        // Encoding.UTF8.GetBytes does not emit a BOM: isolate the native mapping
        // decision from the separate original-BOM preservation requirement.
        var bytes = Bytes(NativeBackup(2)); var stage = await Stage(h, bytes, revision);
        Assert.Empty(stage["blockingCodes"]!.AsArray()); Assert.Equal(2, stage["sources"]!.AsArray().Count);
        var mapping = Mapping(stage); string destination = mapping["customers"]![0]!["key"]!.GetValue<string>();
        mapping["customers"]!.AsArray().RemoveAt(1);
        foreach (var assignment in mapping["assignments"]!.AsArray()) assignment!["customerKey"] = destination;
        var state = await DataState(h);
        using var rejected = await h.Send("POST", Root + "/" + StageId(stage) + "/preview", new { mapping }, revision, request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal(state, await DataState(h)); await AssertOriginal(h, stage, bytes);
        await AssertDatabaseCounts(h, 0, 0, 0, 0, 0, 0, 0, 0, 0); Assert.Equal(revision, await h.Revision());
        using var status = await h.Send("GET", Root + "/operations/" + request); Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        Assert.Equal("notRecorded", (await h.Json(status))["state"]!.GetValue<string>());
    }

    private static readonly string[] Collections = ["sites", "buildings", "rooms", "racks", "devices", "portGroups", "ports", "connections"];
    private static readonly string[] Tables = ["customer", "inventory_site", "inventory_building", "inventory_room", "inventory_rack", "inventory_device", "inventory_port_group", "inventory_port", "inventory_connection"];
    private sealed record Draft(JsonObject Stage, JsonObject Plan, long Revision, byte[] Bytes);
    private static string StageId(JsonObject stage) => stage["stageId"]!.GetValue<string>();
    private static string PlanId(JsonObject plan) => plan["planId"]!.GetValue<string>();
    private static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));
    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    private static byte[] Bytes(JsonNode source) => Encoding.UTF8.GetBytes(source.ToJsonString());

    private static async Task<JsonObject> Stage(Harness h, byte[] bytes, long revision, Guid? request = null)
    {
        using var response = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, revision, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await h.Json(response);
    }

    private static JsonObject Mapping(JsonObject stage)
    {
        var customers = new JsonArray(); var assignments = new JsonArray();
        bool native = stage["format"]?.GetValue<string>().StartsWith("RackClickInventory", StringComparison.Ordinal) == true;
        int i = 0;
        foreach (var source in stage["sources"]!.AsArray())
        {
            string key = "customer-key-" + i;
            customers.Add(new JsonObject { ["key"] = key, ["name"] = $"Destination client {i}" });
            var assignment = new JsonObject { ["sourceKey"] = source!["sourceKey"]!.GetValue<string>(), ["customerKey"] = key };
            if (!native)
            {
                assignment["site"] = $"Site {i}"; assignment["building"] = $"Building {i}";
                assignment["room"] = $"Room {i}"; assignment["rackName"] = $"Destination rack {i}";
            }
            assignments.Add(assignment); i++;
        }
        return new JsonObject { ["customers"] = customers, ["assignments"] = assignments };
    }

    private static async Task<Draft> Prepare(Harness h, JsonObject source, Action<JsonObject, JsonObject>? changeMapping = null)
    {
        long revision = await h.Revision(); var bytes = Bytes(source); var stage = await Stage(h, bytes, revision);
        Assert.Empty(stage["blockingCodes"]!.AsArray());
        var mapping = Mapping(stage); changeMapping?.Invoke(mapping, stage);
        return await Preview(h, stage, mapping, revision, bytes);
    }

    private static async Task<Draft> Preview(Harness h, JsonObject stage, JsonObject mapping, long revision, byte[] bytes)
    {
        Guid request = Guid.NewGuid();
        using var response = await h.Send("POST", Root + "/" + StageId(stage) + "/preview", new { mapping }, revision, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); var plan = await h.Json(response);
        Assert.Equal(request.ToString(), PlanId(plan)); Assert.Equal(Hash(bytes), plan["originalSha256"]!.GetValue<string>());
        Assert.Equal(64, plan["planSha256"]!.GetValue<string>().Length);
        Assert.Equal(mapping["customers"]!.AsArray().Count, plan["customers"]!.AsArray().Count);
        Assert.Equal(revision, plan["systemhausRevision"]!.GetValue<long>());
        return new Draft(stage, plan, revision, bytes);
    }

    private static JsonObject CommitBody(Draft draft) => new()
    {
        ["planSha256"] = draft.Plan["planSha256"]!.DeepClone(), ["originalSha256"] = draft.Stage["originalSha256"]!.DeepClone(), ["confirmation"] = "IMPORT NEW CUSTOMERS"
    };
    private static JsonObject CancelBody(Draft draft) => new()
    {
        ["planId"] = PlanId(draft.Plan), ["planSha256"] = draft.Plan["planSha256"]!.DeepClone(), ["originalSha256"] = draft.Stage["originalSha256"]!.DeepClone()
    };
    private static Task<HttpResponseMessage> Commit(Harness h, Draft draft, Guid request) =>
        h.Send("POST", Root + "/" + PlanId(draft.Plan) + "/commit", CommitBody(draft), draft.Revision, request);

    private static async Task<JsonArray> Customers(Harness h)
    {
        using var response = await h.Send("GET", "/api/v1/customers"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(Ct))!.AsArray();
    }
    private static async Task<JsonObject> Inventory(Harness h, Guid customer)
    {
        using var response = await h.Send("GET", "/api/v1/customers/" + customer + "/project"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await h.Json(response);
    }
    private static async Task<string> HouseName(Harness h)
    {
        using var response = await h.Send("GET", "/api/v1/systemhaus"); Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await h.Json(response))["name"]!.GetValue<string>();
    }
    private static void Counts(JsonNode counts, params int[] expected)
    {
        string[] names = ["customers", .. Collections]; Assert.Equal(names.Length, expected.Length);
        for (int i = 0; i < names.Length; i++) Assert.Equal(expected[i], counts[names[i]]!.GetValue<int>());
    }
    private static void CountsForInventory(JsonObject inventory, params int[] expected)
    {
        Assert.Equal(Collections.Length, expected.Length);
        for (int i = 0; i < Collections.Length; i++) Assert.Equal(expected[i], inventory[Collections[i]]!.AsArray().Count);
    }
    private static async Task AssertDatabaseCounts(Harness h, params int[] expected)
    {
        Assert.Equal(Tables.Length, expected.Length);
        for (int i = 0; i < Tables.Length; i++) Assert.Equal((long)expected[i], await h.Lab.Count("SELECT count(*) FROM " + Tables[i]));
    }
    private static async Task<string> DataState(Harness h)
    {
        var tables = new[] { "systemhaus", "operation", "audit_event", "audit_context", "audit_context_object", "inventory_connection_endpoint" }.Concat(Tables);
        var rows = new List<string>(); await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach (string table in tables)
        {
            await using var command = new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM " + table + " t", db);
            rows.Add(table + ":" + await command.ExecuteScalarAsync(Ct));
        }
        // Compare digests so an assertion cannot disclose private original files or security material.
        return Hash(string.Join("\n", rows));
    }
    private static IEnumerable<string> IdentityValues(JsonNode? node)
    {
        if (node is JsonObject obj)
        {
            foreach (var field in obj)
            {
                if (field.Key is "id" or "customerId" && field.Value is JsonValue value && value.TryGetValue<string>(out string? id)) yield return id;
                foreach (var nested in IdentityValues(field.Value)) yield return nested;
            }
        }
        else if (node is JsonArray array) foreach (var child in array) foreach (var id in IdentityValues(child)) yield return id;
    }

    private static JsonObject NativeBackup(int count)
    {
        var customers = new JsonArray();
        for (int i = 0; i < count; i++)
        {
            string customer = Guid.NewGuid().ToString(), site = Guid.NewGuid().ToString(), building = Guid.NewGuid().ToString(), room = Guid.NewGuid().ToString(),
                rack = Guid.NewGuid().ToString(), device = Guid.NewGuid().ToString(), group = Guid.NewGuid().ToString(), first = Guid.NewGuid().ToString(), second = Guid.NewGuid().ToString();
            var ports = new JsonArray();
            for (int p = 0; p < 2; p++) ports.Add(new JsonObject
            {
                ["id"] = p == 0 ? first : second, ["deviceId"] = device, ["groupId"] = group, ["type"] = p == 0 ? "rj45_poe" : "rj45", ["gn"] = p + 1,
                ["sortOrder"] = p, ["label"] = "Native port <&>", ["status"] = "free", ["poe"] = p == 0, ["watts"] = p == 0 ? 6.5 : null,
                ["color"] = "#A1B2C3", ["face"] = "rear", ["powerRole"] = "unspecified", ["properties"] = new JsonObject { ["nativeLiteral"] = first }
            });
            var inventory = new JsonObject
            {
                ["sites"] = new JsonArray(new JsonObject { ["id"] = site, ["name"] = "Native site", ["properties"] = new JsonObject() }),
                ["buildings"] = new JsonArray(new JsonObject { ["id"] = building, ["siteId"] = site, ["name"] = "Native building", ["properties"] = new JsonObject() }),
                ["rooms"] = new JsonArray(new JsonObject { ["id"] = room, ["buildingId"] = building, ["name"] = "Native room", ["properties"] = new JsonObject() }),
                ["racks"] = new JsonArray(new JsonObject { ["id"] = rack, ["roomId"] = room, ["name"] = "Native rack", ["location"] = "Native aisle", ["sizeU"] = 24, ["properties"] = new JsonObject() }),
                ["devices"] = new JsonArray(new JsonObject { ["id"] = device, ["rackId"] = rack, ["roomId"] = null, ["kind"] = "rackEquipment", ["name"] = $"Native device {i}",
                    ["sizeU"] = 1, ["sortOrder"] = 0, ["poeBudget"] = 30, ["hardwareProfileKey"] = null, ["mountParentId"] = null, ["mountSlotKey"] = null,
                    ["properties"] = new JsonObject { ["literalUuid"] = first, ["rackclickInternalTopologyV1"] = new JsonObject { ["version"] = 1,
                        ["nodes"] = new JsonArray(new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["kind"] = "data", ["name"] = "Native pass <&>", ["source"] = "manual", ["ports"] = new JsonArray(first, second) }) } } }),
                ["portGroups"] = new JsonArray(new JsonObject { ["id"] = group, ["deviceId"] = device, ["type"] = "rj45", ["name"] = "Native group", ["prefix"] = "N", ["sortOrder"] = 0 }),
                ["ports"] = ports,
                ["connections"] = new JsonArray(new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["fromPortId"] = first, ["toPortId"] = second, ["note"] = "Native cable <&>",
                    ["color"] = "#123456", ["patch"] = "tested", ["createdAt"] = "2026-11-12T00:00:00Z", ["properties"] = new JsonObject { ["nativeLiteral"] = first } })
            };
            customers.Add(new JsonObject { ["id"] = customer, ["name"] = $"Native source customer {i}", ["revision"] = 4, ["inventory"] = inventory });
        }
        return new JsonObject { ["formatVersion"] = 2, ["kind"] = "RackClickInventoryBackup", ["schemaVersion"] = 51, ["createdAt"] = "2026-11-12T00:00:00Z", ["features"] = new JsonArray("internalTopologyV1"), ["customers"] = customers };
    }

    private static async Task AssertOriginal(Harness h, JsonObject stage, byte[] bytes)
    {
        using var original = await h.Send("GET", Root + "/" + stage["stageId"]!.GetValue<string>() + "/original");
        Assert.Equal(HttpStatusCode.OK, original.StatusCode);
        Assert.Equal("attachment", original.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/octet-stream", original.Content.Headers.ContentType?.MediaType);
        Assert.Contains("nosniff", original.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(bytes, await original.Content.ReadAsByteArrayAsync(Ct));
    }

    private static JsonObject Project(int customers)
    {
        var racks = new JsonArray();
        for (int i = 0; i < customers; i++)
        {
            var devices = new JsonArray();
            for (int d = 0; d < 2; d++)
            {
                var ports = new JsonArray();
                for (int p = 0; p < 2; p++) ports.Add(new JsonObject
                {
                    ["id"] = $"port-{i}-{d}-{p}", ["type"] = p == 0 ? "rj45_poe" : "rj45", ["gn"] = p + 1,
                    ["groupId"] = $"group-{i}-{d}", ["groupName"] = "Copper <literal>", ["groupPrefix"] = "P-",
                    ["label"] = $"Port {i}/{d}/{p} <&>", ["status"] = p == 1 ? "reserved" : "free",
                    ["poe"] = p == 0, ["watts"] = p == 0 ? 6.5 : null, ["rackclickFace"] = p == 0 ? "front" : "rear",
                    ["portColor"] = "#A1B2C3", ["userNote"] = "Keep literal port-0-0-0"
                });
                devices.Add(new JsonObject { ["id"] = $"device-{i}-{d}", ["name"] = $"Device {i}/{d}", ["u"] = 1,
                    ["poeBudget"] = 30, ["ports"] = ports, ["custom"] = new JsonObject { ["literalId"] = "port-0-0-0" } });
            }
            racks.Add(new JsonObject
            {
                ["id"] = $"rack-{i}", ["name"] = $"Source rack {i}", ["size"] = 24, ["location"] = $"Aisle {i}",
                ["rackclickLocation"] = new JsonObject { ["client"] = $"Source client {i}", ["site"] = "Source site", ["building"] = "Source building", ["room"] = "Source room" },
                ["devs"] = devices, ["conns"] = new JsonArray(new JsonObject { ["id"] = $"cable-{i}",
                    ["fd"] = $"device-{i}-0", ["td"] = $"device-{i}-1", ["fp"] = $"port-{i}-0-0", ["tp"] = $"port-{i}-1-0",
                    ["note"] = $"Cable {i} <&>", ["color"] = "#123456", ["patchStatus"] = "tested", ["lengthMetres"] = 2.5 })
            });
        }
        return new JsonObject { ["version"] = "0.8", ["rackclickSystemhaus"] = "Untrusted source House", ["racks"] = racks, ["crossConns"] = new JsonArray() };
    }
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;
using AccountLab = RackClick.Quality.Tests.MfaAccountManagementTests.Laboratory;

namespace RackClick.Quality.Tests;

// Every import/export/edit crosses HTTP. SQL only observes the persisted plan and
// durable state, or installs a synthetic audit failure in this test's own database.
[Collection("MfaHttp")]
public sealed class InventoryRoundTripTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string[] Collections = InventoryRoundTripComparer.Collections;
    private const string Topology = "rackclickInternalTopologyV1";

    [Theory]
    [InlineData("customer", 1)] [InlineData("customer", 2)]
    [InlineData("rack", 1)] [InlineData("rack", 2)]
    [InlineData("backup", 1)] [InlineData("backup", 2)]
    public async Task AllSixNativeProfilesExportImportAndReexportEveryFieldInAnIndependentDatabase(string scope, int version)
    {
        await using var source = await Harness.Create();
        var fixture = NativeFixture(version == 2); await Restore(source, fixture);
        var first = fixture["customers"]![0]!; string customer = S(first, "id");
        string rack = S(first["inventory"]!["racks"]![0]!, "id");
        var exported = await Export(source, scope, customer, rack);
        Assert.Equal(version, exported.Document["formatVersion"]!.GetValue<int>());
        await using var target = await Harness.Create(); AssertIndependent(source, target);
        Assert.Equal(0, await target.Lab.Count("SELECT count(*) FROM customer"));
        var security = Hash(await target.Security());
        var imported = await Import(target, exported.Bytes);
        Assert.All(imported.Plan["identityMap"]!.AsArray(), entry => Assert.NotEqual(S(entry!, "sourceId"), S(entry!, "targetId")));
        string mappedCustomer = Remapped(imported.Plan, "customers", customer, customer);
        string mappedRack = Remapped(imported.Plan, "racks", customer, rack);
        var roundtrip = await Export(target, scope, mappedCustomer, mappedRack);
        Equal(exported.Document, roundtrip.Document, imported.Plan);
        Assert.Equal(security, Hash(await target.Security()));
        await Original(target, imported.Stage, exported.Bytes);
        AssertRepeatedNumbersAndLiteralUuids(roundtrip.Document, S(first["inventory"]!["ports"]![0]!, "id"));
        if (scope == "backup")
        {
            var customers = roundtrip.Document["customers"]!.AsArray();
            Assert.Equal(2, customers.Count); Assert.Equal(2, customers.Select(c => S(c!, "id")).Distinct().Count());
            Assert.All(customers, c => Assert.Equal("Homonym Ω", S(c!, "name")));
        }
    }

    [Theory] [InlineData(1)] [InlineData(2)]
    public async Task GlobalRestoreIntoAnotherEmptyDatabasePreservesAllIdsNamesRevisionsAndFieldsExactly(int version)
    {
        await using var source = await Harness.Create(); await Restore(source, NativeFixture(version == 2));
        var exported = await Export(source, "backup");
        await using var target = await Harness.Create(); AssertIndependent(source, target);
        Assert.Equal(0, await target.Lab.Count("SELECT count(*) FROM customer"));
        var security = Hash(await target.Security()); await Restore(target, exported.Document);
        var roundtrip = await Export(target, "backup");
        Equal(exported.Document, roundtrip.Document);
        Assert.Equal(security, Hash(await target.Security()));
    }

    [Theory]
    [InlineData("project", "backup")] [InlineData("project", "customer")] [InlineData("project", "rack")]
    [InlineData("standalone", "backup")] [InlineData("standalone", "customer")] [InlineData("standalone", "rack")]
    [InlineData("legacy", "backup")] [InlineData("legacy", "customer")] [InlineData("legacy", "rack")]
    public async Task Rc9ShapesBecomeCurrentNativeAndTravelWithTheirExactOriginalIntoAnIndependentDatabase(string shape, string scope)
    {
        await using var source = await Harness.Create(); var rc9 = Rc9Fixture(shape);
        byte[] original = Bytes(rc9); var firstImport = await Import(source, original);
        var all = await Export(source, "backup"); Assert.Equal(1, all.Document["formatVersion"]!.GetValue<int>());
        var customers = all.Document["customers"]!.AsArray();
        Assert.Equal(shape == "project" ? 2 : 1, customers.Count);
        Assert.Equal(customers.Count, customers.Select(c => S(c!, "id")).Distinct().Count());
        Assert.All(customers, c => Assert.Equal("Homonym Ω", S(c!, "name")));
        foreach (var customer in customers)
        {
            var inventory = customer!["inventory"]!;
            foreach (string collection in new[] { "racks", "devices", "ports", "connections" })
            foreach (var row in inventory[collection]!.AsArray())
            {
                var properties = row!["properties"]!; string originalId = S(properties, "rc9OriginalId");
                if (shape != "project" && collection == "racks") { Assert.Equal("rc9rack:0", originalId); continue; }
                Assert.StartsWith("original-", originalId, StringComparison.Ordinal);
                Assert.Equal("user collision " + originalId, S(properties["rc9PreservedSourceFields"]!, "rc9OriginalId"));
                Assert.Equal("user backup " + originalId, S(properties["rc9PreservedSourceFields"]!["rc9PreservedSourceFields"]!, "prior"));
                Assert.Equal(new[] { "second", "first", "third" }, properties["unknownExtension"]!["ordered"]!.AsArray().Select(v => v!.GetValue<string>()));
            }
            Assert.Equal(4, inventory["ports"]!.AsArray().Count);
            Assert.All(inventory["devices"]!.AsArray(), device =>
            {
                var ports = inventory["ports"]!.AsArray().Where(p => S(p!, "deviceId") == S(device!, "id")).ToArray();
                Assert.Equal(2, ports.Length); Assert.All(ports, p => Assert.Equal(1, p!["gn"]!.GetValue<int>()));
                Assert.Equal(2, ports.Select(p => S(p!, "groupId")).Distinct().Count());
            });
            if (shape == "project")
            {
                string json = (await Snapshot(source, S(customer, "id"))).ToJsonString();
                Assert.DoesNotContain("GLOBAL-CLIENT-A-SENTINEL", json, StringComparison.Ordinal);
                Assert.DoesNotContain("GLOBAL-CLIENT-B-SENTINEL", json, StringComparison.Ordinal);
            }
        }
        if (shape != "project")
            Assert.Equal("root custom", S(customers[0]!["inventory"]!["racks"]![0]!["properties"]!["rc9RackExport"]!, "rootUnknown"));
        await Original(source, firstImport.Stage, original);
        string sourceCustomer = S(customers[0]!, "id"), sourceRack = S(customers[0]!["inventory"]!["racks"]![0]!, "id");
        var native = scope == "backup" ? all : await Export(source, scope, sourceCustomer, sourceRack);
        if (shape == "project")
        {
            Assert.DoesNotContain("GLOBAL-CLIENT-A-SENTINEL", native.Document.ToJsonString(), StringComparison.Ordinal);
            Assert.DoesNotContain("GLOBAL-CLIENT-B-SENTINEL", native.Document.ToJsonString(), StringComparison.Ordinal);
        }
        await using var target = await Harness.Create(); AssertIndependent(source, target);
        var secondImport = await Import(target, native.Bytes);
        var roundtrip = await Export(target, scope, scope == "backup" ? "" : Remapped(secondImport.Plan, "customers", sourceCustomer, sourceCustomer),
            scope == "rack" ? Remapped(secondImport.Plan, "racks", sourceCustomer, sourceRack) : "");
        Equal(native.Document, roundtrip.Document, secondImport.Plan);
        await Original(target, secondImport.Stage, native.Bytes); await Original(source, firstImport.Stage, original);
        // This fixture has one provenance. Multiple origins require one exact
        // companion per origin; this is an explicit test manifest, not an SQL association.
        long revision = await target.Revision(), rowCount = await target.Lab.Count("SELECT count(*) FROM customer");
        var companionStage = await StageOnly(target, original);
        Assert.Equal(revision, await target.Revision()); Assert.Equal(rowCount, await target.Lab.Count("SELECT count(*) FROM customer"));
        await Original(target, companionStage, original);
        var link = PairLink(native.Bytes, firstImport.Stage, firstImport.Plan, secondImport.Stage, secondImport.Plan, companionStage);
        Assert.Empty(InventoryRoundTripComparer.CompanionDifferences(native.Bytes, original, firstImport.Stage, firstImport.Plan, secondImport.Stage, secondImport.Plan, companionStage, link));
    }

    [Fact]
    public async Task KnownHierarchyDevicePortAndCableEditsAndNestedPropertiesPatchesPreserveAllOtherFields()
    {
        await using var h = await Harness.Create(); await Restore(h, NativeFixture(true));
        var before = (await Export(h, "backup")).Document; var expected = before.DeepClone().AsObject();
        var customer = expected["customers"]![0]!; string customerId = S(customer, "id"); var inventory = customer["inventory"]!;
        var site = inventory["sites"]![0]!; var device = inventory["devices"]![0]!;
        var port = inventory["ports"]![0]!; var cable = inventory["connections"]![0]!;
        object Patch() => new { unknownNested = new { nested = new { known = "edited" } } };
        await Command(h, customerId, "site.update", new { id = S(site, "id"), name = "Edited site <&> Ω", properties = Patch() });
        await Command(h, customerId, "device.update", new { id = S(device, "id"), name = "Edited device <&> Ω", properties = Patch() });
        await Command(h, customerId, "ports.update", new { deviceId = S(port, "deviceId"), groupId = S(port, "groupId"), groupType = "rj45", portIds = new[] { S(port, "id") }, changes = new { label = "Edited port <&> Ω", properties = Patch() } });
        await Command(h, customerId, "connections.update", new { connectionId = S(cable, "id"), note = "Edited cable <&> Ω", properties = Patch() });
        site["name"] = "Edited site <&> Ω"; device["name"] = "Edited device <&> Ω";
        port["label"] = "Edited port <&> Ω"; cable["note"] = "Edited cable <&> Ω";
        foreach (var row in new[] { site, device, port, cable }) row["properties"]!["unknownNested"]!["nested"]!["known"] = "edited";
        customer["revision"] = customer["revision"]!.GetValue<long>() + 4;
        var after = await Export(h, "backup"); Equal(expected, after.Document);
        await using var target = await Harness.Create(); AssertIndependent(h, target);
        var imported = await Import(target, after.Bytes); Equal(after.Document, (await Export(target, "backup")).Document, imported.Plan);
    }

    [Fact]
    public async Task CustomerScopedReaderSeesItsCurrentInventoryWithoutGlobalRc9MetadataOrTheAdministrativeOriginal()
    {
        await using var h = await Harness.Create(); var imported = await Import(h, Bytes(Rc9Fixture("project")));
        var archive = (await Export(h, "backup")).Document;
        var customer = archive["customers"]![0]!; string id = S(customer, "id"), rack = S(customer["inventory"]!["racks"]![0]!, "id");
        var reader = await Reader(h, id);
        using (var snapshot = await SendAs(h, reader, "GET", "/api/v1/customers/" + id + "/project"))
        {
            Assert.Equal(HttpStatusCode.OK, snapshot.StatusCode);
            string json = await snapshot.Content.ReadAsStringAsync(Ct); Assert.DoesNotContain("GLOBAL-CLIENT-", json, StringComparison.Ordinal);
        }
        foreach (string scope in new[] { "customer", "rack" })
        {
            string route = "/api/v1/customers/" + id + (scope == "rack" ? "/racks/" + rack : "") + "/exports/inventory-json";
            using var response = await SendAs(h, reader, "POST", route, new { formatVersion = 1, scope }, await CustomerRevision(h, id));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var receipt = await h.Json(response); string json = Encoding.UTF8.GetString(Convert.FromBase64String(S(receipt["archive"]!, "contentBase64")));
            Assert.DoesNotContain("GLOBAL-CLIENT-", json, StringComparison.Ordinal);
        }
        using var original = await SendAs(h, reader, "GET", "/api/v1/imports/" + S(imported.Stage, "stageId") + "/original");
        Assert.Contains(original.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        Assert.DoesNotContain("GLOBAL-CLIENT-", await original.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
    }

    [Fact]
    public async Task OversizeUnknownPropertiesRejectWithoutAnyRevisionAuditOperationOrRowChange()
    {
        await using var h = await Harness.Create(); var fixture = NativeFixture(true);
        var customer = fixture["customers"]![0]!; var properties = customer["inventory"]!["sites"]![0]!["properties"]!.AsObject();
        properties["largeSibling"] = new string('s', 6000);
        Assert.InRange(Bytes(properties).Length, 1, 8192); await Restore(h, fixture);
        string id = S(customer, "id"); string site = S(customer["inventory"]!["sites"]![0]!, "id");
        string before = await State(h); Guid request = Guid.NewGuid();
        using var rejected = await h.Send("POST", Commands(id), new { type = "site.update", payload = new { id = site, properties = new { unknownTooLarge = new string('x', 2500) } } }, await CustomerRevision(h, id), request);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode); Assert.Equal("properties_too_large", S(await h.Json(rejected), "error"));
        Assert.Equal(before, await State(h));
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@r", ("r", request)));
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM audit_event WHERE request_id=@r", ("r", request)));
    }

    [Fact]
    public async Task ForcedImportAuditFailureRollsBackAllRowsRevisionsAndTheReceiptInAnIndependentDatabase()
    {
        await using var source = await Harness.Create(); await Restore(source, NativeFixture(true)); var native = await Export(source, "backup");
        await using var target = await Harness.Create(); AssertIndependent(source, target);
        var draft = await Prepare(target, native.Bytes);
        await target.Lab.Execute("CREATE FUNCTION p04_reject_audit() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.action='inventory.import.commit' THEN RAISE EXCEPTION 'p04 synthetic audit failure'; END IF; RETURN NEW; END $$; CREATE TRIGGER p04_reject_audit BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION p04_reject_audit()");
        string before = await State(target); Guid request = Guid.NewGuid();
        using var failed = await Commit(target, draft, request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode); Assert.Equal(before, await State(target));
        Assert.Equal(0, await target.Lab.Count("SELECT count(*) FROM customer"));
        Assert.Equal(0, await target.Lab.Count("SELECT count(*) FROM operation WHERE request_id=@r", ("r", request)));
        await Original(target, draft.Stage, native.Bytes);
    }

    [Theory]
    [InlineData("delete-extension")] [InlineData("change-fk")] [InlineData("merge-homonyms")]
    [InlineData("change-uuid-literal")] [InlineData("remove-repeated-gn-group")] [InlineData("reorder-extension-array")]
    public void IndependentComparerRejectsEveryLossThatAPruningOrNameBasedOracleCouldHide(string mutation)
    {
        var expected = NativeFixture(true); var actual = expected.DeepClone().AsObject();
        var inventory = actual["customers"]![0]!["inventory"]!;
        switch (mutation)
        {
            case "delete-extension": inventory["ports"]![0]!["properties"]!.AsObject().Remove("unknownNested"); break;
            case "change-fk": inventory["buildings"]![0]!["siteId"] = Guid.NewGuid().ToString(); break;
            case "merge-homonyms": actual["customers"]!.AsArray().RemoveAt(1); break;
            case "change-uuid-literal": inventory["devices"]![0]!["properties"]!["literalUuid"] = Guid.NewGuid().ToString(); break;
            case "remove-repeated-gn-group": inventory["ports"]!.AsArray().RemoveAt(1); inventory["portGroups"]!.AsArray().RemoveAt(1); break;
            case "reorder-extension-array": inventory["sites"]![0]!["properties"]!["unknownNested"]!["ordered"] = new JsonArray("third", "first", "second"); break;
            default: throw new InvalidOperationException(mutation);
        }
        Assert.NotEmpty(InventoryRoundTripComparer.Differences(expected, actual));
    }

    [Fact]
    public void IndependentComparerIgnoresOnlyInventoryRowAndCustomerOrderAndArchiveCreationTime()
    {
        var expected = NativeFixture(true); var actual = expected.DeepClone().AsObject();
        foreach (var customer in actual["customers"]!.AsArray())
        foreach (string collection in Collections)
        {
            var rows = customer!["inventory"]![collection]!.AsArray();
            customer["inventory"]![collection] = new JsonArray(rows.Reverse().Select(n => n!.DeepClone()).ToArray());
        }
        actual["customers"] = new JsonArray(actual["customers"]!.AsArray().Reverse().Select(n => n!.DeepClone()).ToArray());
        actual["createdAt"] = "2026-12-01T22:00:00Z";
        Equal(expected, actual);
        actual["customers"]![0]!["inventory"]!["connections"]![0]!["createdAt"] = "2026-12-01T22:00:00Z";
        Assert.NotEmpty(InventoryRoundTripComparer.Differences(expected, actual));
    }

    [Theory] [InlineData("missing")] [InlineData("altered")] [InlineData("swapped")]
    public void OriginalCompanionVerifierRejectsMissingAlteredAndAnotherValidPairsOriginal(string mutation)
    {
        var pair = SyntheticPair("A");
        Assert.Empty(InventoryRoundTripComparer.CompanionDifferences(pair.Current, pair.Original, pair.SourceStage, pair.SourcePlan, pair.CurrentStage, pair.TargetPlan, pair.OriginalStage, pair.Link));
        byte[]? bytes = pair.Original; JsonObject? stage = pair.OriginalStage;
        if (mutation == "missing") { bytes = null; stage = null; }
        if (mutation == "altered") bytes = Encoding.UTF8.GetBytes("{\"globalMetadata\":\"ALTERED\"}");
        if (mutation == "swapped") { var other = SyntheticPair("B"); bytes = other.Original; stage = other.OriginalStage; }
        Assert.NotEmpty(InventoryRoundTripComparer.CompanionDifferences(pair.Current, bytes, pair.SourceStage, pair.SourcePlan, pair.CurrentStage, pair.TargetPlan, stage, pair.Link));
    }

    [Fact]
    public void TwoProvenancesRequireBothExactOriginalCompanions()
    {
        var a = SyntheticPair("A"); var b = SyntheticPair("B");
        var provided = new Dictionary<string, (byte[] Bytes, JsonObject Stage)> { [S(a.SourceStage, "stageId")] = (a.Original, a.OriginalStage) };
        var differences = new List<string>();
        foreach (var required in new[] { a, b })
        {
            bool present = provided.TryGetValue(S(required.SourceStage, "stageId"), out var companion);
            differences.AddRange(InventoryRoundTripComparer.CompanionDifferences(required.Current, present ? companion.Bytes : null,
                required.SourceStage, required.SourcePlan, required.CurrentStage, required.TargetPlan, present ? companion.Stage : null, required.Link));
        }
        Assert.Contains("Missing original companion", differences);
    }

    private sealed record Archive(JsonObject Document, byte[] Bytes);
    private sealed record Draft(JsonObject Stage, JsonObject Plan, long Revision);
    private sealed record ReaderSession(Guid Id, string Cookie, string Csrf);
    private sealed record Pair(byte[] Current, byte[] Original, JsonObject SourceStage, JsonObject SourcePlan,
        JsonObject CurrentStage, JsonObject TargetPlan, JsonObject OriginalStage, JsonObject Link);
    private static string S(JsonNode node, string key) => node[key]!.GetValue<string>();
    private static byte[] Bytes(JsonNode value) => Encoding.UTF8.GetBytes(value.ToJsonString());
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
    private static string Hash(string value) => Hash(Encoding.UTF8.GetBytes(value));
    private static string Commands(string customer) => "/api/v1/customers/" + customer + "/commands";
    private static void Equal(JsonObject source, JsonObject target, JsonObject? plan = null)
    { var differences = InventoryRoundTripComparer.Differences(source, target, plan); Assert.True(differences.Count == 0, string.Join("\n", differences)); }
    private static void AssertIndependent(Harness source, Harness target)
    {
        Assert.NotEqual(new NpgsqlConnectionStringBuilder(source.Lab.RuntimeConnection).Database, new NpgsqlConnectionStringBuilder(target.Lab.RuntimeConnection).Database);
    }
    private static JsonObject PairLink(byte[] current, JsonObject sourceStage, JsonObject sourcePlan,
        JsonObject currentStage, JsonObject targetPlan, JsonObject originalStage) => new()
    {
        ["currentSha256"] = Hash(current), ["originalSha256"] = sourceStage["originalSha256"]!.DeepClone(),
        ["originalByteLength"] = sourceStage["byteLength"]!.DeepClone(), ["sourceOriginalStageId"] = sourceStage["stageId"]!.DeepClone(),
        ["sourcePlanId"] = sourcePlan["planId"]!.DeepClone(), ["sourcePlanSha256"] = sourcePlan["planSha256"]!.DeepClone(), ["sourceIdentityMap"] = sourcePlan["identityMap"]!.DeepClone(),
        ["destinationCurrentStageId"] = currentStage["stageId"]!.DeepClone(), ["destinationPlanId"] = targetPlan["planId"]!.DeepClone(),
        ["destinationPlanSha256"] = targetPlan["planSha256"]!.DeepClone(), ["destinationIdentityMap"] = targetPlan["identityMap"]!.DeepClone(), ["destinationOriginalStageId"] = originalStage["stageId"]!.DeepClone()
    };
    private static Pair SyntheticPair(string origin)
    {
        byte[] current = Encoding.UTF8.GetBytes("{\"current\":\"shared-current\"}"), original = Encoding.UTF8.GetBytes("{\"globalMetadata\":\"" + origin + "\"}");
        JsonObject Stage(byte[] bytes) => new() { ["stageId"] = Guid.NewGuid().ToString(), ["originalSha256"] = Hash(bytes), ["byteLength"] = bytes.Length };
        var sourceStage = Stage(original); var currentStage = Stage(current); var originalStage = Stage(original);
        JsonObject Plan(JsonObject stage)
        {
            var plan = new JsonObject { ["planId"] = Guid.NewGuid().ToString(), ["stageId"] = stage["stageId"]!.DeepClone(), ["originalSha256"] = stage["originalSha256"]!.DeepClone(),
                ["identityMap"] = new JsonArray(new JsonObject { ["kind"] = "racks", ["sourceKey"] = "origin-" + origin, ["sourceId"] = "original-" + origin, ["targetId"] = Guid.NewGuid().ToString() }) };
            plan["planSha256"] = Hash(Bytes(plan)); return plan;
        }
        var sourcePlan = Plan(sourceStage); var targetPlan = Plan(currentStage);
        return new(current, original, sourceStage, sourcePlan, currentStage, targetPlan, originalStage, PairLink(current, sourceStage, sourcePlan, currentStage, targetPlan, originalStage));
    }
    private static async Task<JsonObject> Snapshot(Harness h, string customer)
    { using var r = await h.Send("GET", "/api/v1/customers/" + customer + "/project"); Assert.Equal(HttpStatusCode.OK, r.StatusCode); return await h.Json(r); }
    private static async Task<long> CustomerRevision(Harness h, string customer) => (await Snapshot(h, customer))["revision"]!.GetValue<long>();
    private static async Task Command(Harness h, string customer, string type, object payload)
    { using var r = await h.Send("POST", Commands(customer), new { type, payload }, await CustomerRevision(h, customer)); Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync(Ct)); }
    private static async Task Restore(Harness h, JsonObject document)
    {
        byte[] bytes = Bytes(document);
        using var r = await h.Send("POST", "/restore", new { contentBase64 = Convert.ToBase64String(bytes), archiveSha256 = Hash(bytes), confirmation = "RESTORE INVENTORY" }, await h.Revision());
        Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync(Ct));
    }
    private static async Task<Archive> Export(Harness h, string scope, string customer = "", string rack = "")
    {
        string path = scope == "backup" ? "/backup" : "/api/v1/customers/" + customer + (scope == "rack" ? "/racks/" + rack : "") + "/exports/inventory-json";
        object body = scope == "backup" ? new { } : new { formatVersion = 1, scope };
        long revision = scope == "backup" ? await h.Revision() : await CustomerRevision(h, customer);
        using var r = await h.Send("POST", path, body, revision); Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync(Ct));
        var receipt = await h.Json(r); byte[] bytes = Convert.FromBase64String(S(receipt["archive"]!, "contentBase64"));
        Assert.Equal(Hash(bytes), S(receipt["archive"]!, "sha256")); Assert.Equal(bytes.Length, receipt["archive"]!["byteLength"]!.GetValue<int>());
        return new(JsonNode.Parse(bytes)!.AsObject(), bytes);
    }
    private static async Task<Draft> Prepare(Harness h, byte[] bytes)
    {
        long revision = await h.Revision();
        using var staged = await h.Send("POST", "/api/v1/imports/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, revision);
        Assert.Equal(HttpStatusCode.OK, staged.StatusCode); var stage = await h.Json(staged); Assert.Empty(stage["blockingCodes"]!.AsArray());
        bool native = S(stage, "format").StartsWith("RackClickInventory", StringComparison.Ordinal);
        var customers = new JsonArray(); var assignments = new JsonArray(); int i = 0;
        foreach (var source in stage["sources"]!.AsArray())
        {
            string key = "destination-" + i++;
            customers.Add(new JsonObject { ["key"] = key, ["name"] = "Homonym Ω" });
            var assignment = new JsonObject { ["sourceKey"] = source!["sourceKey"]!.DeepClone(), ["customerKey"] = key };
            if (!native) { assignment["site"] = "Site"; assignment["building"] = "Building"; assignment["room"] = "Room"; assignment["rackName"] = "Rack"; }
            assignments.Add(assignment);
        }
        var mapping = new JsonObject { ["customers"] = customers, ["assignments"] = assignments };
        using var preview = await h.Send("POST", "/api/v1/imports/" + S(stage, "stageId") + "/preview", new { mapping }, revision);
        Assert.True(preview.StatusCode == HttpStatusCode.OK, await preview.Content.ReadAsStringAsync(Ct)); var receipt = await h.Json(preview);
        // The persisted document is the identity authority, not a reconstruction or converter.
        await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var q = new NpgsqlCommand("SELECT result_json->'document' FROM operation WHERE request_id=@r", db);
        q.Parameters.AddWithValue("r", Guid.Parse(S(receipt, "planId")));
        var plan = JsonNode.Parse((await q.ExecuteScalarAsync(Ct))!.ToString()!)!.AsObject();
        Assert.True(JsonNode.DeepEquals(receipt["identityMap"], plan["identityMap"]));
        plan["planSha256"] = receipt["planSha256"]!.DeepClone(); return new(stage, plan, revision);
    }
    private static async Task<JsonObject> StageOnly(Harness h, byte[] bytes)
    {
        using var r = await h.Send("POST", "/api/v1/imports/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, await h.Revision());
        Assert.Equal(HttpStatusCode.OK, r.StatusCode); var stage = await h.Json(r); Assert.Equal(Hash(bytes), S(stage, "originalSha256")); return stage;
    }
    private static async Task<ReaderSession> Reader(Harness h, string customer)
    {
        var user = await h.Lab.AddUser("p04-scoped-reader"); Guid group = Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO user_group(id,systemhaus_id,name) VALUES(@g,@h,'P04 scoped reader'); INSERT INTO user_group_member(systemhaus_id,user_id,group_id) VALUES(@h,@u,@g)", ("g", group), ("h", h.Lab.House), ("u", user.Id));
        foreach (string capability in new[] { "inventory.read", "reports.export" })
            await h.Lab.Execute("INSERT INTO permission_grant(id,systemhaus_id,user_group_id,capability,customer_id) VALUES(@id,@h,@g,@cap,@customer)", ("id", Guid.NewGuid()), ("h", h.Lab.House), ("g", group), ("cap", capability), ("customer", Guid.Parse(customer)));
        using var login = await h.Send("POST", "/api/v1/auth/login", new { username = "p04-scoped-reader", password = AccountLab.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return new(user.Id, login.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("RackClick.Session=", StringComparison.Ordinal)).Split(';')[0], S(await h.Json(login), "csrf"));
    }
    private static Task<HttpResponseMessage> SendAs(Harness h, ReaderSession user, string method, string route, object? body = null, long? revision = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), route);
        request.Headers.Add("Cookie", user.Cookie); request.Headers.Add("Origin", Harness.Origin); request.Headers.Add("X-RackClick-CSRF", user.Csrf);
        request.Headers.Add("X-RackClick-Actor", user.Id.ToString()); request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        if (revision.HasValue) request.Headers.TryAddWithoutValidation("If-Match", "\"" + revision.Value + "\"");
        if (body is not null) request.Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return h.Client.SendAsync(request, Ct);
    }
    private static Task<HttpResponseMessage> Commit(Harness h, Draft draft, Guid request) =>
        h.Send("POST", "/api/v1/imports/" + S(draft.Plan, "planId") + "/commit", new { planSha256 = S(draft.Plan, "planSha256"), originalSha256 = S(draft.Stage, "originalSha256"), confirmation = "IMPORT NEW CUSTOMERS" }, draft.Revision, request);
    private static async Task<Draft> Import(Harness h, byte[] bytes)
    { var draft = await Prepare(h, bytes); using var r = await Commit(h, draft, Guid.NewGuid()); Assert.True(r.StatusCode == HttpStatusCode.OK, await r.Content.ReadAsStringAsync(Ct)); return draft; }
    private static string Remapped(JsonObject plan, string kind, string customer, string original) => S(plan["identityMap"]!.AsArray().Single(n => S(n!, "kind") == kind && S(n!, "sourceKey") == "nativecustomer:" + customer && S(n!, "sourceId") == original)!, "targetId");
    private static async Task Original(Harness h, JsonObject stage, byte[] bytes)
    { using var r = await h.Send("GET", "/api/v1/imports/" + S(stage, "stageId") + "/original"); Assert.Equal(HttpStatusCode.OK, r.StatusCode); Assert.Equal(bytes, await r.Content.ReadAsByteArrayAsync(Ct)); Assert.Equal(Hash(bytes), S(stage, "originalSha256")); }
    private static async Task<string> State(Harness h)
    {
        var rows = new List<string>(); await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach (string table in new[] { "systemhaus", "customer", "inventory_site", "inventory_building", "inventory_room", "inventory_rack", "inventory_device", "inventory_port_group", "inventory_port", "inventory_connection", "inventory_connection_endpoint", "operation", "audit_event", "audit_context", "audit_context_object" })
        { await using var q = new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM " + table + " t", db); rows.Add(table + ":" + await q.ExecuteScalarAsync(Ct)); }
        return Hash(string.Join("\n", rows));
    }
    private static void AssertRepeatedNumbersAndLiteralUuids(JsonObject document, string sourceLiteral)
    {
        var inventories = document["customers"] is JsonArray customers ? customers.Select(c => c!["inventory"]!) : new[] { document["inventory"]! };
        bool foundLiteral = false;
        foreach (var inventory in inventories)
        {
            foreach (var device in inventory["devices"]!.AsArray())
            {
                var ports = inventory["ports"]!.AsArray().Where(p => S(p!, "deviceId") == S(device!, "id")).ToArray();
                Assert.Equal(2, ports.Length); Assert.All(ports, p => Assert.Equal(1, p!["gn"]!.GetValue<int>()));
                Assert.Equal(2, ports.Select(p => S(p!, "groupId")).Distinct().Count());
            }
            foundLiteral |= inventory["devices"]!.AsArray().Any(d => S(d!["properties"]!, "literalUuid") == sourceLiteral);
        }
        Assert.True(foundLiteral, "An arbitrary UUID-looking extension value must remain the original literal.");
    }

    private static JsonObject Extension(string literal) => new()
    {
        ["literalUuid"] = literal, ["unknownNull"] = null,
        ["unknownNested"] = new JsonObject { ["id"] = literal, ["ordered"] = new JsonArray("second", "first", "third"),
            ["nested"] = new JsonObject { ["known"] = "original", ["sibling"] = new JsonArray(3, 1, 2), ["text"] = "Ω <&> keep literal" } }
    };
    private static JsonObject NativeFixture(bool topology)
    {
        var customers = new JsonArray();
        for (int c = 0; c < 2; c++)
        {
            string customer = Guid.NewGuid().ToString(), site = Guid.NewGuid().ToString(), building = Guid.NewGuid().ToString(), room = Guid.NewGuid().ToString(), rack = Guid.NewGuid().ToString(),
                device = Guid.NewGuid().ToString(), groupA = Guid.NewGuid().ToString(), groupB = Guid.NewGuid().ToString(), portA = Guid.NewGuid().ToString(), portB = Guid.NewGuid().ToString();
            var properties = Extension(portA);
            if (topology) properties[Topology] = new JsonObject { ["version"] = 1, ["nodes"] = new JsonArray(new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["kind"] = "data", ["name"] = "Manual pass Ω <&>", ["source"] = "manual", ["ports"] = new JsonArray(portB, portA) }) };
            JsonObject Group(string id, int order) => new() { ["id"] = id, ["deviceId"] = device, ["type"] = "rj45", ["name"] = "Group " + order, ["prefix"] = "G" + order + "-", ["sortOrder"] = order };
            JsonObject Port(string id, string group, int order) => new() { ["id"] = id, ["deviceId"] = device, ["groupId"] = group, ["type"] = order == 0 ? "rj45_poe" : "rj45", ["gn"] = 1, ["sortOrder"] = order,
                ["label"] = "Port Ω <&> " + order, ["status"] = order == 0 ? "free" : "reserved", ["poe"] = order == 0, ["watts"] = order == 0 ? 6.5 : null, ["color"] = "#A1B2C3", ["face"] = order == 0 ? "front" : "rear", ["powerRole"] = "unspecified", ["properties"] = Extension(portA) };
            var inventory = new JsonObject {
                ["sites"] = new JsonArray(new JsonObject { ["id"] = site, ["name"] = "Site Ω <&>", ["properties"] = Extension(portA) }),
                ["buildings"] = new JsonArray(new JsonObject { ["id"] = building, ["siteId"] = site, ["name"] = "Building Ω", ["properties"] = Extension(portA) }),
                ["rooms"] = new JsonArray(new JsonObject { ["id"] = room, ["buildingId"] = building, ["name"] = "Room Ω", ["properties"] = Extension(portA) }),
                ["racks"] = new JsonArray(new JsonObject { ["id"] = rack, ["roomId"] = room, ["name"] = "Rack Ω", ["location"] = "Aisle Ω <&>", ["sizeU"] = 24, ["hardwareProfileKey"] = null, ["properties"] = Extension(portA) }),
                ["devices"] = new JsonArray(new JsonObject { ["id"] = device, ["kind"] = "rackEquipment", ["rackId"] = rack, ["roomId"] = null, ["name"] = "Device Ω", ["sizeU"] = 1, ["sortOrder"] = 0, ["poeBudget"] = 30, ["hardwareProfileKey"] = null, ["mountParentId"] = null, ["mountSlotKey"] = null, ["properties"] = properties }),
                ["portGroups"] = new JsonArray(Group(groupA, 0), Group(groupB, 1)), ["ports"] = new JsonArray(Port(portA, groupA, 0), Port(portB, groupB, 1)),
                ["connections"] = new JsonArray(new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["fromPortId"] = portA, ["toPortId"] = portB, ["note"] = "Cable Ω <&>", ["color"] = "#123456", ["patch"] = "tested", ["createdAt"] = "2026-11-30T10:11:12.123456Z", ["properties"] = Extension(portA) }) };
            customers.Add(new JsonObject { ["id"] = customer, ["name"] = "Source homonym Ω", ["revision"] = 7 + c, ["inventory"] = inventory });
        }
        var archive = new JsonObject { ["formatVersion"] = topology ? 2 : 1, ["kind"] = "RackClickInventoryBackup", ["schemaVersion"] = topology ? 51 : 48, ["createdAt"] = "2026-12-01T10:00:00Z", ["customers"] = customers };
        if (topology) archive["features"] = new JsonArray("internalTopologyV1"); return archive;
    }
    private static JsonObject Rc9Fixture(string shape)
    {
        JsonObject Extras(string id) => new() { ["rc9OriginalId"] = "user collision " + id, ["rc9PreservedSourceFields"] = new JsonObject { ["prior"] = "user backup " + id },
            ["unknownExtension"] = new JsonObject { ["id"] = "literal-original-port-0-0-0", ["ordered"] = new JsonArray("second", "first", "third"), ["nested"] = Extension("literal-uuid") } };
        var racks = new JsonArray();
        for (int r = 0; r < (shape == "project" ? 2 : 1); r++)
        {
            var devices = new JsonArray();
            for (int d = 0; d < 2; d++)
            {
                var ports = new JsonArray();
                for (int p = 0; p < 2; p++)
                {
                    string id = $"original-port-{r}-{d}-{p}"; var port = Extras(id);
                    port["id"] = id; port["type"] = "rj45"; port["gn"] = 1; port["label"] = "Original port Ω"; port["status"] = "free";
                    port["groupId"] = "explicit-group-" + p; port["groupName"] = "Group " + p; port["groupPrefix"] = "G" + p;
                    port["rackclickFace"] = p == 0 ? "front" : "rear"; ports.Add(port);
                }
                string deviceId = $"original-device-{r}-{d}"; var device = Extras(deviceId);
                device["id"] = deviceId; device["name"] = "Original device Ω"; device["u"] = 1; device["poeBudget"] = 30; device["ports"] = ports; devices.Add(device);
            }
            string cableId = "original-cable-" + r; var cable = Extras(cableId);
            cable["id"] = cableId; cable["fd"] = $"original-device-{r}-0"; cable["td"] = $"original-device-{r}-1";
            cable["fp"] = $"original-port-{r}-0-0"; cable["tp"] = $"original-port-{r}-1-0"; cable["note"] = "Original cable Ω"; cable["patchStatus"] = "tested";
            string rackId = "original-rack-" + r; var rack = Extras(rackId);
            rack["id"] = rackId; rack["name"] = "Original rack Ω"; rack["size"] = 24; rack["location"] = "Aisle"; rack["devs"] = devices; rack["conns"] = new JsonArray(cable); racks.Add(rack);
        }
        if (shape == "project") return new JsonObject { ["version"] = "0.8", ["rootUnknown"] = "root custom", ["projectNested"] = Extension("root literal"),
            ["clientMeta"] = new JsonObject { ["client-A"] = new JsonObject { ["marker"] = "GLOBAL-CLIENT-A-SENTINEL", ["meta"] = Extension("A literal") },
                ["client-B"] = new JsonObject { ["marker"] = "GLOBAL-CLIENT-B-SENTINEL", ["meta"] = Extension("B literal") } },
            ["changeLog"] = new JsonArray(new JsonObject { ["client"] = "client-A", ["events"] = new JsonArray("second", "first") }, new JsonObject { ["client"] = "client-B", ["events"] = new JsonArray("third", "first") }),
            ["racks"] = racks, ["crossConns"] = new JsonArray() };
        var first = racks[0]!; var root = new JsonObject { ["note"] = "Standalone Ω", ["rackSize"] = 24, ["rootUnknown"] = "root custom", ["projectNested"] = Extension("root literal"), ["devs"] = first["devs"]!.DeepClone(), ["conns"] = first["conns"]!.DeepClone() };
        if (shape == "standalone") root["version"] = "0.8-rack";
        // The synthetic standalone rack ID is generated by its supported shape.
        return root;
    }
}

using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

// HTTP only for the feature under test. SQL seeds isolated fixtures and observes
// persisted state; it never implements or calls the inspection projection.
[Collection("MfaHttp")]
public sealed class InventoryImportInspectionFlowTests
{
    private const string Root = "/api/v1/imports";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NullRowsStillStageOriginalWithBlockedReceipt()
    {
        await using var h = await Harness.Create();
        Assert.Equal(17, await h.Lab.Count("SELECT current_setting('server_version_num')::int/10000"));
        long revision = await h.Revision();
        string security = Hash(await h.Security());
        var cases = new List<(string Name, byte[] Bytes)>();
        foreach (string collection in new[] { "racks", "devs", "ports", "conns", "crossConns" })
        {
            var source = Project(1);
            JsonArray rows = collection switch
            {
                "racks" => source["racks"]!.AsArray(),
                "devs" => source["racks"]![0]!["devs"]!.AsArray(),
                "ports" => source["racks"]![0]!["devs"]![0]!["ports"]!.AsArray(),
                "conns" => source["racks"]![0]!["conns"]!.AsArray(),
                _ => source["crossConns"]!.AsArray()
            };
            rows.Add((JsonNode?)null);
            cases.Add(("rc9-" + collection + "-null", Bytes(source)));
        }
        var native = NativeBackup(1);
        native["customers"]![0]!["inventory"]!["connections"]!.AsArray().Add((JsonNode?)null);
        cases.Add(("native-connection-null", Bytes(native)));
        var combined = Project(1);
        combined["racks"]!.AsArray().Add((JsonNode?)null);
        combined["racks"]!.AsArray().Add(17);
        combined["racks"]![0]!["devs"]!.AsArray().Add((JsonNode?)null);
        combined["racks"]![0]!["devs"]!.AsArray().Add(false);
        combined["racks"]![0]!["devs"]![0]!["ports"]!.AsArray().Add((JsonNode?)null);
        combined["racks"]![0]!["devs"]![0]!["ports"]!.AsArray().Add("scalar port");
        combined["racks"]![0]!["conns"]!.AsArray().Add((JsonNode?)null);
        combined["racks"]![0]!["conns"]!.AsArray().Add(23);
        combined["crossConns"]!.AsArray().Add((JsonNode?)null);
        combined["crossConns"]!.AsArray().Add(true);
        cases.Add(("combined-null-and-scalars", Bytes(combined)));
        var failures = new List<string>();
        foreach (var item in cases)
        {
            // Continue after a pre-fix failure so the RED evidence names every
            // invalid collection. No payload, cookie or exception stack is logged.
            try
            {
                using var response = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(item.Bytes) }, revision);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    failures.Add(item.Name + ": expected HTTP 200, observed HTTP " + (int)response.StatusCode);
                    continue;
                }
                var stage = await Json(response);
                Assert.Equal("inventoryImportStage", Text(stage, "kind"));
                Assert.NotEmpty(stage.GetProperty("blockingCodes").EnumerateArray());
                Assert.Equal(Hash(item.Bytes), Text(stage, "originalSha256"));
                Assert.Equal(item.Bytes.Length, stage.GetProperty("byteLength").GetInt32());
                await AssertOriginal(h, stage, item.Bytes);
            }
            catch (Exception error) { failures.Add(item.Name + ": " + error.GetType().Name); }
        }
        await AssertInventoryEmpty(h);
        Assert.Equal(revision, await h.Revision());
        Assert.Equal(security, Hash(await h.Security()));
        Assert.True(failures.Count == 0, string.Join("; ", failures));
    }

    [Fact]
    public async Task SimultaneousRc9ErrorsKeepEveryOccurrenceAndBothRepeatedCableIdsAcrossAllPages()
    {
        await using var h = await Harness.Create();
        byte[] bytes = Encoding.UTF8.GetBytes(InvalidRc9);
        long revision = await h.Revision();
        var stage = await Stage(h, bytes, revision);
        Assert.NotEmpty(stage.GetProperty("blockingCodes").EnumerateArray());
        string state = await DataState(h);
        var records = await AllPages(h, stage, "records", 2);
        Assert.Equal(22, records.Count);
        Assert.Equal(4, records.Count(r => Text(r, "collection") == "racks"));
        Assert.Equal(5, records.Count(r => Text(r, "collection") == "devs"));
        Assert.Equal(6, records.Count(r => Text(r, "collection") == "ports"));
        Assert.Equal(4, records.Count(r => Text(r, "collection") == "conns"));
        Assert.Equal(3, records.Count(r => Text(r, "collection") == "crossConns"));
        Assert.Equal(Enumerable.Range(0, 22), records.Select(r => r.GetProperty("index").GetInt32()));
        Assert.Equal(22, records.Select(r => Text(r, "path")).Distinct().Count());
        Assert.Contains(records, r => Text(r, "valueKind") == "null" && Text(r, "rawJson") == "null");
        Assert.Contains(records, r => Text(r, "valueKind") == "number" && Text(r, "rawJson") == "47");
        Assert.Contains(records, r => Text(r, "valueKind") == "string" && Text(r, "rawJson") == "\"scalar rack\"");
        Assert.Contains(records, r => Text(r, "valueKind") == "false" && Text(r, "rawJson") == "false");
        foreach (var row in records) AssertRecord(row);
        var connections = await AllPages(h, stage, "connections", 1);
        Assert.Equal(7, connections.Count);
        Assert.Equal(records.Where(IsConnection).Select(Index), connections.Select(Index));
        Assert.Equal(2, connections.Count(c => Text(c, "rawJson").Contains("\"id\":\"same-cable\"", StringComparison.Ordinal)));
        Assert.Contains(connections, c => Text(c, "rawJson").Contains("literal </script><img src=x onerror=alert(1)> & cable", StringComparison.Ordinal));
        foreach (var connection in connections)
            Assert.Equal(Text(records.Single(r => Index(r) == Index(connection)), "rawJson"), Text(connection, "rawJson"));
        Assert.Equal(state, await DataState(h));
        await AssertInventoryEmpty(h);
        await AssertOriginal(h, stage, bytes);
        await AssertAllReadsAreDeterministic(h, stage, bytes);
        using var rejected = await h.Send("POST", Root + "/" + Id(stage) + "/preview", new { mapping = Mapping(stage) }, revision);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal(state, await DataState(h));
    }

    [Fact]
    public async Task DuplicateJsonPropertiesKeepOrdinalPathsIdsAndEveryEndpointField()
    {
        await using var h = await Harness.Create();
        byte[] bytes = Encoding.UTF8.GetBytes(DuplicateProperties);
        var stage = await Stage(h, bytes, await h.Revision());
        string state = await DataState(h);
        var records = await AllPages(h, stage, "records", 1);
        Assert.Equal(8, records.Count);
        Assert.Equal(8, records.Select(r => Text(r, "path")).Distinct().Count());
        Assert.Equal(2, records.Count(r => Text(r, "collection") == "devs"));
        Assert.Equal(3, records.Count(r => Text(r, "collection") == "ports"));
        var port = records.Single(r => Text(r, "collection") == "ports" && Text(r, "valueKind") == "object");
        var ids = port.GetProperty("ids").EnumerateArray().ToArray();
        Assert.Equal(2, ids.Length);
        Assert.All(ids, i => Assert.Equal("id", Text(i, "field")));
        Assert.Equal(new[] { "\"p\"", "\"p-alias\"" }, ids.Select(i => Text(i, "rawJson")));
        Assert.Equal(2, ids.Select(i => i.GetProperty("ordinal").GetInt32()).Distinct().Count());
        var cables = await AllPages(h, stage, "connections", 1);
        Assert.Equal(2, cables.Count);
        var repeated = cables.Single(c => c.GetProperty("endpoints").GetArrayLength() == 3);
        var endpoints = repeated.GetProperty("endpoints").EnumerateArray().ToArray();
        Assert.Equal(new[] { "fp", "fp", "tp" }, endpoints.Select(e => Text(e, "field")));
        Assert.Equal(new[] { "\"p\"", "\"p-alias\"", "null" }, endpoints.Select(e => Text(e, "rawReference")));
        Assert.Equal(3, endpoints.Select(e => e.GetProperty("ordinal").GetInt32()).Distinct().Count());
        Assert.Equal(5, cables.Sum(c => c.GetProperty("endpoints").GetArrayLength()));
        foreach (var endpoint in cables.SelectMany(c => c.GetProperty("endpoints").EnumerateArray())) AssertReference(endpoint);
        await AssertOriginal(h, stage, bytes);
        await AssertInventoryEmpty(h);
        Assert.Equal(state, await DataState(h));
    }

    [Fact]
    public async Task OccupationFiltersReturnAllAmbiguousOwnersAndLinksWithoutChoosingOneCable()
    {
        await using var h = await Harness.Create();
        var stage = await Stage(h, Encoding.UTF8.GetBytes(InvalidRc9), await h.Revision());
        string state = await DataState(h);
        var occupations = await AllPages(h, stage, "occupations", 1);
        Assert.NotEmpty(occupations);
        Assert.Equal(occupations.Count, occupations.Select(o => Text(o, "referenceKey")).Distinct().Count());
        var ambiguous = occupations.Single(o => Text(o, "rawReference") == "\"dup-port\"");
        Assert.Equal(2, ambiguous.GetProperty("owners").GetInt32());
        Assert.Equal(3, ambiguous.GetProperty("uses").GetInt32());
        Assert.Contains(occupations, o => o.GetProperty("owners").GetInt32() == 0 && o.GetProperty("uses").GetInt32() == 1);
        Assert.Contains(occupations, o => o.GetProperty("uses").GetInt32() == 1 && o.GetProperty("owners").GetInt32() == 1);
        foreach (var group in occupations)
        {
            AssertReference(group);
            string key = Text(group, "referenceKey");
            var owners = await AllPages(h, stage, "records", 1, key);
            Assert.Equal(group.GetProperty("owners").GetInt32(), owners.Count);
            Assert.All(owners, owner => Assert.Equal("ports", Text(owner, "collection")));
            var cables = await AllPages(h, stage, "connections", 1, key);
            Assert.Equal(cables.Count, cables.Select(Index).Distinct().Count());
            Assert.Equal(group.GetProperty("uses").GetInt32(), cables.Sum(c => c.GetProperty("endpoints").EnumerateArray().Count(e => Text(e, "referenceKey") == key)));
        }
        Assert.Equal(state, await DataState(h));
        await AssertInventoryEmpty(h);
    }

    [Fact]
    public async Task NativeCustomerScopesKeepSameGuidSeparateAndExposeCrossCustomerDanglingReference()
    {
        await using var h = await Harness.Create();
        var source = NativeBackup(2);
        var first = source["customers"]![0]!["inventory"]!;
        var second = source["customers"]![1]!["inventory"]!;
        string shared = first["ports"]![0]!["id"]!.GetValue<string>();
        string secondOnly = second["ports"]![1]!["id"]!.GetValue<string>();
        second["ports"]![0]!["id"] = shared.ToUpperInvariant();
        second["connections"]![0]!["fromPortId"] = shared;
        first["ports"]!.AsArray().Add(first["ports"]![0]!.DeepClone());
        first["connections"]!.AsArray().Add(new JsonObject { ["id"] = Guid.NewGuid().ToString(), ["fromPortId"] = shared.ToUpperInvariant(), ["toPortId"] = secondOnly, ["note"] = "foreign customer cable <&>" });
        byte[] bytes = Bytes(source);
        var stage = await Stage(h, bytes, await h.Revision());
        Assert.NotEmpty(stage.GetProperty("blockingCodes").EnumerateArray());
        string state = await DataState(h);
        var records = await AllPages(h, stage, "records", 3);
        Assert.Equal(22, records.Count);
        Assert.Equal(2, records.Count(r => Text(r, "collection") == "customers"));
        var cables = await AllPages(h, stage, "connections", 1);
        Assert.Equal(3, cables.Count);
        var groups = await AllPages(h, stage, "occupations", 2);
        var sharedGroups = groups.Where(g => JsonSerializer.Deserialize<string>(Text(g, "rawReference"))?.Equals(shared, StringComparison.OrdinalIgnoreCase) == true).ToArray();
        Assert.Equal(2, sharedGroups.Length);
        Assert.Equal(2, sharedGroups.Select(g => Text(g, "sourceKey")).Distinct().Count());
        Assert.Equal(2, sharedGroups.Select(g => Text(g, "referenceKey")).Distinct().Count());
        Assert.Equal(new[] { 1, 2 }, sharedGroups.Select(g => g.GetProperty("owners").GetInt32()).Order());
        var cross = cables.Single(c => Text(c, "rawJson").Contains("foreign customer cable", StringComparison.Ordinal));
        var dangling = cross.GetProperty("endpoints").EnumerateArray().Single(e => Text(e, "field") == "toPortId");
        Assert.Equal(0, dangling.GetProperty("owners").GetInt32());
        Assert.Empty(await AllPages(h, stage, "records", 1, Text(dangling, "referenceKey")));
        foreach (var group in sharedGroups)
            Assert.Equal(group.GetProperty("owners").GetInt32(), (await AllPages(h, stage, "records", 1, Text(group, "referenceKey"))).Count);
        await AssertOriginal(h, stage, bytes);
        await AssertInventoryEmpty(h);
        Assert.Equal(state, await DataState(h));
    }

    [Fact]
    public async Task Rc9CrossRackCableAndUnusedPortsRemainNavigableDespiteAmbiguousGroups()
    {
        await using var h = await Harness.Create();
        var source = Project(2);
        source["racks"]![0]!["devs"]![0]!["ports"]![1]!["gn"] = 1;
        source["crossConns"]!.AsArray().Add(new JsonObject { ["id"] = "cross-rack", ["fp"] = "port-0-0-0", ["tp"] = "port-1-1-0", ["note"] = "cross cable </script> & literal" });
        var stage = await Stage(h, Bytes(source), await h.Revision());
        Assert.NotEmpty(stage.GetProperty("blockingCodes").EnumerateArray());
        string state = await DataState(h);
        var cables = await AllPages(h, stage, "connections", 1);
        Assert.Equal(3, cables.Count);
        var cross = cables.Single(c => Text(c, "collection") == "crossConns");
        Assert.Equal(2, cross.GetProperty("endpoints").GetArrayLength());
        foreach (var endpoint in cross.GetProperty("endpoints").EnumerateArray())
        {
            Assert.Equal(1, endpoint.GetProperty("owners").GetInt32());
            Assert.Equal(2, endpoint.GetProperty("uses").GetInt32());
            var related = await AllPages(h, stage, "connections", 1, Text(endpoint, "referenceKey"));
            Assert.Equal(2, related.Count);
            Assert.Contains(related, c => Index(c) == Index(cross));
        }
        var groups = await AllPages(h, stage, "occupations", 2);
        Assert.Equal(8, groups.Count);
        Assert.Equal(4, groups.Count(g => g.GetProperty("uses").GetInt32() == 0 && g.GetProperty("owners").GetInt32() == 1));
        await AssertInventoryEmpty(h);
        Assert.Equal(state, await DataState(h));
    }

    [Fact]
    public async Task SyntaxErrorsAndNonUtf8BytesHaveFiniteDiagnosticsAndExactOriginalDownload()
    {
        await using var h = await Harness.Create();
        long revision = await h.Revision();
        byte[][] sources = [Encoding.UTF8.GetBytes("{\"version\":\"0.8\",\"racks\":[\r\n{"), [0xff, 0xfe, 0xc3, 0x28, 0], Encoding.UTF8.GetBytes("SELECT pg_sleep(60); DROP TABLE customer;"), Encoding.UTF8.GetBytes("{\"version\":\"99.0\",\"racks\":[],\"crossConns\":[]}")];
        for (int sourceIndex = 0; sourceIndex < sources.Length; sourceIndex++)
        {
            byte[] bytes = sources[sourceIndex];
            bool validJson = sourceIndex == sources.Length - 1;
            var stage = await Stage(h, bytes, revision);
            Assert.NotEmpty(stage.GetProperty("blockingCodes").EnumerateArray());
            string state = await DataState(h);
            foreach (string view in Views)
            {
                var result = await Inspection(h, stage, view, 0, 1);
                var parse = result.GetProperty("parse");
                Assert.Equal(validJson, parse.GetProperty("validJson").GetBoolean());
                if (validJson) Assert.Equal(JsonValueKind.Null, parse.GetProperty("code").ValueKind);
                else Assert.Equal("import_inspection_json_invalid", Text(parse, "code"));
                foreach (string field in new[] { "lineNumber", "bytePositionInLine" })
                {
                    var position = parse.GetProperty(field);
                    Assert.True(position.ValueKind == JsonValueKind.Null || position.TryGetInt64(out long value) && value >= 0);
                }
                Assert.Equal(0, result.GetProperty("total").GetInt32());
                Assert.Empty(result.GetProperty("items").EnumerateArray());
                string text = result.GetRawText();
                Assert.DoesNotContain("StackTrace", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("System.Text.Json", text, StringComparison.Ordinal);
                Assert.DoesNotContain("contentBase64", text, StringComparison.OrdinalIgnoreCase);
            }
            await AssertOriginal(h, stage, bytes);
            using var preview = await h.Send("POST", Root + "/" + Id(stage) + "/preview", new { mapping = Mapping(stage) }, revision);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, preview.StatusCode);
            Assert.Equal(state, await DataState(h));
        }
        await AssertInventoryEmpty(h);
        Assert.Equal(revision, await h.Revision());
    }

    [Fact]
    public async Task InspectionQueryIsClosedAndPaginationLimitsAreOneThroughFifty()
    {
        await using var h = await Harness.Create();
        var stage = await Stage(h, Bytes(Project(1)), await h.Revision());
        string state = await DataState(h);
        foreach (int limit in new[] { 1, 25, 50 }) await AllPages(h, stage, "records", limit);
        using (var defaults = await h.Send("GET", InspectionPath(stage)))
        {
            Assert.Equal(HttpStatusCode.OK, defaults.StatusCode);
            var page = await Json(defaults);
            Assert.Equal("records", Text(page, "view"));
            Assert.Equal(0, page.GetProperty("offset").GetInt32());
            Assert.Equal(25, page.GetProperty("limit").GetInt32());
        }
        var end = await Inspection(h, stage, "records", int.MaxValue, 50);
        Assert.Empty(end.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, end.GetProperty("nextOffset").ValueKind);
        string[] invalid = ["view=unknown", "view=Records", "limit=0", "limit=51", "limit=-1", "limit=1.5", "limit=NaN", "limit=", "offset=-1", "offset=1.5", "offset=2147483648", "reference=bad", "reference=" + new string('A', 64), "view=occupations&reference=" + new string('a', 64), "unknown=1", "view=records&view=connections", "offset=0&offset=1", "limit=1&limit=2", "reference=" + new string('a', 64) + "&reference=" + new string('b', 64)];
        foreach (string query in invalid)
        {
            using var response = await h.Send("GET", InspectionPath(stage) + "?" + query);
            Assert.True(response.StatusCode == HttpStatusCode.UnprocessableEntity, "Closed query: " + query + " => " + (int)response.StatusCode);
            var error = await Json(response);
            Assert.False(string.IsNullOrWhiteSpace(Text(error, "error")));
        }
        await Inspection(h, stage, "records", 0, 1, "");
        Assert.Empty(await AllPages(h, stage, "records", 1, new string('0', 64)));
        Assert.Equal(state, await DataState(h));
    }

    private static async Task AssertAllReadsAreDeterministic(Harness h, JsonElement stage, byte[] bytes)
    {
        string state = await DataState(h);
        string security = Hash(await h.Security());
        long revision = await h.Revision();
        foreach (string view in Views)
        {
            var first = await Inspection(h, stage, view, 0, 50);
            var repeat = await Inspection(h, stage, view, 0, 50);
            Assert.Equal(first.GetRawText(), repeat.GetRawText());
            Assert.Equal("inventoryImportInspection", Text(first, "kind"));
            Assert.Equal(1, first.GetProperty("inspectionVersion").GetInt32());
            Assert.Equal("notApplied", Text(first, "normalization"));
            Assert.True(first.GetProperty("parse").GetProperty("validJson").GetBoolean());
            Assert.Equal(JsonValueKind.Null, first.GetProperty("parse").GetProperty("code").ValueKind);
            Assert.DoesNotContain("base64", first.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
        await AssertOriginal(h, stage, bytes);
        Assert.Equal(state, await DataState(h));
        Assert.Equal(security, Hash(await h.Security()));
        Assert.Equal(revision, await h.Revision());
        Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM operation WHERE result_json->>'kind' IN ('inventoryImportPlan','inventoryImport')"));
    }

    [Fact]
    public async Task EveryInspectionViewRechecksAllFiveCurrentGlobalCapabilities()
    {
        await using var h = await Harness.Create();
        var stage = await Stage(h, Bytes(Project(1)), await h.Revision());
        Guid scope = Guid.NewGuid();
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name) VALUES(@id,@house,'P02 isolated scope')", ("id", scope), ("house", h.Lab.House));
        foreach (string capability in new[] { "systemhaus.manage", "security.manage", "customer.create", "inventory.edit", "reports.export" })
        {
            Assert.True(await h.Lab.Execute("UPDATE permission_grant SET customer_id=@customer WHERE capability=@cap AND customer_group_id IS NULL", ("customer", scope), ("cap", capability)) > 0);
            string state = await DataState(h);
            string security = Hash(await h.Security());
            foreach (string view in Views)
            {
                using var denied = await h.Send("GET", InspectionPath(stage) + "?view=" + view);
                Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
                Assert.DoesNotContain(Text(stage, "originalSha256"), await denied.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
            }
            Assert.Equal(state, await DataState(h));
            Assert.Equal(security, Hash(await h.Security()));
            await h.Lab.Execute("UPDATE permission_grant SET customer_id=NULL WHERE capability=@cap", ("cap", capability));
        }
        await Inspection(h, stage, "records", 0, 1);
    }

    [Fact]
    public async Task OtherActorForeignInstallationAndUnknownStageRevealNoInspection()
    {
        await using var h = await Harness.Create();
        var stage = await Stage(h, Bytes(Project(1)), await h.Revision());
        var other = await h.Lab.AddUser("p02.other.administrator");
        await h.Lab.Execute("INSERT INTO user_group_member(systemhaus_id,user_id,group_id) SELECT systemhaus_id,@other,group_id FROM user_group_member WHERE user_id=@admin", ("other", other.Id), ("admin", h.Lab.Admin.Id));
        using var login = await h.Send("POST", "/api/v1/auth/login", new { username = other.UserName, password = MfaAccountManagementTests.Laboratory.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        string cookie = login.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("RackClick.Session=", StringComparison.Ordinal)).Split(';')[0];
        // A deployment permits one Systemhaus. A foreign original therefore
        // belongs to a second independent WAF/database, never an illegal second
        // Systemhaus inserted into the first installation's database.
        await using var foreign = await Harness.Create();
        Assert.NotEqual(h.Lab.House, foreign.Lab.House);
        var foreignStage = await Stage(foreign, Bytes(Project(1)), await foreign.Revision());
        string state = await DataState(h);
        string foreignState = await DataState(foreign);
        string security = Hash(await h.Security());
        foreach (string view in Views)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, InspectionPath(stage) + "?view=" + view);
            request.Headers.Add("Cookie", cookie);
            using var otherActor = await h.Client.SendAsync(request, Ct);
            Assert.Equal(HttpStatusCode.NotFound, otherActor.StatusCode);
            foreach (Guid hidden in new[] { Guid.Parse(Id(foreignStage)), Guid.NewGuid() })
            {
                using var denied = await h.Send("GET", Root + "/" + hidden + "/inspection?view=" + view);
                Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
                Assert.DoesNotContain(Text(stage, "originalSha256"), await denied.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
            }
        }
        Assert.Equal(state, await DataState(h));
        Assert.Equal(foreignState, await DataState(foreign));
        Assert.Equal(security, Hash(await h.Security()));
    }

    [Fact]
    public async Task ExistingPlanCannotCommitAfterRealInventoryLoadEvenWhenInspectionStillReadsOriginal()
    {
        await using var h = await Harness.Create();
        long revision = await h.Revision();
        byte[] bytes = Bytes(Project(1));
        var stage = await Stage(h, bytes, revision);
        var plan = await Preview(h, stage, revision);
        using (var demo = await h.Send("POST", "/demo50", new { confirmation = "LOAD DEMO50" }, revision)) Assert.Equal(HttpStatusCode.OK, demo.StatusCode);
        long current = await h.Revision();
        Assert.Equal(revision + 1, current);
        string state = await DataState(h);
        string security = Hash(await h.Security());
        await Inspection(h, stage, "records", 0, 1);
        await AssertOriginal(h, stage, bytes);
        foreach (long expected in new[] { revision, current })
        {
            using var conflict = await Commit(h, plan, expected);
            Assert.Equal(HttpStatusCode.PreconditionFailed, conflict.StatusCode);
            Assert.Equal(state, await DataState(h));
        }
        await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='reports.export'");
        string revokedState = await DataState(h);
        using (var forbidden = await Commit(h, plan, current)) Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        using (var deniedRead = await h.Send("GET", InspectionPath(stage))) Assert.Equal(HttpStatusCode.Forbidden, deniedRead.StatusCode);
        Assert.Equal(revokedState, await DataState(h));
        Assert.NotEqual(security, Hash(await h.Security()));
        Assert.Equal(current, await h.Lab.Count("SELECT revision FROM systemhaus WHERE id=@house", ("house", h.Lab.House)));
    }

    [Fact]
    public async Task CorrectedSourceUsesNewStageAndCommitsAllCustomersWhilePriorInvalidOriginalRemainsExact()
    {
        await using var h = await Harness.Create();
        long revision = await h.Revision();
        var invalid = Project(2);
        invalid["racks"]![0]!["conns"]!.AsArray().Add(invalid["racks"]![0]!["conns"]![0]!.DeepClone());
        byte[] originalBytes = [0xef, 0xbb, 0xbf, .. Encoding.UTF8.GetBytes(" \r\n" + invalid.ToJsonString() + "\r\n")];
        var original = await Stage(h, originalBytes, revision);
        Assert.NotEmpty(original.GetProperty("blockingCodes").EnumerateArray());
        await AllPages(h, original, "connections", 1);
        using (var rejected = await h.Send("POST", Root + "/" + Id(original) + "/preview", new { mapping = Mapping(original) }, revision)) Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        byte[] correctedBytes = Bytes(Project(2));
        var corrected = await Stage(h, correctedBytes, revision);
        Assert.NotEqual(Id(original), Id(corrected));
        Assert.NotEqual(Text(original, "originalSha256"), Text(corrected, "originalSha256"));
        Assert.Empty(corrected.GetProperty("blockingCodes").EnumerateArray());
        var plan = await Preview(h, corrected, revision);
        Assert.Equal(2, plan.GetProperty("counts").GetProperty("customers").GetInt32());
        string security = Hash(await h.Security());
        using var commit = await Commit(h, plan, revision);
        Assert.Equal(HttpStatusCode.OK, commit.StatusCode);
        var receipt = await Json(commit);
        Assert.Equal("inventoryImport", Text(receipt, "kind"));
        Assert.Equal(Text(corrected, "originalSha256"), Text(receipt, "originalSha256"));
        Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM customer"));
        Assert.Equal(2, await h.Lab.Count("SELECT count(*) FROM inventory_connection"));
        Assert.Equal(8, await h.Lab.Count("SELECT count(*) FROM inventory_port"));
        Assert.Equal(2, await h.Lab.Count("SELECT count(DISTINCT customer_id) FROM inventory_connection"));
        Assert.Equal(revision + 1, await h.Revision());
        Assert.Equal(security, Hash(await h.Security()));
        await AssertOriginal(h, original, originalBytes);
        await AssertOriginal(h, corrected, correctedBytes);
        var stillPending = await Inspection(h, original, "connections", 0, 50);
        Assert.Equal("notApplied", Text(stillPending, "normalization"));
        Assert.Equal(3, stillPending.GetProperty("total").GetInt32());
        Assert.Equal(1, await h.Lab.Count("SELECT count(*) FROM operation WHERE result_json->>'kind'='inventoryImport'"));
    }

    [Fact]
    public async Task OpenApiPublishesVersionedInspectionShapeClosedParametersAndOriginalHash()
    {
        await using var h = await Harness.Create();
        using var response = await h.Send("GET", "/api/v1/openapi.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await Json(response);
        var get = document.GetProperty("paths").GetProperty("/api/v1/imports/{stageId}/inspection").GetProperty("get");
        var parameters = get.GetProperty("parameters").EnumerateArray().Where(p => Text(p, "in") == "query").ToDictionary(p => Text(p, "name"));
        Assert.Equal(new[] { "limit", "offset", "reference", "view" }, parameters.Keys.Order());
        Assert.Equal(new[] { "records", "connections", "occupations" }.Order(), parameters["view"].GetProperty("schema").GetProperty("enum").EnumerateArray().Select(e => e.GetString()).Order());
        Assert.Equal(0, parameters["offset"].GetProperty("schema").GetProperty("minimum").GetInt32());
        Assert.Equal(1, parameters["limit"].GetProperty("schema").GetProperty("minimum").GetInt32());
        Assert.Equal(50, parameters["limit"].GetProperty("schema").GetProperty("maximum").GetInt32());
        var schema = get.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema");
        if (schema.TryGetProperty("$ref", out var reference)) schema = document.GetProperty("components").GetProperty("schemas").GetProperty(reference.GetString()!.Split('/').Last());
        var required = schema.GetProperty("required").EnumerateArray().Select(e => e.GetString()).ToHashSet();
        foreach (string field in new[] { "kind", "inspectionVersion", "stageId", "originalSha256", "byteLength", "normalization", "view", "offset", "limit", "total", "nextOffset", "parse", "recordsComplete", "rawTextLimit", "counts", "items" })
        {
            Assert.Contains(field, required);
            Assert.True(schema.GetProperty("properties").TryGetProperty(field, out _), "Missing inspection schema property " + field);
        }
        Assert.DoesNotContain("base64", schema.GetRawText(), StringComparison.OrdinalIgnoreCase);
        var stage = await Stage(h, Bytes(Project(1)), await h.Revision());
        var page = await Inspection(h, stage, "records", 0, 1);
        Assert.Equal(Text(stage, "originalSha256"), Text(page, "originalSha256"));
        Assert.Equal(1, page.GetProperty("inspectionVersion").GetInt32());
    }

    [Fact]
    public async Task RawTextAndRecordBudgetsSignalTruncationWhileFullOriginalRemainsDownloadable()
    {
        await using var h = await Harness.Create();
        long revision = await h.Revision();
        string longId = new('x', 9000);
        var source = Project(1);
        source["racks"]![0]!["devs"]![0]!["ports"]![0]!["id"] = longId;
        source["racks"]![0]!["conns"]![0]!["fp"] = longId;
        source["racks"]![0]!["conns"]![0]!["note"] = new string('y', 9000);
        byte[] bytes = Bytes(source);
        var stage = await Stage(h, bytes, revision);
        string initialState = await DataState(h);
        var records = await AllPages(h, stage, "records", 50);
        var port = records.Single(r => Text(r, "collection") == "ports" && r.GetProperty("ids").EnumerateArray().Any(i => i.GetProperty("rawLength").GetInt32() > 8192));
        Assert.True(port.GetProperty("rawTruncated").GetBoolean());
        Assert.True(Text(port, "rawJson").Length <= 8192);
        var id = port.GetProperty("ids")[0];
        Assert.True(id.GetProperty("rawTruncated").GetBoolean());
        Assert.Equal(9002, id.GetProperty("rawLength").GetInt32());
        Assert.True(Text(id, "rawJson").Length <= 8192);
        var cables = await AllPages(h, stage, "connections", 50);
        var endpoint = cables.Single().GetProperty("endpoints").EnumerateArray().Single(e => Text(e, "field") == "fp");
        Assert.True(endpoint.GetProperty("referenceTruncated").GetBoolean());
        Assert.True(Text(endpoint, "rawReference").Length <= 8192);
        Assert.Equal(1, endpoint.GetProperty("owners").GetInt32());
        Assert.Single(await AllPages(h, stage, "records", 1, Text(endpoint, "referenceKey")));
        await AssertOriginal(h, stage, bytes);
        Assert.Equal(initialState, await DataState(h));
        byte[] many = Encoding.UTF8.GetBytes("{\"version\":\"0.8\",\"racks\":[" + string.Join(',', Enumerable.Repeat("null", 100001)) + "],\"crossConns\":[]}");
        var budgetStage = await Stage(h, many, revision);
        string state = await DataState(h);
        var page = await Inspection(h, budgetStage, "records", 0, 1);
        Assert.True(page.GetProperty("parse").GetProperty("validJson").GetBoolean());
        Assert.False(page.GetProperty("recordsComplete").GetBoolean());
        Assert.Equal("import_inspection_record_limit", Text(page.GetProperty("parse"), "code"));
        Assert.Equal(100000, page.GetProperty("counts").GetProperty("records").GetInt32());
        await AssertOriginal(h, budgetStage, many);
        using var blocked = await h.Send("POST", Root + "/" + Id(budgetStage) + "/preview", new { mapping = Mapping(budgetStage) }, revision);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Equal(state, await DataState(h));
        await AssertInventoryEmpty(h);
    }

    [Fact]
    public async Task DuplicateNativeCustomerIdentitiesRemainInspectableAndRecoverableWithoutFlattening()
    {
        await using var h = await Harness.Create();
        var source = NativeBackup(2);
        source["customers"]![1]!["id"] = source["customers"]![0]!["id"]!.DeepClone();
        byte[] bytes = Bytes(source);
        long revision = await h.Revision();
        string security = Hash(await h.Security());
        Guid request = Guid.NewGuid();
        var body = new { contentBase64 = Convert.ToBase64String(bytes) };
        using var response = await h.Send("POST", Root + "/stage", body, revision, request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stage = await Json(response);
        Assert.Equal("inventoryImportStage", Text(stage, "kind"));
        Assert.NotEmpty(stage.GetProperty("blockingCodes").EnumerateArray());
        var keys = stage.GetProperty("sources").EnumerateArray().Select(s => Text(s, "sourceKey")).ToArray();
        Assert.Equal(2, keys.Length);
        Assert.Equal(2, keys.Distinct(StringComparer.Ordinal).Count());
        string state = await DataState(h);
        await AssertOriginal(h, stage, bytes);
        using (var replay = await h.Send("POST", Root + "/stage", body, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            var repeated = await Json(replay);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(stage.GetRawText()), JsonNode.Parse(repeated.GetRawText())));
            Assert.Equal(keys, repeated.GetProperty("sources").EnumerateArray().Select(s => Text(s, "sourceKey")));
        }
        using (var status = await h.Send("GET", Root + "/operations/" + request))
        {
            Assert.Equal(HttpStatusCode.OK, status.StatusCode);
            var operation = (await Json(status)).GetProperty("operation");
            Assert.Equal("inventoryImportStage", Text(operation, "kind"));
            Assert.Equal(keys, operation.GetProperty("sources").EnumerateArray().Select(s => Text(s, "sourceKey")));
            Assert.Equal(Hash(bytes), Text(operation, "originalSha256"));
        }
        var records = await AllPages(h, stage, "records", 2);
        Assert.Equal(20, records.Count);
        var customers = records.Where(r => Text(r, "collection") == "customers").ToArray();
        Assert.Equal(2, customers.Length);
        Assert.Equal(2, customers.Select(c => Text(c, "sourceKey")).Distinct().Count());
        var groups = await AllPages(h, stage, "occupations", 1);
        Assert.Equal(4, groups.Count);
        Assert.Equal(2, groups.Select(g => Text(g, "sourceKey")).Distinct().Count());
        foreach (var group in groups)
        {
            Assert.Equal(1, group.GetProperty("owners").GetInt32());
            var owners = await AllPages(h, stage, "records", 1, Text(group, "referenceKey"));
            Assert.Single(owners);
            Assert.Equal(Text(group, "sourceKey"), Text(owners[0], "sourceKey"));
        }
        using var rejected = await h.Send("POST", Root + "/" + Id(stage) + "/preview", new { mapping = Mapping(stage) }, revision);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal(state, await DataState(h));
        Assert.Equal(security, Hash(await h.Security()));
        Assert.Equal(revision, await h.Revision());
        await AssertInventoryEmpty(h);
    }

    [Fact]
    public async Task HistoricalP01DuplicateSourceKeysAreProjectedSafelyWithoutRewritingTheStoredStage()
    {
        await using var h = await Harness.Create();
        var source = NativeBackup(2);
        source["customers"]![1]!["id"] = source["customers"]![0]!["id"]!.DeepClone();
        byte[] bytes = Bytes(source);
        long revision = await h.Revision();
        string security = Hash(await h.Security());
        Guid request = Guid.NewGuid();
        var body = new { contentBase64 = Convert.ToBase64String(bytes) };
        using var created = await h.Send("POST", Root + "/stage", body, revision, request);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var originalReceipt = await Json(created);
        Assert.NotEmpty(originalReceipt.GetProperty("blockingCodes").EnumerateArray());
        Assert.Equal(2, originalReceipt.GetProperty("sources").GetArrayLength());
        // Synthetic historical envelope, prepared by the fixture owner. This
        // reproduces the P01 receipt defect on this new lab only; it does not
        // read or alter an installed QA database, VM or real historic original.
        Assert.Equal(1, await h.Lab.Execute("UPDATE operation SET result_json=jsonb_set(result_json,'{receipt,sources,1,sourceKey}',result_json#>'{receipt,sources,0,sourceKey}') WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@stage", ("house", h.Lab.House), ("actor", h.Lab.Admin.Id), ("stage", request)));
        string stored = await StoredStageDigest(h, request);
        string state = await DataState(h);
        JsonElement projected;
        using (var read = await h.Send("GET", Root + "/operations/" + request))
        {
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            projected = (await Json(read)).GetProperty("operation");
            Assert.Equal("inventoryImportStage", Text(projected, "kind"));
            var keys = projected.GetProperty("sources").EnumerateArray().Select(s => Text(s, "sourceKey")).ToArray();
            Assert.Equal(2, keys.Length);
            Assert.Equal(2, keys.Distinct(StringComparer.Ordinal).Count());
            Assert.NotEmpty(projected.GetProperty("blockingCodes").EnumerateArray());
        }
        Assert.Equal(request.ToString(), Id(projected));
        Assert.Equal(request.ToString(), Text(projected, "requestId"));
        Assert.Equal(Text(originalReceipt, "operationId"), Text(projected, "operationId"));
        Assert.Equal(Hash(bytes), Text(projected, "originalSha256"));
        using (var replay = await h.Send("POST", Root + "/stage", body, revision, request))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            var repeated = await Json(replay);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(projected.GetRawText()), JsonNode.Parse(repeated.GetRawText())));
        }
        await AssertOriginal(h, projected, bytes);
        var records = await AllPages(h, projected, "records", 2);
        Assert.Equal(2, records.Count(r => Text(r, "collection") == "customers"));
        using var blocked = await h.Send("POST", Root + "/" + Id(projected) + "/preview", new { mapping = Mapping(projected) }, revision);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Equal(stored, await StoredStageDigest(h, request));
        Assert.Equal(state, await DataState(h));
        Assert.Equal(security, Hash(await h.Security()));
        Assert.Equal(revision, await h.Revision());
        await AssertInventoryEmpty(h);
    }

    private static async Task<string> StoredStageDigest(Harness h, Guid request)
    {
        await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        await using var command = new NpgsqlCommand("SELECT jsonb_build_array(request_hash,result_json)::text FROM operation WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@stage", db);
        command.Parameters.AddWithValue("house", h.Lab.House);
        command.Parameters.AddWithValue("actor", h.Lab.Admin.Id);
        command.Parameters.AddWithValue("stage", request);
        return Hash((string)(await command.ExecuteScalarAsync(Ct))!);
    }

    private static readonly string[] Views = ["records", "connections", "occupations"];
    private static string InspectionPath(JsonElement stage) => Root + "/" + Id(stage) + "/inspection";
    private static int Index(JsonElement row) => row.GetProperty("index").GetInt32();
    private static bool IsConnection(JsonElement row) => Text(row, "collection") is "conns" or "crossConns" or "connections";
    private static async Task<JsonElement> Inspection(Harness h, JsonElement stage, string view, int offset, int limit, string? reference = null)
    {
        string path = InspectionPath(stage) + "?view=" + view + "&offset=" + offset.ToString(System.Globalization.CultureInfo.InvariantCulture) + "&limit=" + limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (reference is not null) path += "&reference=" + Uri.EscapeDataString(reference);
        using var response = await h.Send("GET", path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var result = await Json(response);
        Assert.Equal("inventoryImportInspection", Text(result, "kind"));
        Assert.Equal(1, result.GetProperty("inspectionVersion").GetInt32());
        Assert.Equal(Id(stage), Text(result, "stageId"));
        Assert.Equal(Text(stage, "originalSha256"), Text(result, "originalSha256"));
        Assert.Equal(stage.GetProperty("byteLength").GetInt32(), result.GetProperty("byteLength").GetInt32());
        Assert.Equal("notApplied", Text(result, "normalization"));
        Assert.Equal(view, Text(result, "view"));
        Assert.Equal(offset, result.GetProperty("offset").GetInt32());
        Assert.Equal(limit, result.GetProperty("limit").GetInt32());
        Assert.Equal(8192, result.GetProperty("rawTextLimit").GetInt32());
        Assert.True(result.GetProperty("total").GetInt32() >= 0);
        Assert.True(result.GetProperty("items").GetArrayLength() <= limit);
        foreach (string field in Views) Assert.True(result.GetProperty("counts").GetProperty(field).GetInt32() >= 0);
        Assert.DoesNotContain("originalBase64", result.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("contentBase64", result.GetRawText(), StringComparison.OrdinalIgnoreCase);
        return result;
    }
    private static async Task<List<JsonElement>> AllPages(Harness h, JsonElement stage, string view, int limit, string? reference = null)
    {
        var rows = new List<JsonElement>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int offset = 0;
        int? total = null;
        while (true)
        {
            var page = await Inspection(h, stage, view, offset, limit, reference);
            total ??= page.GetProperty("total").GetInt32();
            Assert.Equal(total.Value, page.GetProperty("total").GetInt32());
            foreach (var item in page.GetProperty("items").EnumerateArray())
            {
                string key = view == "occupations" ? Text(item, "referenceKey") : Index(item).ToString(System.Globalization.CultureInfo.InvariantCulture);
                Assert.True(seen.Add(key), "Repeated appearance across pages in " + view);
                rows.Add(item.Clone());
            }
            var next = page.GetProperty("nextOffset");
            if (next.ValueKind == JsonValueKind.Null) break;
            int nextOffset = next.GetInt32();
            Assert.Equal(offset + page.GetProperty("items").GetArrayLength(), nextOffset);
            Assert.True(nextOffset > offset && nextOffset < total.Value);
            offset = nextOffset;
        }
        Assert.Equal(total.Value, rows.Count);
        return rows;
    }
    private static void AssertRecord(JsonElement row)
    {
        Assert.True(Index(row) >= 0);
        Assert.False(string.IsNullOrEmpty(Text(row, "path")));
        Assert.False(string.IsNullOrEmpty(Text(row, "sourceKey")));
        string raw = Text(row, "rawJson");
        int length = row.GetProperty("rawLength").GetInt32();
        bool truncated = row.GetProperty("rawTruncated").GetBoolean();
        Assert.True(raw.Length <= 8192);
        Assert.True(length >= raw.Length);
        Assert.Equal(length > raw.Length, truncated);
        if (!truncated)
        {
            using var json = JsonDocument.Parse(raw);
            Assert.Equal(json.RootElement.ValueKind.ToString().ToLowerInvariant(), Text(row, "valueKind"));
        }
        foreach (var id in row.GetProperty("ids").EnumerateArray())
        {
            Assert.False(string.IsNullOrEmpty(Text(id, "field")));
            Assert.True(id.GetProperty("ordinal").GetInt32() >= 0);
            Assert.True(Text(id, "rawJson").Length <= 8192);
            int rawLength = id.GetProperty("rawLength").GetInt32();
            Assert.Equal(rawLength > Text(id, "rawJson").Length, id.GetProperty("rawTruncated").GetBoolean());
        }
    }
    private static void AssertReference(JsonElement value)
    {
        Assert.Matches("^[0-9a-f]{64}$", Text(value, "referenceKey"));
        Assert.True(Text(value, "rawReference").Length <= 8192);
        Assert.True(value.GetProperty("owners").GetInt32() >= 0);
        Assert.True(value.GetProperty("uses").GetInt32() >= 0);
        _ = value.GetProperty("referenceTruncated").GetBoolean();
    }
    private static JsonObject Mapping(JsonElement stage)
    {
        var customers = new JsonArray();
        var assignments = new JsonArray();
        bool native = Text(stage, "format").StartsWith("RackClickInventory", StringComparison.Ordinal);
        int index = 0;
        foreach (var source in stage.GetProperty("sources").EnumerateArray())
        {
            string key = "p02-customer-" + index;
            customers.Add(new JsonObject { ["key"] = key, ["name"] = "P02 destination customer " + index });
            var assignment = new JsonObject { ["sourceKey"] = Text(source, "sourceKey"), ["customerKey"] = key };
            if (!native)
            {
                assignment["site"] = "P02 site " + index;
                assignment["building"] = "P02 building " + index;
                assignment["room"] = "P02 room " + index;
                assignment["rackName"] = "P02 rack " + index;
            }
            assignments.Add(assignment);
            index++;
        }
        return new JsonObject { ["customers"] = customers, ["assignments"] = assignments };
    }
    private static async Task<JsonElement> Preview(Harness h, JsonElement stage, long revision)
    {
        using var response = await h.Send("POST", Root + "/" + Id(stage) + "/preview", new { mapping = Mapping(stage) }, revision);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var plan = await Json(response);
        Assert.Equal(Id(stage), Text(plan, "stageId"));
        Assert.Equal(Text(stage, "originalSha256"), Text(plan, "originalSha256"));
        Assert.Matches("^[0-9a-f]{64}$", Text(plan, "planSha256"));
        Assert.Equal(revision, plan.GetProperty("systemhausRevision").GetInt64());
        return plan;
    }
    private static Task<HttpResponseMessage> Commit(Harness h, JsonElement plan, long revision) => h.Send("POST", Root + "/" + Text(plan, "planId") + "/commit", new { planSha256 = Text(plan, "planSha256"), originalSha256 = Text(plan, "originalSha256"), confirmation = "IMPORT NEW CUSTOMERS" }, revision);
    private static async Task<string> DataState(Harness h)
    {
        var tables = new[] { "systemhaus", "operation", "audit_event", "audit_context", "audit_context_object" }.Concat(InventoryTables);
        var rows = new List<string>();
        await using var db = await h.Lab.RuntimeSource.OpenConnectionAsync(Ct);
        foreach (string table in tables)
        {
            await using var command = new NpgsqlCommand("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]'::jsonb)::text FROM " + table + " t", db);
            rows.Add(table + ":" + await command.ExecuteScalarAsync(Ct));
        }
        rows.Add("security:" + Hash(await h.Security()));
        // Assertion messages contain only digests, never archived files or credentials.
        return Hash(string.Join('\n', rows));
    }

    private const string InvalidRc9 = """
        {"version":"0.8","racks":[
          {"id":"rack-duplicate","size":24,"devs":[
            {"id":"device-a","ports":[{"id":"dup-port","gn":1,"type":"rj45","groupId":"ambiguous","label":"literal </script><img src=x onerror=alert(1)> & port"},{"id":"dup-port","gn":1,"type":"rj45","groupId":"ambiguous"},null,47]},
            {"id":"device-b","ports":[{"id":"other-port","gn":1,"type":"rj45"}]},null,false],
           "conns":[{"id":"same-cable","fp":"dup-port","tp":"other-port","note":"literal </script><img src=x onerror=alert(1)> & cable"},{"id":"same-cable","fp":"dup-port","tp":"missing","note":"dangling"},null,11]},
          null,"scalar rack",{"id":"rack-duplicate","devs":[{"id":"device-c","ports":[{"id":"remote","gn":1,"type":"rj45"}]}],"conns":[]}],
         "crossConns":[{"id":"cross","fp":"dup-port","tp":"remote"},null,false]}
        """;
    private const string DuplicateProperties = """
        {"version":"0.8","racks":[{"id":"r","id":"r-alias",
          "devs":[{"id":"d","ports":[{"id":"p","id":"p-alias","label":"literal <&>"}],"ports":[null,3]}],"devs":[null],
          "conns":[{"id":"same","fp":"p","fp":"p-alias","tp":null}],"conns":[{"id":"same","fp":"p","tp":true}]}],"crossConns":[]}
        """;

    private static string Text(JsonElement value, string name) => value.GetProperty(name).GetString()!;
    private static string Id(JsonElement stage) => Text(stage, "stageId");
    private static string Hash(string value) => Hash(Encoding.UTF8.GetBytes(value));
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
    private static byte[] Bytes(JsonNode value) => Encoding.UTF8.GetBytes(value.ToJsonString());
    private static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return document.RootElement.Clone();
    }
    private static async Task<JsonElement> Stage(Harness h, byte[] bytes, long revision)
    {
        using var response = await h.Send("POST", Root + "/stage", new { contentBase64 = Convert.ToBase64String(bytes) }, revision);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Json(response);
    }
    private static async Task AssertOriginal(Harness h, JsonElement stage, byte[] bytes)
    {
        using var response = await h.Send("GET", Root + "/" + Id(stage) + "/original");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
        byte[] downloaded = await response.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal(bytes, downloaded);
        Assert.Equal(Text(stage, "originalSha256"), Hash(downloaded));
    }
    private static readonly string[] InventoryTables = ["customer", "inventory_site", "inventory_building", "inventory_room", "inventory_rack", "inventory_device", "inventory_port_group", "inventory_port", "inventory_connection", "inventory_connection_endpoint"];
    private static async Task AssertInventoryEmpty(Harness h)
    {
        foreach (string table in InventoryTables) Assert.Equal(0, await h.Lab.Count("SELECT count(*) FROM " + table));
    }
    // Local synthetic fixture copies from P01; the shared harness remains unchanged.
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

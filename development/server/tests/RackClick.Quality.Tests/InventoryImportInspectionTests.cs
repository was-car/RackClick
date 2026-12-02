using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

/// <summary>Pure occurrence inspection: the uploaded document is data, never a normalized inventory.</summary>
public sealed class InventoryImportInspectionTests
{
    private static readonly Guid Stage = Guid.Parse("464692ce-ce2e-4898-8ba3-0cccac076078");
    private const string Customer = "c1c92f56-8212-4ecd-93dc-9a5cf2632726";
    private const string Port = "1ec4a52b-169b-4cdf-ac36-fcc98c195aa1";

    private static object Invoke(string method, params object?[] arguments)
    {
        var entry = typeof(InventoryStore).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(entry);
        try { return entry.Invoke(null, arguments)!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }

    private static JsonObject Inspect(byte[] bytes, string view = "records", int offset = 0, int limit = 50, string? reference = null) =>
        JsonSerializer.SerializeToNode(Invoke("BuildImportInspection", bytes, Stage, view, offset, limit, reference))!.AsObject();
    private static JsonObject Inspect(string text, string view = "records", int offset = 0, int limit = 50, string? reference = null) =>
        Inspect(Encoding.UTF8.GetBytes(text), view, offset, limit, reference);
    private static JsonArray Items(JsonObject page) => page["items"]!.AsArray();
    private static int Number(JsonNode row, string key) => row[key]!.GetValue<int>();
    private static string Text(JsonNode row, string key) => row[key]!.GetValue<string>();
    private static string Native(string inventory) => $$"""{"kind":"RackClickInventoryBackup","customers":[{"id":"{{Customer}}","inventory":{{inventory}}}]}""";

    [Fact]
    public void InvalidJsonReturnsFiniteParsePositionWithoutInventedRecords()
    {
        var page = Inspect("{\n\"devs\":[}");
        Assert.False(page["parse"]!["validJson"]!.GetValue<bool>());
        Assert.Equal("import_inspection_json_invalid", Text(page["parse"]!, "code"));
        Assert.True(page["parse"]!["lineNumber"]!.GetValue<long>() >= 0);
        Assert.True(page["parse"]!["bytePositionInLine"]!.GetValue<long>() >= 0);
        Assert.Empty(Items(page));
        Assert.Equal(0, Number(page["counts"]!, "records"));
        Assert.Equal("notApplied", Text(page, "normalization"));
    }

    [Fact]
    public void InvalidUtf8IsAnUnparsedSourceRatherThanAReplacementCharacterRecord()
    {
        byte[] bytes = [123, 34, 100, 101, 118, 115, 34, 58, 91, 34, 0xff, 34, 93, 125];
        var page = Inspect(bytes);
        Assert.False(page["parse"]!["validJson"]!.GetValue<bool>());
        Assert.Empty(Items(page));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), Text(page, "originalSha256"));
    }

    [Fact]
    public void ValidScalarJsonIsNotMistakenForNormalizedInventory()
    {
        var page = Inspect("null");
        Assert.True(page["parse"]!["validJson"]!.GetValue<bool>());
        Assert.Null(page["parse"]!["code"]);
        Assert.Empty(Items(page));
        Assert.Equal("notApplied", Text(page, "normalization"));
    }

    [Fact]
    public void DuplicateCollectionPropertiesAndIdsRetainEveryLiteralAndDistinctPath()
    {
        const string text = "{\"devs\":[{\"id\":\"A\",\"id\":\"B\",\"ports\":[]}],\"devs\":[null,7]}";
        var devices = Items(Inspect(text)).Where(row => Text(row!, "collection") == "devs").Select(row => row!).ToArray();
        Assert.Equal(3, devices.Length);
        Assert.Equal(3, devices.Select(row => Text(row, "path")).Distinct().Count());
        Assert.Equal(new[] { "object", "null", "number" }, devices.Select(row => Text(row, "valueKind")));
        Assert.Equal("{\"id\":\"A\",\"id\":\"B\",\"ports\":[]}", Text(devices[0], "rawJson"));
        var ids = devices[0]["ids"]!.AsArray();
        Assert.Equal(new[] { "\"A\"", "\"B\"" }, ids.Select(row => Text(row!, "rawJson")));
        Assert.Equal(new[] { 0, 1 }, ids.Select(row => Number(row!, "ordinal")));
    }

    [Fact]
    public void NativeTraversalIncludesCustomerAndEveryInventoryCollectionDespiteBadRows()
    {
        const string inventory = "{\"sites\":[null],\"buildings\":[false],\"rooms\":[7],\"racks\":[\"raw\"],\"devices\":[[]],\"portGroups\":[{}],\"ports\":[{}],\"connections\":[{}]}";
        var page = Inspect(Native(inventory));
        Assert.Equal(9, Number(page["counts"]!, "records"));
        Assert.Equal(new[] { "customers", "sites", "buildings", "rooms", "racks", "devices", "portGroups", "ports", "connections" },
            Items(page).Select(row => Text(row!, "collection")));
        Assert.Equal(1, Number(page["counts"]!, "connections"));
    }

    [Fact]
    public void Rc9TraversalKeepsNullAndScalarRowsAtAllRecognizedLevels()
    {
        const string text = "{\"version\":\"0.8\",\"racks\":[null,{\"devs\":[null,{\"ports\":[null,3,{}]}],\"conns\":[null,5]}],\"crossConns\":[false]}";
        var page = Inspect(text);
        Assert.Equal(10, Number(page["counts"]!, "records"));
        Assert.Equal(3, Number(page["counts"]!, "connections"));
        Assert.Contains(Items(page), row => Text(row!, "collection") == "ports" && Text(row!, "rawJson") == "null");
        Assert.Contains(Items(page), row => Text(row!, "collection") == "crossConns" && Text(row!, "rawJson") == "false");
    }

    [Fact]
    public void DuplicatePortOwnersAndRepeatedEndpointPropertiesAreCountedAsOccurrences()
    {
        const string text = "{\"devs\":[{\"ports\":[{\"id\":\"p\"},{\"id\":\"p\"}]}],\"conns\":[{\"fp\":\"p\",\"fp\":\"p\",\"tp\":\"p\"}]}";
        var page = Inspect(text, "connections");
        var link = Assert.Single(Items(page))!;
        var endpoints = link["endpoints"]!.AsArray();
        Assert.Equal(new[] { "fp", "fp", "tp" }, endpoints.Select(row => Text(row!, "field")));
        Assert.Equal(new[] { 0, 1, 2 }, endpoints.Select(row => Number(row!, "ordinal")));
        Assert.All(endpoints, row => { Assert.Equal(3, Number(row!, "uses")); Assert.Equal(2, Number(row!, "owners")); });
        Assert.Single(endpoints.Select(row => Text(row!, "referenceKey")).Distinct());
    }

    [Fact]
    public void OccupationsIncludeDanglingSingleUseAndUnusedOwnerGroups()
    {
        const string text = "{\"devs\":[{\"ports\":[{\"id\":\"unused\"}]}],\"conns\":[{\"fp\":\"missing\"}]}";
        var page = Inspect(text, "occupations");
        Assert.Equal(2, Number(page, "total"));
        var dangling = Items(page).Single(row => Text(row!, "rawReference") == "\"missing\"")!;
        Assert.Equal(0, Number(dangling, "owners")); Assert.Equal(1, Number(dangling, "uses"));
        var unused = Items(page).Single(row => Text(row!, "rawReference") == "\"unused\"")!;
        Assert.Equal(1, Number(unused, "owners")); Assert.Equal(0, Number(unused, "uses"));
    }

    [Fact]
    public void Rc9OpaqueIdsKeepCaseWhitespaceAndGuidSpellingDistinct()
    {
        var ports = new JsonArray("p", "P", " p ", Port, Port.ToUpperInvariant());
        var root = new JsonObject { ["devs"] = new JsonArray(new JsonObject { ["ports"] = new JsonArray(ports.Select(id => (JsonNode)new JsonObject { ["id"] = id!.DeepClone() }).ToArray()) }) };
        var groups = Items(Inspect(root.ToJsonString(), "occupations"));
        Assert.Equal(5, groups.Count);
        Assert.Equal(5, groups.Select(row => Text(row!, "referenceKey")).Distinct().Count());
    }

    [Fact]
    public void NativeGuidReferencesCanonicalizeInsideTheirOwnCustomerScopeOnly()
    {
        var inventory = new JsonObject { ["ports"] = new JsonArray(new JsonObject { ["id"] = Port.ToUpperInvariant() }),
            ["connections"] = new JsonArray(new JsonObject { ["fromPortId"] = Port }) };
        var root = new JsonObject { ["kind"] = "RackClickInventoryBackup", ["customers"] = new JsonArray(
            new JsonObject { ["id"] = Customer, ["inventory"] = inventory.DeepClone() },
            new JsonObject { ["id"] = "67ba36bf-dc30-44f9-af37-c5fad11b339c", ["inventory"] = inventory.DeepClone() }) };
        var groups = Items(Inspect(root.ToJsonString(), "occupations"));
        Assert.Equal(2, groups.Count);
        Assert.All(groups, row => { Assert.Equal(1, Number(row!, "owners")); Assert.Equal(1, Number(row!, "uses")); });
        Assert.Equal(2, groups.Select(row => Text(row!, "referenceKey")).Distinct().Count());
    }

    [Fact]
    public void DuplicateNativeCustomerIdsNeverMergeTheirOccurrenceScopes()
    {
        string inventory = $$"""{"ports":[{"id":"{{Port}}"}],"connections":[{"fromPortId":"{{Port}}"}]}""";
        string customer = $$"""{"id":"{{Customer}}","inventory":{{inventory}}}""";
        string text = "{\"kind\":\"RackClickInventoryBackup\",\"customers\":[" + customer + "," + customer + "]}";
        var groups = Items(Inspect(text, "occupations"));
        Assert.Equal(2, groups.Count);
        Assert.Equal(2, groups.Select(row => Text(row!, "sourceKey")).Distinct().Count());
        Assert.All(groups, row => { Assert.Equal(1, Number(row!, "owners")); Assert.Equal(1, Number(row!, "uses")); });
    }

    [Fact]
    public void MultiRackDuplicateOwnersRemainAmbiguousForLocalAndCrossConnections()
    {
        const string text = "{\"version\":\"0.8\",\"racks\":[{\"devs\":[{\"ports\":[{\"id\":\"p\"}]}],\"conns\":[{\"fp\":\"p\"}]},{\"devs\":[{\"ports\":[{\"id\":\"p\"}]}]}],\"crossConns\":[{\"tp\":\"p\"}]}";
        var groups = Items(Inspect(text, "occupations"));
        var group = Assert.Single(groups)!;
        Assert.Equal(2, Number(group, "owners")); Assert.Equal(2, Number(group, "uses"));
        string key = Text(group, "referenceKey");
        var owners = Items(Inspect(text, reference: key));
        Assert.Equal(new[] { "rc9rack:0", "rc9rack:1" }, owners.Select(row => Text(row!, "sourceKey")));
        Assert.Equal(2, Items(Inspect(text, "connections", reference: key)).Count);
    }

    [Fact]
    public void ReferenceFilterReturnsEveryOwnerAndEveryUsingConnectionWithoutCartesianExpansion()
    {
        const string text = "{\"devs\":[{\"ports\":[{\"id\":\"p\"},{\"id\":\"p\"},{\"id\":\"q\"}]}],\"conns\":[{\"id\":\"a\",\"fp\":\"p\",\"tp\":\"p\"},{\"id\":\"b\",\"tp\":\"p\"},{\"id\":\"c\",\"fp\":\"q\"}]}";
        var group = Items(Inspect(text, "occupations")).Single(row => Text(row!, "rawReference") == "\"p\"")!;
        string key = Text(group, "referenceKey");
        Assert.Equal(2, Number(Inspect(text, reference: key), "total"));
        var links = Inspect(text, "connections", reference: key);
        Assert.Equal(2, Number(links, "total"));
        Assert.Equal(new[] { "\"a\"", "\"b\"" }, Items(links).Select(row => Text(row!["ids"]![0]!, "rawJson")));
        Assert.Equal(3, Number(group, "uses"));
    }

    [Fact]
    public void PaginationReturnsTheSameOrderedOccurrencesAsOneCompleteView()
    {
        const string text = "{\"devs\":[null,7,{\"id\":\"d\",\"ports\":[null,{\"id\":\"p\"}]}],\"conns\":[{},false]}";
        var complete = Inspect(text);
        var seen = new List<string>();
        int offset = 0;
        do
        {
            var page = Inspect(text, offset: offset, limit: 2);
            seen.AddRange(Items(page).Select(row => row!.ToJsonString()));
            if (page["nextOffset"] is null) break;
            int next = Number(page, "nextOffset"); Assert.True(next > offset); offset = next;
        } while (true);
        Assert.Equal(Items(complete).Select(row => row!.ToJsonString()), seen);
        Assert.Equal(seen.Count, Items(complete).Select(row => Number(row!, "index")).Distinct().Count());
    }

    [Fact]
    public void LongRawRowsIdsAndReferencesAreExplicitlyTruncatedWithoutChangingGrouping()
    {
        string longId = new('x', 10000);
        var root = new JsonObject { ["devs"] = new JsonArray(new JsonObject { ["ports"] = new JsonArray(new JsonObject { ["id"] = longId, ["unknown"] = "<svg onload=alert(1)>" }) }),
            ["conns"] = new JsonArray(new JsonObject { ["fp"] = longId }) };
        string text = root.ToJsonString();
        var port = Items(Inspect(text)).Single(row => Text(row!, "collection") == "ports")!;
        Assert.True(port["rawTruncated"]!.GetValue<bool>()); Assert.Equal(8192, Text(port, "rawJson").Length);
        Assert.True(Number(port, "rawLength") > 8192);
        var id = Assert.Single(port["ids"]!.AsArray())!;
        Assert.True(id["rawTruncated"]!.GetValue<bool>()); Assert.Equal(8192, Text(id, "rawJson").Length);
        var group = Assert.Single(Items(Inspect(text, "occupations")))!;
        Assert.True(group["referenceTruncated"]!.GetValue<bool>()); Assert.Equal(8192, Text(group, "rawReference").Length);
        Assert.Equal(1, Number(group, "uses")); Assert.Equal(1, Number(group, "owners"));
    }

    [Fact]
    public void BomWhitespaceAndUnknownExtensionsRemainInExactOriginalHashAndBytes()
    {
        byte[] bytes = [0xef, 0xbb, 0xbf, .. Encoding.UTF8.GetBytes(" \r\n{\"devs\":[],\"unknown\":{\"html\":\"<img onerror=alert(1)>\"}}\t\n")];
        byte[] copy = bytes.ToArray();
        var page = Inspect(bytes);
        Assert.Equal(copy, bytes);
        Assert.Equal(bytes.Length, Number(page, "byteLength"));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(copy)), Text(page, "originalSha256"));
        Assert.Equal(Stage.ToString("D"), Text(page, "stageId"));
        Assert.True(page["parse"]!["validJson"]!.GetValue<bool>());
        Assert.Equal("inventoryImportInspection", Text(page, "kind")); Assert.Equal(1, Number(page, "inspectionVersion"));
    }

    [Fact]
    public void OffsetBeyondEndHasNoNextPageAndUnknownReferenceFindsNoOwner()
    {
        const string text = "{\"devs\":[{}]}";
        var page = Inspect(text, offset: int.MaxValue);
        Assert.Empty(Items(page)); Assert.Null(page["nextOffset"]);
        Assert.Empty(Items(Inspect(text, reference: new string('0', 64))));
    }

    [Fact]
    public void RecordBudgetSignalsIncompleteProjectionWhileKeepingParseAndOriginalIdentity()
    {
        string text = "{\"devs\":[" + string.Join(',', Enumerable.Repeat("null", 100001)) + "]}";
        var page = Inspect(text);
        Assert.False(page["recordsComplete"]!.GetValue<bool>());
        Assert.Equal(100000, Number(page["counts"]!, "records"));
        Assert.True(page["parse"]!["validJson"]!.GetValue<bool>());
        Assert.Equal("import_inspection_record_limit", Text(page["parse"]!, "code"));
        Assert.Equal(50, Items(page).Count);
    }

    [Fact]
    public void InvalidViewAndPaginationBoundsAreDomainErrorsBeforeProjection()
    {
        foreach (var input in new[] { ("unknown", 0, 25), ("Records", 0, 25), ("records", -1, 25), ("records", 0, 0), ("records", 0, 51) })
        {
            var error = Assert.Throws<DomainError>(() => Inspect("{}", input.Item1, input.Item2, input.Item3));
            Assert.Equal(422, error.Status); Assert.Equal("request_invalid", error.Code);
        }
    }

    [Fact]
    public void ReferenceFilterAcceptsOnlyAnEmptyOrLowercaseSha256Key()
    {
        foreach (string value in new[] { "short", new string('A', 64), new string('g', 64), new string('a', 65), " " })
        {
            var error = Assert.Throws<DomainError>(() => Inspect("{}", reference: value));
            Assert.Equal(422, error.Status); Assert.Equal("request_invalid", error.Code);
        }
        Assert.Empty(Items(Inspect("{}", reference: "")));
        Assert.Equal("request_invalid", Assert.Throws<DomainError>(() => Inspect("{}", "occupations", reference: new string('a', 64))).Code);
    }

    [Fact]
    public void UnpairedSurrogateIdDoesNotHideItsOriginalRowOrInvalidateJsonSyntax()
    {
        const string text = "{\"devs\":[{\"ports\":[{\"id\":\"\\ud800\"}]}],\"conns\":[{\"fp\":\"\\ud800\"}]}";
        var page = Inspect(text);
        Assert.True(page["parse"]!["validJson"]!.GetValue<bool>());
        var port = Items(page).Single(row => Text(row!, "collection") == "ports")!;
        Assert.Equal("{\"id\":\"\\ud800\"}", Text(port, "rawJson"));
        Assert.Equal("\"\\ud800\"", Text(port["ids"]![0]!, "rawJson"));
        Assert.Single(Items(Inspect(text, "connections")));
    }

    [Fact]
    public void UndecodableIdLiteralCannotAliasAValidOpaqueIdContainingThatLiteral()
    {
        const string text = """{"devs":[{"ports":[{"id":"\ud800"},{"id":"\"\\ud800\""}]}],"conns":[{"fp":"\ud800"},{"fp":"\"\\ud800\""}]}""";
        var groups = Items(Inspect(text, "occupations"));
        Assert.Equal(2, groups.Count);
        Assert.All(groups, group => { Assert.Equal(1, Number(group!, "owners")); Assert.Equal(1, Number(group!, "uses")); });
    }
}

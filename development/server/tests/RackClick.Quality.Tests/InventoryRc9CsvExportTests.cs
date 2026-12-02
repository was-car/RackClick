using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryRc9CsvExportTests
{
    private const string Customer = "91000000-0000-0000-0000-000000000001", Rack = "92000000-0000-0000-0000-000000000001";
    private const string A = "93000000-0000-0000-0000-000000000001", B = "93000000-0000-0000-0000-000000000002";
    private const string PA = "94000000-0000-0000-0000-000000000001", PB = "94000000-0000-0000-0000-000000000002";
    private const string Header = "\"Rack\",\"From Device\",\"From Port#\",\"From Type\",\"To Device\",\"To Port#\",\"To Type\",\"Cable/Note\",\"Cross-Rack\",\"Patch Status\",\"Created\"\r\n";
    private static JsonObject Source() => new()
    {
        ["customerId"] = Customer, ["revision"] = 7, ["name"] = "Customer Ω", ["snapshot"] = new JsonObject
        {
            ["racks"] = new JsonArray(new JsonObject { ["id"] = Rack, ["name"] = "Main Rack" }), ["rooms"] = new JsonArray(),
            ["devices"] = new JsonArray(new JsonObject { ["id"] = A, ["rackId"] = Rack, ["roomId"] = null, ["name"] = "Switch A", ["kind"] = "rackEquipment" },
                new JsonObject { ["id"] = B, ["rackId"] = Rack, ["roomId"] = null, ["name"] = "Switch B", ["kind"] = "rackEquipment" }),
            ["ports"] = new JsonArray(new JsonObject { ["id"] = PA, ["deviceId"] = A, ["type"] = "rj45_poe", ["gn"] = 1 },
                new JsonObject { ["id"] = PB, ["deviceId"] = B, ["type"] = "rj45", ["gn"] = 2 }),
            ["connections"] = new JsonArray(new JsonObject { ["id"] = "95000000-0000-0000-0000-000000000001", ["fromPortId"] = PA, ["toPortId"] = PB,
                ["note"] = "Literal note", ["patch"] = "planned", ["createdAt"] = "2026-01-02T03:04:05.000Z", ["properties"] = new JsonObject() })
        }
    };
    private static (byte[] Bytes, int Rows) Build(JsonArray sources, string scope = "customer", string language = "en")
    {
        var method = typeof(InventoryStore).GetMethod("BuildInventoryRc9CsvExport", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        object result;
        try { result = method.Invoke(null, [sources, scope, language])!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        return ((byte[])result.GetType().GetProperty("Bytes")!.GetValue(result)!, (int)result.GetType().GetProperty("RowCount")!.GetValue(result)!);
    }
    [Fact]
    public void IntegratedCustomerCsvHasTheExactElevenHeadersBomCrLfAndAdoptedTypeLabels()
    {
        var source = Source(); string before = source.ToJsonString();
        var csv = Build(new JsonArray(source)); Assert.Equal(1, csv.Rows);
        Assert.Equal(new byte[] { 0xef, 0xbb, 0xbf }, csv.Bytes[..3]);
        Assert.Equal(Header + "\"Main Rack\",\"Switch A\",\"1\",\"RJ45 PoE\",\"Switch B\",\"2\",\"RJ45\",\"Literal note\",\"\",\"Planned\",\"2026-01-02T03:04:05.000Z\"\r\n", Encoding.UTF8.GetString(csv.Bytes[3..]));
        Assert.Equal(before, source.ToJsonString());
    }
    [Theory]
    [InlineData("en", "Client", "Planned")]
    [InlineData("de", "Kunde", "Geplant")]
    [InlineData("es", "Cliente", "Planificado")]
    public void UnionAddsTheLocalizedClientColumnAndPatchWithoutTranslatingNames(string language, string client, string patch)
    {
        string csv = Encoding.UTF8.GetString(Build(new JsonArray(Source()), "customers", language).Bytes[3..]);
        Assert.StartsWith("\"" + client + "\"," + Header, csv);
        Assert.Contains("\"Customer Ω\",\"Main Rack\",\"Switch A\"", csv); Assert.Contains("\"" + patch + "\"", csv);
    }
    [Fact]
    public void FormulaApostropheUnicodeAndMultilineDataAreSafelyEncodedWithoutTrimming()
    {
        var source = Source(); source["snapshot"]!["devices"]![0]!["name"] = "  =SUM(1)";
        source["snapshot"]!["connections"]![0]!["note"] = "' é,\"quoted\"\r\nend ";
        string csv = Encoding.UTF8.GetString(Build(new JsonArray(source)).Bytes[3..]);
        Assert.Contains("\"'  =SUM(1)\"", csv); Assert.Contains("\"'' é,\"\"quoted\"\"\r\nend \"", csv);
    }
    [Fact]
    public void CrossRackAndRoomDevicesRetainTheirRealLocationAndEveryCableAppearsOnce()
    {
        var source = Source(); string room = "96000000-0000-0000-0000-000000000001";
        source["snapshot"]!["rooms"]!.AsArray().Add(new JsonObject { ["id"] = room, ["name"] = "Office Ω" });
        source["snapshot"]!["devices"]![1]!["rackId"] = null; source["snapshot"]!["devices"]![1]!["roomId"] = room; source["snapshot"]!["devices"]![1]!["kind"] = "endDevice";
        var csv = Build(new JsonArray(source)); Assert.Equal(1, csv.Rows); string text = Encoding.UTF8.GetString(csv.Bytes[3..]);
        Assert.Contains("Office Ω", text); Assert.Contains(" → ", text); Assert.Contains(room, text);
    }
    [Fact]
    public void LegacyCreatedValueIsLiteralAndMissingEndpointsFailInsteadOfOmittingTheCable()
    {
        var source = Source(); source["snapshot"]!["connections"]![0]!["properties"]!["createdAt"] = "Legacy created literal";
        Assert.Contains("\"Legacy created literal\"", Encoding.UTF8.GetString(Build(new JsonArray(source)).Bytes));
        source["snapshot"]!["ports"]!.AsArray().RemoveAt(1);
        Assert.Equal("report_source_invalid", Assert.Throws<DomainError>(() => Build(new JsonArray(source.DeepClone()))).Code);
    }
    [Fact]
    public void EmptyReportsHaveHeadersAndMoreThanTenThousandRowsOrFourMiBAreRejectedEntirely()
    {
        var source = Source(); source["snapshot"]!["connections"] = new JsonArray();
        var empty = Build(new JsonArray(source)); Assert.Equal(0, empty.Rows); Assert.Equal(Header, Encoding.UTF8.GetString(empty.Bytes[3..]));
        var many = Source(); var cable = many["snapshot"]!["connections"]![0]!;
        many["snapshot"]!["connections"] = new JsonArray(Enumerable.Range(0, 10001).Select(_ => cable.DeepClone()).ToArray());
        Assert.Equal("report_too_large", Assert.Throws<DomainError>(() => Build(new JsonArray(many))).Code);
        var huge = Source(); huge["snapshot"]!["connections"]![0]!["note"] = new string('é', 2 * 1024 * 1024 + 1);
        Assert.Equal("report_too_large", Assert.Throws<DomainError>(() => Build(new JsonArray(huge))).Code);
    }
    [Fact]
    public void LargerBodyBudgetRecognizesOnlyTheActualGenerateAndValidCancelRoutes()
    {
        var type = typeof(InventoryStore).Assembly.GetType("RackClick.Server.InventoryRc9CsvExportEndpoints"); Assert.NotNull(type);
        var method = type.GetMethod("IsRc9CsvExportRequest", BindingFlags.Public | BindingFlags.Static); Assert.NotNull(method);
        const string route = "/api/v1/exports/rc9-connections-csv";
        bool Check(string path, string verb = "POST")
        { var request = new DefaultHttpContext().Request; request.Path = path; request.Method = verb; return (bool)method.Invoke(null, [request])!; }
        Assert.True(Check(route)); Assert.True(Check(route + "/operations/10000000-0000-4000-8000-000000000001/cancel"));
        foreach (string path in new[] { route + "/operations/cancel", route + "/operations/not-a-uuid/cancel", route + "/operations/00000000-0000-0000-0000-000000000000/cancel", route + "/operations//10000000-0000-4000-8000-000000000001/cancel", route + "/extra", route + "/" }) Assert.False(Check(path));
        Assert.False(Check(route, "GET"));
    }
}

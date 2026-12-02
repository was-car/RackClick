using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json.Nodes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryCsvImportTests
{
    private const string Rack = "11000000-0000-0000-0000-000000000001";
    private const string DeviceA = "22000000-0000-0000-0000-000000000001";
    private const string DeviceB = "22000000-0000-0000-0000-000000000002";
    private const string PortA = "33000000-0000-0000-0000-000000000001";
    private const string PortB = "33000000-0000-0000-0000-000000000002";
    private const string GroupA = "44000000-0000-0000-0000-000000000001";
    private const string GroupB = "44000000-0000-0000-0000-000000000002";
    private const string Header = "From Device,From Port#,From Type,To Device,To Port#,To Type,Cable Note,Cross-Rack";
    private static JsonObject Prepare(byte[] bytes, JsonObject? snapshot = null)
    {
        var method = typeof(InventoryStore).GetMethod("PrepareInventoryCsv", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        try { return (JsonObject)method.Invoke(null, [bytes, Guid.Parse(Rack), snapshot ?? Snapshot()])!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    private static JsonObject Prepare(string csv, JsonObject? snapshot = null) => Prepare(Encoding.UTF8.GetBytes(csv), snapshot);
    private static string Csv(string row = "A,1,rj45,B,1,rj45,Original note,") => Header + "\r\n" + row;
    private static JsonObject Port(string id, string device, string group) => new()
    {
        ["id"] = id, ["deviceId"] = device, ["groupId"] = group, ["type"] = "rj45", ["gn"] = 1,
        ["label"] = "literal <label>", ["status"] = "free", ["powerRole"] = "unspecified", ["properties"] = new JsonObject()
    };
    private static JsonObject Snapshot() => new()
    {
        ["racks"] = new JsonArray(new JsonObject { ["id"] = Rack }),
        ["devices"] = new JsonArray(new JsonObject { ["id"] = DeviceA, ["rackId"] = Rack, ["name"] = "A" },
            new JsonObject { ["id"] = DeviceB, ["rackId"] = Rack, ["name"] = "B" }),
        ["portGroups"] = new JsonArray(new JsonObject { ["id"] = GroupA, ["deviceId"] = DeviceA, ["name"] = "Copper A" },
            new JsonObject { ["id"] = GroupB, ["deviceId"] = DeviceB, ["name"] = "Copper B" }),
        ["ports"] = new JsonArray(Port(PortA, DeviceA, GroupA), Port(PortB, DeviceB, GroupB)),
        ["connections"] = new JsonArray()
    };

    [Fact]
    public void PreviewResolvesCurrentUuidAndGroupLabelsWithoutMutatingSourceOrSnapshot()
    {
        var snapshot = Snapshot(); string before = snapshot.ToJsonString(); byte[] bytes = Encoding.UTF8.GetBytes(Csv()); byte[] original = bytes.ToArray();
        var result = Prepare(bytes, snapshot);
        Assert.Equal(before, snapshot.ToJsonString()); Assert.Equal(original, bytes);
        Assert.Equal(1, result["rowCount"]!.GetValue<int>()); var pair = Assert.Single(result["pairs"]!.AsArray());
        Assert.Equal(PortA, pair!["fromPortId"]!.GetValue<string>()); Assert.Equal(PortB, pair["toPortId"]!.GetValue<string>());
        Assert.Equal("Original note", pair["note"]!.GetValue<string>());
        var row = Assert.Single(result["rows"]!.AsArray()); Assert.Equal(GroupA, row!["from"]!["groupId"]!.GetValue<string>());
        Assert.Equal("Copper A", row["from"]!["groupName"]!.GetValue<string>()); Assert.Empty(result["reservedPortIds"]!.AsArray());
        Assert.DoesNotContain("contentBase64", result.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void QuotedCommasNewlinesDoubleQuotesBomAndAllLineEndingsAreParsed()
    {
        foreach (string eol in new[] { "\r\n", "\r", "\n" })
        {
            string text = "\uFEFF" + Header.ToLowerInvariant() + eol + "A, 1 , RJ45 ,B, 1 , rj45 ,\" line1," + eol + "\"\"quoted\"\" line2 \"," + eol;
            var result = Prepare(text);
            Assert.Equal(" line1," + eol + "\"quoted\" line2 ", result["pairs"]![0]!["note"]!.GetValue<string>());
        }
    }

    [Theory]
    [InlineData("A,1,rj45,B,1,rj45,\"unterminated,")]
    [InlineData("A,1,rj45,B,1,rj45,a\"b,")]
    [InlineData("A,1,rj45,B,1,rj45,\"note\"trailing,")]
    [InlineData("A,1,rj45,B,1,rj45")]
    [InlineData("A,1,rj45,B,1,rj45,note,,extra")]
    public void MalformedOrTruncatedRecordsAreRejectedWithoutPartialPairs(string row)
        => Assert.Equal("inventory_csv_invalid", Assert.Throws<DomainError>(() => Prepare(Csv(row))).Code);

    [Theory]
    [InlineData("From Device,From Port#,To Device,To Port#,FROM DEVICE\nA,1,B,1,A")]
    [InlineData("From Device,From Port#,To Device,To Port#,From Device Name\nA,1,B,1,A")]
    [InlineData("From Device;From Port#;To Device;To Port#\nA;1;B;1")]
    [InlineData("From Device,From Port#,To Device,\nA,1,B,1")]
    [InlineData("From Device,From Port#,To Device,To Port#,\nA,1,B,1,")]
    public void DuplicateAmbiguousMissingAndEmptyHeadersAreRejected(string csv)
        => Assert.Equal("inventory_csv_headers_invalid", Assert.Throws<DomainError>(() => Prepare(csv)).Code);

    [Fact]
    public void UnsupportedEncodingNullBytesAndOversizedSourcesAreRejected()
    {
        Assert.Equal("inventory_csv_encoding_invalid", Assert.Throws<DomainError>(() => Prepare([0xff, 0xfe, 0x41, 0x00])).Code);
        Assert.Equal("inventory_csv_encoding_invalid", Assert.Throws<DomainError>(() => Prepare([0xc3, 0x28])).Code);
        Assert.Equal("inventory_csv_invalid", Assert.Throws<DomainError>(() => Prepare(Csv("A,1,rj45,B,1,rj45,\0,"))).Code);
        Assert.Equal("inventory_csv_too_large", Assert.Throws<DomainError>(() => Prepare(new byte[4 * 1024 * 1024 + 1])).Code);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.0")]
    [InlineData("1e0")]
    [InlineData("0x1")]
    [InlineData("2147483648")]
    [InlineData("+1")]
    public void PortNumbersAreStrictPositiveDecimalIntegers(string gn)
        => Assert.Equal("inventory_csv_port_number_invalid", Assert.Throws<DomainError>(() => Prepare(Csv($"A,{gn},rj45,B,1,rj45,note,"))).Code);

    [Fact]
    public void RepeatedGnInDifferentGroupsNeverChoosesFirstAndExactTypeCanDisambiguate()
    {
        string group = Guid.NewGuid().ToString("D"); var snapshot = Snapshot();
        snapshot["portGroups"]!.AsArray().Add(new JsonObject { ["id"] = group, ["deviceId"] = DeviceA, ["name"] = "Other group A" });
        var other = Port(Guid.NewGuid().ToString("D"), DeviceA, group); snapshot["ports"]!.AsArray().Add(other);
        Assert.Equal("inventory_csv_port_ambiguous", Assert.Throws<DomainError>(() => Prepare(Csv(), snapshot)).Code);
        other["type"] = "sfp";
        Assert.Single(Prepare(Csv(), snapshot)["pairs"]!.AsArray());
        Assert.Equal("inventory_csv_port_ambiguous", Assert.Throws<DomainError>(() => Prepare("From Device,From Port#,To Device,To Port#\nA,1,B,1", snapshot)).Code);
    }

    [Fact]
    public void DeviceNamesAreExactScopedToSelectedRackAndHomonymsAreAmbiguous()
    {
        Assert.Equal("inventory_csv_device_missing", Assert.Throws<DomainError>(() => Prepare(Csv("a,1,rj45,B,1,rj45,note,"))).Code);
        var snapshot = Snapshot(); snapshot["devices"]!.AsArray().Add(new JsonObject { ["id"] = Guid.NewGuid().ToString("D"), ["rackId"] = Guid.NewGuid().ToString("D"), ["name"] = "A" });
        Assert.Single(Prepare(Csv(), snapshot)["pairs"]!.AsArray());
        snapshot["devices"]![2]!["rackId"] = Rack;
        Assert.Equal("inventory_csv_device_ambiguous", Assert.Throws<DomainError>(() => Prepare(Csv(), snapshot)).Code);
    }

    [Fact]
    public void WhitespaceInQuotedDeviceNameNeverSelectsAnotherDeviceAfterTrimming()
    {
        const string spacedDevice = "22000000-0000-0000-0000-000000000003", spacedPort = "33000000-0000-0000-0000-000000000003", spacedGroup = "44000000-0000-0000-0000-000000000003";
        var snapshot = Snapshot();
        snapshot["devices"]!.AsArray().Add(new JsonObject { ["id"] = spacedDevice, ["rackId"] = Rack, ["name"] = " A" });
        snapshot["portGroups"]!.AsArray().Add(new JsonObject { ["id"] = spacedGroup, ["deviceId"] = spacedDevice, ["name"] = "Spaced device group" });
        snapshot["ports"]!.AsArray().Add(Port(spacedPort, spacedDevice, spacedGroup));
        JsonObject result = Prepare(Csv("\" A\",1,rj45,B,1,rj45,note,"), snapshot);
        Assert.Equal(spacedPort, result["pairs"]![0]!["fromPortId"]!.GetValue<string>());
    }

    [Fact]
    public void NotesAndBothDeviceNamesPreserveLiteralLeadingAndTrailingSpaces()
    {
        var snapshot = Snapshot(); snapshot["devices"]![0]!["name"] = " A "; snapshot["devices"]![1]!["name"] = " B ";
        var result = Prepare(Csv("\" A \", 1 , rj45 ,\" B \", 1 , RJ45 ,\"  literal note  \","), snapshot);
        Assert.Equal(PortA, result["pairs"]![0]!["fromPortId"]!.GetValue<string>());
        Assert.Equal("  literal note  ", result["pairs"]![0]!["note"]!.GetValue<string>());
        Assert.Equal(" A ", result["rows"]![0]!["from"]!["deviceName"]!.GetValue<string>());
    }

    [Fact]
    public void CrossRackAndAnyExistingCustomerEndpointOccupationAreRejected()
    {
        Assert.Equal("inventory_csv_cross_rack_unsupported", Assert.Throws<DomainError>(() => Prepare(Csv("A,1,rj45,B,1,rj45,note,Other rack"))).Code);
        var snapshot = Snapshot(); snapshot["connections"]!.AsArray().Add(new JsonObject { ["fromPortId"] = PortA, ["toPortId"] = Guid.NewGuid().ToString("D") });
        Assert.Equal("port_occupied", Assert.Throws<DomainError>(() => Prepare(Csv(), snapshot)).Code);
    }

    [Fact]
    public void SameRepeatedBlockedAndPowerIncompatibleEndpointsAreRejectedAndReservedIsListed()
    {
        Assert.Equal("same_port", Assert.Throws<DomainError>(() => Prepare(Csv("A,1,rj45,A,1,rj45,note,"))).Code);
        Assert.Equal("duplicate_ids", Assert.Throws<DomainError>(() => Prepare(Csv() + "\nA,1,rj45,B,1,rj45,note,")).Code);
        foreach (string status in new[] { "disabled", "faulty" })
        { var snapshot = Snapshot(); snapshot["ports"]![0]!["status"] = status; Assert.Equal("port_blocked", Assert.Throws<DomainError>(() => Prepare(Csv(), snapshot)).Code); }
        var reserved = Snapshot(); reserved["ports"]![0]!["status"] = "reserved";
        Assert.Equal(PortA, Assert.Single(Prepare(Csv(), reserved)["reservedPortIds"]!.AsArray())!.GetValue<string>());
        var power = Snapshot(); power["ports"]![0]!["type"] = "power";
        Assert.Equal("connection_incompatible", Assert.Throws<DomainError>(() => Prepare(Csv("A,1,power,B,1,rj45,note,"), power)).Code);
    }

    [Fact]
    public void EmptyAndMoreThan128PairsAreRejectedBeforeAnyResolution()
    {
        Assert.Equal("inventory_csv_pairs_required", Assert.Throws<DomainError>(() => Prepare(Header)).Code);
        Assert.Equal("inventory_csv_too_many_pairs", Assert.Throws<DomainError>(() => Prepare(Header + "\n" + string.Join("\n", Enumerable.Repeat("A,1,rj45,B,1,rj45,note,", 129)))).Code);
    }

    [Fact]
    public void ExcessiveCellsAndColumnsAreBoundedBeforeResolution()
    {
        Assert.Equal("inventory_csv_cell_too_large", Assert.Throws<DomainError>(() => Prepare(Csv("A,1,rj45,B,1,rj45," + new string('x', 8193) + ","))).Code);
        Assert.Equal("inventory_csv_too_many_columns", Assert.Throws<DomainError>(() => Prepare(string.Join(",", Enumerable.Range(1, 65).Select(n => "Column" + n)))).Code);
    }

    [Fact]
    public void RackAndPatchStatusCreatedColorAreInputMetadataNeverRoutingOrConnectionAttributes()
    {
        var result = Prepare("Rack,From Device,From Port#,To Device,To Port#,Patch Status,Created,Color\nOther rack,A,1,B,1,done,1980,#000000");
        var pair = Assert.Single(result["pairs"]!.AsArray())!.AsObject();
        Assert.Equal(new[] { "fromPortId", "note", "toPortId" }, pair.Select(p => p.Key).Order(StringComparer.Ordinal).ToArray());
    }
}

using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryRoundTripMetadataTests
{
    private static readonly Guid Plan = Guid.Parse("1637a239-833a-43e8-859d-15ae0af5aa5e");
    private const string LiteralUuid = "d8e54295-719d-4619-bb55-035103beed7a";

    private static object Invoke(string method, params object[] arguments)
    {
        var entry = typeof(InventoryStore).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(entry);
        try { return entry.Invoke(null, arguments)!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }

    private static object Field(object value, string name) => value.GetType().GetProperty(name)!.GetValue(value)!;
    private static byte[] Bytes(JsonObject root) => Encoding.UTF8.GetBytes(root.ToJsonString());
    private static JsonObject Inspect(byte[] bytes) => JsonSerializer.SerializeToNode(Invoke("InspectImportSource", bytes))!.AsObject();
    private static JsonObject Prepare(JsonObject root, JsonObject? mapping = null)
    {
        var prepared = Invoke("PrepareImportSource", Bytes(root), Plan, mapping ?? Map(root));
        return JsonNode.Parse((byte[])Field(Field(prepared, "Archive"), "Bytes"))!.AsObject();
    }

    private static JsonObject Map(JsonObject root)
    {
        bool native = root.ContainsKey("kind");
        if (native)
        {
            var customers = new JsonArray(); var assignments = new JsonArray(); int index = 0;
            foreach (var customer in root["customers"]!.AsArray())
            {
                string destination = "destination-" + index++;
                customers.Add(new JsonObject { ["key"] = destination, ["name"] = "Chosen customer" });
                assignments.Add(new JsonObject { ["sourceKey"] = "nativecustomer:" + customer!["id"]!.GetValue<string>(), ["customerKey"] = destination });
            }
            return new JsonObject { ["customers"] = customers, ["assignments"] = assignments };
        }
        var keys = Enumerable.Range(0, root["racks"] is JsonArray racks ? racks.Count : 1).Select(index => "rc9rack:" + index);
        return new JsonObject
        {
            ["customers"] = new JsonArray(new JsonObject { ["key"] = "destination", ["name"] = "Chosen customer" }),
            ["assignments"] = new JsonArray(keys.Select(key => (JsonNode)new JsonObject
                { ["sourceKey"] = key, ["customerKey"] = "destination", ["site"] = "Chosen site",
                    ["building"] = "Chosen building", ["room"] = "Chosen room", ["rackName"] = "Chosen rack" }).ToArray())
        };
    }

    private static JsonObject Rack(string suffix = "a") => new()
    {
        ["id"] = "rack-" + suffix, ["name"] = "Source rack " + suffix, ["location"] = "Cabinet", ["size"] = 24,
        ["devs"] = new JsonArray(new JsonObject
        {
            ["id"] = "device-" + suffix, ["name"] = "Switch " + suffix, ["u"] = 1,
            ["ports"] = new JsonArray(new JsonObject { ["id"] = suffix == "a" ? LiteralUuid : "port-" + suffix, ["type"] = "rj45", ["gn"] = 1 },
                new JsonObject { ["id"] = "spare-" + suffix, ["type"] = "rj45", ["gn"] = 2 })
        }),
        ["conns"] = new JsonArray(new JsonObject { ["id"] = "cable-" + suffix, ["fd"] = "device-" + suffix, ["td"] = "device-" + suffix,
            ["fp"] = suffix == "a" ? LiteralUuid : "port-" + suffix, ["tp"] = "spare-" + suffix })
    };

    private static JsonObject Project(params JsonObject[] racks) => new()
    { ["version"] = "0.8", ["racks"] = new JsonArray(racks.Select(rack => (JsonNode)rack).ToArray()), ["crossConns"] = new JsonArray() };

    private static JsonObject Inventory(JsonObject archive) => archive["customers"]![0]!["inventory"]!.AsObject();

    [Fact]
    public void DocumentProfilesRequireExplicitOfflineOccurrenceAndRejectMulticlientRoot()
    {
        var project=Project(Rack());project["technician"]="Private root";
        project["rackclickClientMeta"]=new JsonArray(new JsonObject{["client"]="Twin",["technician"]="Wrong occurrence"},
            new JsonObject{["client"]="Twin",["technician"]="Chosen occurrence"});
        var mapping=Map(project);
        Assert.Null(Prepare(project,mapping)["customers"]![0]!["documentProfile"]);
        mapping["customers"]![0]!["documentSource"]="root";
        Assert.Throws<DomainError>(()=>Prepare(project,mapping));
        mapping["customers"]![0]!["documentSource"]="meta:1";
        var projected=Prepare(project,mapping);Assert.Equal(3,projected["formatVersion"]!.GetValue<int>());
        Assert.Equal("Chosen occurrence",projected["customers"]![0]!["documentProfile"]!["technician"]!.GetValue<string>());
        Assert.DoesNotContain("Private root",projected.ToJsonString());Assert.DoesNotContain("Wrong occurrence",projected.ToJsonString());
        project["rackclickClientMeta"]![1]!["logo"]="data:image/svg+xml;base64,PHN2Zy8+";
        Assert.Equal("document_logo_invalid",Assert.Throws<DomainError>(()=>Prepare(project,mapping)).Code);
        project.Remove("rackclickClientMeta");project["name"]="Projekt Ω";mapping["customers"]![0]!["documentSource"]="root";
        var legacy=Prepare(project,mapping)["customers"]![0]!["documentProfile"]!;
        Assert.Equal("Projekt Ω",legacy["projectTitle"]!.GetValue<string>());Assert.Equal("Private root",legacy["technician"]!.GetValue<string>());
    }
    private static JsonObject SourceRow(JsonObject project, string collection) => collection switch
    {
        "racks" => project["racks"]![0]!.AsObject(),
        "devices" => project["racks"]![0]!["devs"]![0]!.AsObject(),
        "ports" => project["racks"]![0]!["devs"]![0]!["ports"]![0]!.AsObject(),
        "connections" => project["racks"]![0]!["conns"]![0]!.AsObject(),
        _ => throw new ArgumentOutOfRangeException(nameof(collection))
    };

    [Fact]
    public void GlobalProjectMetadataNeverEntersEitherChosenCustomerOrTheirCurrentNativeExports()
    {
        var first = Rack(); var second = Rack("b");
        var project = Project(first, second);
        project["projectMetadata"] = new JsonObject
        {
            ["name"] = "München / 日本語 / Español 🔌", ["literalUuid"] = LiteralUuid, ["nothing"] = null,
            ["nested"] = new JsonArray(null, true, 17, new JsonObject { ["text"] = "<svg onload='x'>\n\"literal\"", ["empty"] = new JsonObject() })
        };
        project["clientMeta"] = new JsonArray(new JsonObject { ["name"] = "private-client-A", ["secretNote"] = null },
            new JsonObject { ["name"] = "private-client-B", ["nested"] = new JsonArray("private-client-A", "private-client-B") });
        project["Locations"] = new JsonObject { ["private-client-A"] = new JsonArray("private-site-A"), ["private-client-B"] = null };
        project["changeLog"] = new JsonArray(new JsonObject { ["client"] = "private-client-B", ["literalUuid"] = LiteralUuid });
        project["rackclickLocation"] = new JsonObject { ["client"] = "private-client-A", ["room"] = null };
        var mapping = Map(project);
        mapping["customers"]!.AsArray().Add(new JsonObject { ["key"] = "second", ["name"] = "Second chosen customer" });
        mapping["assignments"]![1]!["customerKey"] = "second";
        string original = project.ToJsonString(); byte[] originalBytes = Bytes(project);

        var archive = Prepare(project, mapping);
        Assert.Equal(original, project.ToJsonString());
        Assert.Equal(originalBytes, Bytes(project));
        Assert.Equal(2, archive["customers"]!.AsArray().Count);
        foreach (var customer in archive["customers"]!.AsArray())
        {
            var inventory = customer!["inventory"]!.AsObject();
            Assert.Single(inventory["racks"]!.AsArray()); Assert.Single(inventory["devices"]!.AsArray());
            Assert.Equal(2, inventory["ports"]!.AsArray().Count); Assert.Single(inventory["connections"]!.AsArray());
            var properties = inventory["racks"]![0]!["properties"]!.AsObject();
            Assert.False(properties.ContainsKey("rc9ProjectExport"));
            Assert.False(properties.ContainsKey("rc9PreservedSourceFields"));
        }
        foreach (var current in new[] { archive, Prepare(archive) })
            foreach (string globalValue in new[] { "private-client-A", "private-client-B", "private-site-A", "clientMeta", "Locations", "changeLog", "projectMetadata" })
                Assert.DoesNotContain(globalValue, current.ToJsonString());
    }

    [Theory]
    [InlineData("racks")]
    [InlineData("devices")]
    [InlineData("ports")]
    [InlineData("connections")]
    public void OriginalIdCollisionPreservesTheEntireUnknownFieldObjectBeforeWritingTheCompatibilityAlias(string collection)
    {
        var project = Project(Rack()); var source = SourceRow(project, collection);
        var unknown = new JsonObject
        {
            ["rc9OriginalId"] = new JsonObject { ["userValue"] = "原本", ["literalUuid"] = LiteralUuid },
            ["custom"] = new JsonArray(null, "port-a", new JsonObject { ["empty"] = null }),
            ["rc9PreservedSourceFields"] = new JsonObject { ["userBackup"] = new JsonArray("older", null) }
        };
        foreach (var pair in unknown) source[pair.Key] = pair.Value?.DeepClone();
        string original = project.ToJsonString(); string sourceId = source["id"]!.GetValue<string>();

        var properties = Inventory(Prepare(project))[collection]![0]!["properties"]!.AsObject();
        Assert.Equal(sourceId, properties["rc9OriginalId"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(unknown, properties["rc9PreservedSourceFields"]));
        Assert.True(JsonNode.DeepEquals(unknown["custom"], properties["custom"]));
        Assert.Equal(original, project.ToJsonString());
    }

    [Fact]
    public void UserProjectExportAndBackupFieldsRemainLocalDataWithoutCapturingGlobalMetadata()
    {
        var rack = Rack();
        var unknown = new JsonObject
        {
            ["rc9ProjectExport"] = new JsonArray("user supplied metadata", null, new JsonObject { ["value"] = LiteralUuid }),
            ["rc9PreservedSourceFields"] = new JsonObject { ["rc9PreservedSourceFields"] = "user supplied backup name" },
            ["custom"] = "Keep me", ["rackclickLocation"] = new JsonObject { ["client"] = "Source customer", ["extra"] = null }
        };
        foreach (var pair in unknown) rack[pair.Key] = pair.Value?.DeepClone();
        var project = Project(rack); project["globalNull"] = null;
        project["clientMeta"] = new JsonObject { ["private-client-A"] = "First global customer", ["private-client-B"] = "Second global customer" };
        project["changeLog"] = new JsonArray(new JsonObject { ["private-client-B"] = new JsonArray("private-client-A", null) });

        var archive = Prepare(project); var properties = Inventory(archive)["racks"]![0]!["properties"]!.AsObject();
        Assert.True(JsonNode.DeepEquals(unknown["rc9ProjectExport"], properties["rc9ProjectExport"]));
        Assert.True(JsonNode.DeepEquals(unknown["rc9PreservedSourceFields"], properties["rc9PreservedSourceFields"]));
        Assert.Equal("user supplied backup name", properties["rc9PreservedSourceFields"]!["rc9PreservedSourceFields"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(unknown["rackclickLocation"], properties["rackclickLocation"]));
        foreach (string globalValue in new[] { "private-client-A", "private-client-B", "clientMeta", "changeLog", "globalNull" })
            Assert.DoesNotContain(globalValue, archive.ToJsonString());
    }

    [Fact]
    public void NullOriginalIdCollisionIsPreservedAsAnExplicitNull()
    {
        var project = Project(Rack()); var source = SourceRow(project, "ports");
        source["rc9OriginalId"] = null; source["custom"] = "Custom value";
        var properties = Inventory(Prepare(project))["ports"]![0]!["properties"]!.AsObject();
        Assert.Equal(LiteralUuid, properties["rc9OriginalId"]!.GetValue<string>());
        var backup = properties["rc9PreservedSourceFields"]!.AsObject();
        Assert.True(backup.ContainsKey("rc9OriginalId")); Assert.Null(backup["rc9OriginalId"]);
        Assert.Equal("Custom value", backup["custom"]!.GetValue<string>());
    }

    [Fact]
    public void RackLocationHintIsPreservedAsDataWhileTheExplicitMappingDeterminesTheHierarchy()
    {
        var project = Project(Rack());
        var hint = new JsonObject { ["client"] = "Hint customer", ["site"] = "Hint site", ["building"] = "Hint building",
            ["room"] = "Hint room", ["nested"] = new JsonArray("literal", null), ["unknown"] = null };
        project["racks"]![0]!["rackclickLocation"] = hint.DeepClone();
        var inventory = Inventory(Prepare(project));
        Assert.True(JsonNode.DeepEquals(hint, inventory["racks"]![0]!["properties"]!["rackclickLocation"]));
        Assert.Equal("Chosen site", inventory["sites"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("Chosen building", inventory["buildings"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("Chosen room", inventory["rooms"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("Chosen rack", inventory["racks"]![0]!["name"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("original-id")]
    [InlineData("existing-backup")]
    public void PropertiesLimitIncludesAllProvenanceAndRejectsOversizeWithoutMutatingSourceOrMapping(string variant)
    {
        var project = Project(Rack()); var rack = SourceRow(project, "racks");
        rack["rc9OriginalId"] = "user alias";
        if (variant == "original-id") rack["localText"] = new string('y', 4100);
        else
        {
            rack["rc9PreservedSourceFields"] = new JsonObject { ["userText"] = new string('y', 4100) };
            // The old backup survives once inside the replacement; another local field is duplicated by the full snapshot.
            rack["localText"] = new string('z', 2050);
        }
        var sourceProperties = new JsonObject();
        foreach (string field in new[] { "rc9OriginalId", "rc9PreservedSourceFields", "localText" })
            if (rack.ContainsKey(field)) sourceProperties[field] = rack[field]?.DeepClone();
        Assert.InRange(Encoding.UTF8.GetByteCount(sourceProperties.ToJsonString()), 1, 8192);
        var mapping = Map(project); string original = project.ToJsonString(), originalMapping = mapping.ToJsonString();
        byte[] bytes = Bytes(project), originalBytes = bytes.ToArray(); var inspected = Inspect(bytes);
        Assert.Contains(inspected["BlockingCodes"]!.AsArray(), code => code!.GetValue<string>() == "properties_too_large");
        var error = Assert.Throws<DomainError>(() => Invoke("PrepareImportDocument", project, "rc9-project-0.8", Plan, mapping, inspected["Sources"]!.AsArray()));
        Assert.Equal(422, error.Status); Assert.Equal("properties_too_large", error.Code);
        Assert.Equal("import_source_blocked", Assert.Throws<DomainError>(() => Invoke("PrepareImportSource", bytes, Plan, mapping)).Code);
        Assert.Equal(original, project.ToJsonString()); Assert.Equal(originalMapping, mapping.ToJsonString()); Assert.Equal(originalBytes, bytes);
    }

    [Fact]
    public void LargeExistingBackupSurvivesOnceInsideTheFullSnapshotAndRemainsWithinThePropertiesLimit()
    {
        var project = Project(Rack()); var rack = SourceRow(project, "racks");
        var unknown = new JsonObject
        {
            ["rc9OriginalId"] = "user alias",
            ["rc9PreservedSourceFields"] = new JsonObject { ["userText"] = new string('y', 4100) }
        };
        foreach (var pair in unknown) rack[pair.Key] = pair.Value?.DeepClone();
        string original = project.ToJsonString();

        Assert.Empty(Inspect(Bytes(project))["BlockingCodes"]!.AsArray());
        var properties = Inventory(Prepare(project))["racks"]![0]!["properties"]!.AsObject();
        Assert.Equal("rack-a", properties["rc9OriginalId"]!.GetValue<string>());
        Assert.True(JsonNode.DeepEquals(unknown, properties["rc9PreservedSourceFields"]));
        Assert.Equal(new string('y', 4100), properties["rc9PreservedSourceFields"]!["rc9PreservedSourceFields"]!["userText"]!.GetValue<string>());
        Assert.InRange(Encoding.UTF8.GetByteCount(properties.ToJsonString()), 1, 8192);
        Assert.Equal(original, project.ToJsonString());
    }

    [Theory]
    [InlineData("project")]
    [InlineData("0.8-rack")]
    [InlineData("legacy")]
    public void OrdinaryRowsKeepTheirCompatibilityAliasesAndDoNotAcquireUnnecessaryBackups(string variant)
    {
        var rack = Rack(); rack["custom"] = new JsonObject { ["literalUuid"] = LiteralUuid, ["nothing"] = null };
        JsonObject source;
        if (variant == "project") source = Project(rack);
        else
        {
            source = new JsonObject { ["note"] = "Exported rack", ["rackSize"] = 24, ["devs"] = rack["devs"]!.DeepClone(),
                ["conns"] = rack["conns"]!.DeepClone(), ["custom"] = rack["custom"]!.DeepClone() };
            if (variant == "0.8-rack") source["version"] = variant;
        }
        var inventory = Inventory(Prepare(source));
        foreach (string collection in new[] { "racks", "devices", "ports", "connections" })
            foreach (var row in inventory[collection]!.AsArray())
            {
                var properties = row!["properties"]!.AsObject();
                Assert.False(properties.ContainsKey("rc9PreservedSourceFields"));
                Assert.False(properties.ContainsKey("devs")); Assert.False(properties.ContainsKey("ports")); Assert.False(properties.ContainsKey("conns"));
                Assert.NotNull(properties["rc9OriginalId"]);
            }
        var rackProperties = inventory["racks"]![0]!["properties"]!.AsObject();
        var custom = variant == "project" ? rackProperties["custom"] : rackProperties["rc9RackExport"]!["custom"];
        Assert.True(JsonNode.DeepEquals(rack["custom"], custom));
        Assert.False(rackProperties.ContainsKey("rc9ProjectExport"));
    }

    [Fact]
    public void AnUncollidedUserBackupKeyIsKeptAsOrdinaryData()
    {
        var project = Project(Rack()); var backup = new JsonArray("user data", null, LiteralUuid);
        SourceRow(project, "devices")["rc9PreservedSourceFields"] = backup.DeepClone();
        var properties = Inventory(Prepare(project))["devices"]![0]!["properties"]!.AsObject();
        Assert.True(JsonNode.DeepEquals(backup, properties["rc9PreservedSourceFields"]));
    }

    [Fact]
    public void AnEmptyProjectRemainsExplicitlyBlockedInsteadOfCommittingMetadataWithoutARack()
    {
        var project = Project(); project["projectMetadata"] = new JsonObject { ["literalUuid"] = LiteralUuid };
        Assert.Contains(Inspect(Bytes(project))["BlockingCodes"]!.AsArray(), code => code!.GetValue<string>() == "import_source_empty");
        Assert.Equal("import_source_blocked", Assert.Throws<DomainError>(() => Prepare(project)).Code);
    }
}

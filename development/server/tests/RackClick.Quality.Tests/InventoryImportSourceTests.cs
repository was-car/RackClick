using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryImportSourceTests
{
    private static readonly Guid Plan = Guid.Parse("e8d34365-67cc-4269-ad34-183ff10975f5");
    private static object Invoke(string method, params object[] arguments)
    {
        var entry = typeof(InventoryStore).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(entry);
        try { return entry.Invoke(null, arguments)!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    private static object Field(object value, string name) => value.GetType().GetProperty(name)!.GetValue(value)!;
    private static JsonObject Inspect(byte[] bytes) => JsonSerializer.SerializeToNode(Invoke("InspectImportSource", bytes))!.AsObject();
    private static (JsonObject Archive, JsonArray Customers, JsonArray Identities) Prepare(JsonObject root, JsonObject? mapping = null, Guid? plan = null)
    {
        var prepared = Invoke("PrepareImportSource", Bytes(root), plan ?? Plan, mapping ?? Map());
        var archive = Field(prepared, "Archive");
        return (JsonNode.Parse((byte[])Field(archive, "Bytes"))!.AsObject(), (JsonArray)Field(prepared, "CustomerPlan"), (JsonArray)Field(prepared, "IdentityMap"));
    }
    private static byte[] Bytes(JsonObject root) => Encoding.UTF8.GetBytes(root.ToJsonString());
    private static JsonArray Codes(JsonObject result) => result["BlockingCodes"]!.AsArray();
    private static JsonObject Map(params string[] sources) => new()
    {
        ["customers"] = new JsonArray(new JsonObject { ["key"]="a", ["name"]="Destination" }),
        ["assignments"] = new JsonArray((sources.Length==0 ? ["rc9rack:0"] : sources).Select(key=>(JsonNode)new JsonObject
        { ["sourceKey"]=key,["customerKey"]="a",["site"]="Site",["building"]="Building",["room"]="Room",["rackName"]="Rack" }).ToArray())
    };
    private static JsonObject Rack() => new()
    {
        ["version"]="0.8-rack",["note"]="Source rack",["rackSize"]=24,
        ["devs"]=new JsonArray(new JsonObject
        {
            ["id"]="device-a",["name"]="Switch",["u"]=1,["custom"]=new JsonObject { ["literalId"]="port-a" },
            ["ports"]=new JsonArray(new JsonObject { ["id"]="port-a",["type"]="rj45_poe",["gn"]=1 },
                new JsonObject { ["id"]="port-b",["type"]="rj45",["gn"]=2 })
        }),["conns"]=new JsonArray(new JsonObject { ["id"]="cable-a",["fd"]="device-a",["td"]="device-a",["fp"]="port-a",["tp"]="port-b",["note"]="port-a" })
    };

    [Fact]
    public void ClassificationDistinguishesProjectRackLegacyAndNeverThrowsForBadSources()
    {
        var rack = Rack();
        Assert.Equal("rc9-rack-0.8-rack", Inspect(Bytes(rack))["Format"]!.GetValue<string>());
        rack.Remove("version");
        Assert.Equal("rc9-rack-legacy", Inspect(Bytes(rack))["Format"]!.GetValue<string>());
        var project = new JsonObject { ["version"]="0.8",["racks"]=new JsonArray(),["crossConns"]=new JsonArray() };
        Assert.Equal("rc9-project-0.8", Inspect(Bytes(project))["Format"]!.GetValue<string>());
        foreach (var bytes in new[] { Encoding.UTF8.GetBytes("SELECT * FROM app_user;"), Encoding.UTF8.GetBytes("{bad"), Encoding.UTF8.GetBytes("{\"version\":\"0.9\",\"devs\":[]}"), Encoding.UTF8.GetBytes("{\"version\":\"0.8\",\"version\":\"0.8\"}") })
            Assert.NotEmpty(Codes(Inspect(bytes)));
    }

    [Fact]
    public void Rc9ConversionPreservesDataDefaultsAndDeterministicPlanScopedIds()
    {
        var original=Rack(); var unchanged=original.ToJsonString();
        var first=Prepare(original); var replay=Prepare(original); var another=Prepare(original,plan:Guid.NewGuid());
        Assert.Equal(unchanged,original.ToJsonString());
        Assert.Equal(first.Archive.ToJsonString(),replay.Archive.ToJsonString());
        Assert.NotEqual(first.Customers[0]!["id"]!.GetValue<string>(),another.Customers[0]!["id"]!.GetValue<string>());
        var inventory=first.Archive["customers"]![0]!["inventory"]!;
        var device=inventory["devices"]![0]!; var port=inventory["ports"]![0]!;
        Assert.True(port["poe"]!.GetValue<bool>());Assert.Equal("auto",port["face"]!.GetValue<string>());
        Assert.Equal("unspecified",port["powerRole"]!.GetValue<string>());Assert.Null(device["hardwareProfileKey"]);
        Assert.Equal("device-a",device["properties"]!["rc9OriginalId"]!.GetValue<string>());
        Assert.Equal("port-a",device["properties"]!["custom"]!["literalId"]!.GetValue<string>());
        Assert.Equal("port-a",inventory["connections"]![0]!["note"]!.GetValue<string>());
        Assert.Single(inventory["portGroups"]!.AsArray());
        Assert.Equal("Rack",inventory["racks"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("port-a",first.Identities.Single(row=>row!["kind"]!.GetValue<string>()=="ports" && row["sourceId"]!.GetValue<string>()=="port-a")!["sourceId"]!.GetValue<string>());
    }

    [Fact]
    public void ExplicitCustomerKeysKeepHomonymsSeparateAndAssignmentsMustCoverExactlyOnce()
    {
        var one=Rack(); one.Remove("version");one["id"]="rack-a";one["name"]="A";one["size"]=24;
        var two=(JsonObject)one.DeepClone();two["id"]="rack-b";two["devs"]=new JsonArray();two["conns"]=new JsonArray();
        var project=new JsonObject { ["version"]="0.8",["racks"]=new JsonArray(one,two),["crossConns"]=new JsonArray() };
        var map=Map("rc9rack:0","rc9rack:1");
        map["customers"]!.AsArray().Add(new JsonObject { ["key"]="b",["name"]="Destination" });
        map["assignments"]![1]!["customerKey"]="b";
        var result=Prepare(project,map);
        Assert.Equal(2,result.Customers.Count);Assert.NotEqual(result.Customers[0]!["id"]!.GetValue<string>(),result.Customers[1]!["id"]!.GetValue<string>());
        map["assignments"]!.AsArray().RemoveAt(1);
        Assert.Equal("import_mapping_invalid",Assert.Throws<DomainError>(()=>Prepare(project,map)).Code);
    }

    [Fact]
    public void CollisionDiagnosticsCoverEveryOccupiedPortWithoutDroppingLinks()
    {
        var rack=Rack();var connection=(JsonObject)rack["conns"]![0]!.DeepClone();connection["id"]="cable-b";rack["conns"]!.AsArray().Add(connection);
        var result=Inspect(Bytes(rack));Assert.Contains(Codes(result),n=>n!.GetValue<string>()=="import_connection_occupied");
        var findings=result["Sources"]![0]!["findings"]!.AsArray();
        Assert.Equal(2,findings.Count(n=>n!["code"]!.GetValue<string>()=="import_connection_occupied"));
        Assert.Equal("import_source_blocked",Assert.Throws<DomainError>(()=>Prepare(rack)).Code);
        Assert.Equal(2,rack["conns"]!.AsArray().Count);
    }

    [Fact]
    public void AmbiguousGroupNumbersOwnersAndCrossCustomerLinksAreRejected()
    {
        var rack=Rack();rack["devs"]![0]!["ports"]![1]!["gn"]=1;
        Assert.Throws<DomainError>(()=>Prepare(rack));
        rack=Rack();rack["conns"]![0]!["fd"]="somebody-else";
        Assert.Throws<DomainError>(()=>Prepare(rack));
    }

    [Fact]
    public void ExplicitGroupsNeverUseGnAsIdentity()
    {
        var rack=Rack();rack["devs"]![0]!["ports"]![0]!["groupId"]="group-a";
        rack["devs"]![0]!["ports"]![1]!["groupId"]="group-b";
        rack["devs"]![0]!["ports"]![1]!["gn"]=1;
        Assert.Equal(2,Prepare(rack).Archive["customers"]![0]!["inventory"]!["portGroups"]!.AsArray().Count);
    }

    [Fact]
    public void NativeTopologyReferencesAreRemappedButUnknownPropertiesRemainLiteral()
    {
        var converted=Prepare(Rack()).Archive;
        converted["formatVersion"]=2;converted["schemaVersion"]=51;converted["features"]=new JsonArray("internalTopologyV1");
        var customer=converted["customers"]![0]!;var inventory=customer["inventory"]!;
        var originalPort=inventory["ports"]![0]!["id"]!.GetValue<string>();
        inventory["devices"]![0]!["properties"]!["literal"]=originalPort;
        inventory["devices"]![0]!["properties"]!["rackclickInternalTopologyV1"]=new JsonObject { ["version"]=1,["nodes"]=new JsonArray(new JsonObject
        { ["id"]=Guid.NewGuid().ToString(),["kind"]="data",["name"]="pass",["source"]="manual",["ports"]=new JsonArray(originalPort,inventory["ports"]![1]!["id"]!.GetValue<string>()) }) };
        var key="nativecustomer:"+customer["id"]!.GetValue<string>();var mapping=Map(key);
        mapping["assignments"]=new JsonArray(new JsonObject { ["sourceKey"]=key,["customerKey"]="a" });
        var result=Prepare(converted,mapping);var destination=result.Archive["customers"]![0]!["inventory"]!;
        Assert.NotEqual(originalPort,destination["ports"]![0]!["id"]!.GetValue<string>());
        Assert.Equal(originalPort,destination["devices"]![0]!["properties"]!["literal"]!.GetValue<string>());
        Assert.Equal(destination["ports"]![0]!["id"]!.GetValue<string>(),destination["devices"]![0]!["properties"]!["rackclickInternalTopologyV1"]!["nodes"]![0]!["ports"]![0]!.GetValue<string>());
        Assert.Contains(result.Identities,row=>row!["kind"]!.GetValue<string>()=="topologyNodes");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void NativeCustomerExportsRequireClosedScopeAndRemapOriginalCustomerIdentity(int version)
    {
        // The source is an export from an earlier import, with its own operation UUID.
        var archive=Prepare(Rack(),plan:Guid.Parse("550cdf25-9a97-46a6-9743-72defbc7c852")).Archive;var customer=archive["customers"]![0]!;
        string original=customer["id"]!.GetValue<string>();string key="nativecustomer:"+original;
        var single=new JsonObject { ["formatVersion"]=version,["kind"]="RackClickInventory",["scope"]="customer",
            ["customerId"]=original,["revision"]=4,["inventory"]=customer["inventory"]!.DeepClone() };
        if(version==2)single["features"]=new JsonArray("internalTopologyV1");
        var mapping=Map(key);mapping["assignments"]=new JsonArray(new JsonObject { ["sourceKey"]=key,["customerKey"]="a" });
        Assert.Empty(Codes(Inspect(Bytes(single))));
        var result=Prepare(single,mapping);
        Assert.Equal(version,result.Archive["formatVersion"]!.GetValue<int>());
        Assert.NotEqual(original,result.Customers[0]!["id"]!.GetValue<string>());
        Assert.Contains(result.Identities,row=>row!["kind"]!.GetValue<string>()=="customers" && row["sourceId"]!.GetValue<string>()==original
            && row["targetId"]!.GetValue<string>()==result.Customers[0]!["id"]!.GetValue<string>());
        single["scope"]="systemhaus";Assert.NotEmpty(Codes(Inspect(Bytes(single))));
        single["scope"]="customer";single["users"]=new JsonArray();Assert.NotEmpty(Codes(Inspect(Bytes(single))));
    }

    [Fact]
    public void NativeCollisionDiagnosticsListEveryOriginalPortAndEveryConnection()
    {
        var archive=Prepare(Rack()).Archive;var inventory=archive["customers"]![0]!["inventory"]!;
        var copy=inventory["connections"]![0]!.DeepClone();copy["id"]=Guid.NewGuid().ToString();inventory["connections"]!.AsArray().Add(copy);
        var result=Inspect(Bytes(archive));Assert.Contains(Codes(result),n=>n!.GetValue<string>()=="import_connection_occupied");
        var findings=result["Sources"]![0]!["findings"]!.AsArray();Assert.Equal(2,findings.Count);
        foreach(var finding in findings)Assert.Equal(2,finding!["connectionIds"]!.AsArray().Count);
        Assert.Equal(2,inventory["connections"]!.AsArray().Count);
    }

    [Fact]
    public void CrossRackReferencesFollowChosenCustomerKeysAndNeverNames()
    {
        JsonObject ProjectRack(string rackId,string deviceId,string a,string b)
        {
            var rack=Rack();rack.Remove("version");rack["id"]=rackId;rack["name"]="Rack";rack["size"]=24;rack["conns"]=new JsonArray();
            rack["devs"]![0]!["id"]=deviceId;rack["devs"]![0]!["ports"]![0]!["id"]=a;rack["devs"]![0]!["ports"]![1]!["id"]=b;return rack;
        }
        var project=new JsonObject { ["version"]="0.8",["racks"]=new JsonArray(ProjectRack("rack-a","device-a","port-a","port-b"),ProjectRack("rack-b","device-b","port-c","port-d")),
            ["crossConns"]=new JsonArray(new JsonObject { ["id"]="cross",["fd"]="device-a",["td"]="device-b",["fp"]="port-a",["tp"]="port-c",["rackFrom"]="rack-a",["rackTo"]="rack-b" }) };
        var mapping=Map("rc9rack:0","rc9rack:1");
        Assert.Single(Prepare(project,mapping).Archive["customers"]![0]!["inventory"]!["connections"]!.AsArray());
        mapping["customers"]!.AsArray().Add(new JsonObject { ["key"]="b",["name"]="Destination" });mapping["assignments"]![1]!["customerKey"]="b";
        Assert.Equal("import_connection_cross_customer",Assert.Throws<DomainError>(()=>Prepare(project,mapping)).Code);
    }

    [Fact]
    public void SuppliedNullAttributesAndUnrecognizedGroupDefinitionsAreBlocked()
    {
        foreach(string field in new[]{"poe","status","rackclickFace","label"})
        {
            var rack=Rack();rack["devs"]![0]!["ports"]![0]![field]=null;
            Assert.NotEmpty(Codes(Inspect(Bytes(rack))));Assert.Equal("import_source_blocked",Assert.Throws<DomainError>(()=>Prepare(rack)).Code);
        }
        var groups=Rack();groups["devs"]![0]!["groups"]=new JsonArray();Assert.NotEmpty(Codes(Inspect(Bytes(groups))));
        var mapping=Map();mapping["customers"]![0]!["key"]="unsafe key";mapping["assignments"]![0]!["customerKey"]="unsafe key";
        Assert.Equal("import_mapping_invalid",Assert.Throws<DomainError>(()=>Prepare(Rack(),mapping)).Code);
    }

    [Fact]
    public void OpaqueSourceIdentifiersAreNeverTrimmedOrCaseFolded()
    {
        var rack=Rack();rack["devs"]![0]!["id"]=" device-a ";rack["conns"]![0]!["fd"]=" device-a ";rack["conns"]![0]!["td"]=" device-a ";
        rack["devs"]![0]!["ports"]![0]!["id"]=" port-a ";rack["conns"]![0]!["fp"]=" port-a ";
        rack["devs"]![0]!["ports"]![0]!["groupId"]=" group-a ";rack["devs"]![0]!["ports"]![1]!["groupId"]="group-a";rack["devs"]![0]!["ports"]![1]!["gn"]=1;
        var result=Prepare(rack);Assert.Equal(2,result.Archive["customers"]![0]!["inventory"]!["portGroups"]!.AsArray().Count);
        Assert.Contains(result.Identities,row=>row!["kind"]!.GetValue<string>()=="devices" && row["sourceId"]!.GetValue<string>()==" device-a ");
        Assert.Contains(result.Identities,row=>row!["kind"]!.GetValue<string>()=="ports" && row["sourceId"]!.GetValue<string>()==" port-a ");
    }

    [Fact]
    public void NativeCustomersCannotBeMergedEvenWithExplicitMatchingDestinationKey()
    {
        JsonObject Customer()
        {
            var inventory=new JsonObject();foreach(string collection in new[]{"sites","buildings","rooms","racks","devices","portGroups","ports","connections"})inventory[collection]=new JsonArray();
            return new JsonObject { ["id"]=Guid.NewGuid().ToString(),["name"]="Same name",["revision"]=1,["inventory"]=inventory };
        }
        var first=Customer();var second=Customer();string firstKey="nativecustomer:"+first["id"]!.GetValue<string>(),secondKey="nativecustomer:"+second["id"]!.GetValue<string>();
        var archive=new JsonObject { ["formatVersion"]=1,["kind"]="RackClickInventoryBackup",["schemaVersion"]=48,["createdAt"]="2026-12-01T00:00:00Z",["customers"]=new JsonArray(first,second) };
        var mapping=Map();mapping["assignments"]=new JsonArray(new JsonObject { ["sourceKey"]=firstKey,["customerKey"]="a" },new JsonObject { ["sourceKey"]=secondKey,["customerKey"]="a" });
        Assert.Empty(Codes(Inspect(Bytes(archive))));
        Assert.Equal("import_mapping_invalid",Assert.Throws<DomainError>(()=>Prepare(archive,mapping)).Code);
        mapping["customers"]!.AsArray().Add(new JsonObject { ["key"]="b",["name"]="Destination" });mapping["assignments"]![1]!["customerKey"]="b";
        Assert.Equal(2,Prepare(archive,mapping).Customers.Count);
    }

    [Fact]
    public void IdentityMapRejectsOverflowBeforeAddingAndExistingIdentityStillReplaysAtLimit()
    {
        var buildType=typeof(InventoryStore).GetNestedType("ImportBuild",BindingFlags.NonPublic);Assert.NotNull(buildType);
        var build=Activator.CreateInstance(buildType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[Plan],null)!;
        var map=(JsonArray)buildType.GetProperty("IdentityMap",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(build)!;
        var identity=buildType.GetMethod("Identity",BindingFlags.Instance|BindingFlags.NonPublic)!;
        // Only the projection boundary is under test: no 100k inventory fixtures, DB rows or actual topology are generated.
        for(int i=0;i<99999;i++)map.Add((JsonNode?)null);
        var last=identity.Invoke(build,["ports","rc9rack:0","last"]);
        Assert.Equal(100000,map.Count);Assert.Equal(last,identity.Invoke(build,["ports","rc9rack:0","last"]));
        var exception=Assert.Throws<TargetInvocationException>(()=>identity.Invoke(build,["ports","rc9rack:0","overflow"]));
        var error=Assert.IsType<DomainError>(exception.InnerException);Assert.Equal(422,error.Status);Assert.Equal("import_mapping_too_large",error.Code);
        Assert.Equal(100000,map.Count);
    }

    [Fact]
    public void BomIsAcceptedOnlyAtStartAndOriginalBytesRemainUnchanged()
    {
        byte[] prefix=[0xef,0xbb,0xbf];byte[] json=Encoding.UTF8.GetBytes(" \r\n"+Rack().ToJsonString()+"\t\n");
        byte[] uploaded=[..prefix,..json];byte[] original=uploaded.ToArray();
        Assert.Empty(Codes(Inspect(uploaded)));
        var prepared=Invoke("PrepareImportSource",uploaded,Plan,Map());Assert.NotNull(prepared);
        Assert.Equal(original,uploaded);
        Assert.NotEmpty(Codes(Inspect([32,..prefix,..json])));
        Assert.NotEmpty(Codes(Inspect([..prefix,..prefix,..json])));
    }
}

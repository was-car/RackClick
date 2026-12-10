using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryClientImportTests
{
    private static readonly Guid Target = Guid.Parse("83b29d60-ef89-4ee3-b7d7-a64b383e3102");
    private static readonly Guid Plan = Guid.Parse("0e886d70-a76d-47ea-98e1-9af7a594e3e3");
    private static object Project(byte[] bytes, Guid stage, string mode, JsonObject mapping)
    {
        var method = typeof(InventoryStore).GetMethod("ProjectClientImportSource", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);
        try { return method.Invoke(null, [bytes, Plan, stage, Target, mode, mapping])!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    private static object Field(object value, string name) => value.GetType().GetProperty(name)!.GetValue(value)!;
    private static JsonObject Archive(object result) => JsonNode.Parse((byte[])Field(Field(result, "Archive"), "Bytes"))!.AsObject();
    private static JsonObject Mapping(string source = "rc9rack:0", bool native = false) => new()
    {
        ["customers"] = new JsonArray(new JsonObject { ["key"] = "destination", ["name"] = "Explicit mapping" }),
        ["assignments"] = new JsonArray(native ? new JsonObject { ["sourceKey"] = source, ["customerKey"] = "destination" }
            : new JsonObject { ["sourceKey"] = source, ["customerKey"] = "destination", ["site"] = "Site", ["building"] = "Building", ["room"] = "Room", ["rackName"] = "Rack" })
    };
    private static byte[] Rack() => JsonSerializer.SerializeToUtf8Bytes(new
    {
        version = "0.8-rack", note = "Same rack", rackSize = 24,
        devs = new[] { new { id = "same-device", name = "Switch", u = 1,
            ports = new[] { new { id = "same-port", type = "rj45", gn = 1 } } } }, conns = Array.Empty<object>()
    });

    [Fact]
    public void SameLegacyIdentifiersInSeparateFilesHaveSeparateNamespacesUnderExplicitTarget()
    {
        Guid firstStage = Guid.NewGuid(), secondStage = Guid.NewGuid();
        var first = Project(Rack(), firstStage, "append", Mapping());
        var replay = Project(Rack(), firstStage, "append", Mapping());
        var second = Project(Rack(), secondStage, "append", Mapping());
        var a = Archive(first); var b = Archive(second);
        Assert.Equal(a.ToJsonString(), Archive(replay).ToJsonString());
        Assert.Equal(Target.ToString("D"), a["customers"]![0]!["id"]!.GetValue<string>());
        Assert.NotEqual(a["customers"]![0]!["inventory"]!["ports"]![0]!["id"]!.GetValue<string>(),
            b["customers"]![0]!["inventory"]!["ports"]![0]!["id"]!.GetValue<string>());
        var identities = (JsonArray)Field(first, "IdentityMap");
        Assert.All(identities, row => Assert.Equal(firstStage.ToString("D"), row!["stageId"]!.GetValue<string>()));
    }

    [Fact]
    public void SameTargetNativeReplacePreservesIdsWhileAppendCreatesFreshIds()
    {
        var original = Archive(Project(Rack(), Guid.NewGuid(), "append", Mapping()));
        var customer = original["customers"]![0]!.AsObject();
        customer["revision"] = 1;
        string source = "nativecustomer:" + Target.ToString("D");
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(original);
        var replace = Archive(Project(bytes, Guid.NewGuid(), "replace", Mapping(source, true)));
        var append = Archive(Project(bytes, Guid.NewGuid(), "append", Mapping(source, true)));
        string originalPort = customer["inventory"]!["ports"]![0]!["id"]!.GetValue<string>();
        Assert.Equal(originalPort, replace["customers"]![0]!["inventory"]!["ports"]![0]!["id"]!.GetValue<string>());
        Assert.NotEqual(originalPort, append["customers"]![0]!["inventory"]!["ports"]![0]!["id"]!.GetValue<string>());
    }

    [Fact]
    public void ScopedNativeAppendAndLegacyReplaceKeepProfileWhileVersionThreeReplacesIt()
    {
        var source=Archive(Project(Rack(),Guid.NewGuid(),"append",Mapping()));
        var mapping=Mapping("nativecustomer:"+Target.ToString("D"),true);
        JsonNode? Profile(string mode) => Archive(Project(JsonSerializer.SerializeToUtf8Bytes(source),Guid.NewGuid(),mode,mapping))["customers"]![0]!["documentProfile"];
        Assert.Null(Profile("replace"));
        var profile=new JsonObject{["technician"]="Literal",["projectTitle"]="",["notes"]="",["logoPngBase64"]=null};
        source["formatVersion"]=3;source["schemaVersion"]=52;source["features"]=new JsonArray("customerDocumentProfileV1");
        source["customers"]![0]!["documentProfile"]=profile;
        Assert.Null(Profile("append"));Assert.True(JsonNode.DeepEquals(profile,Profile("replace")));
        source["features"]=new JsonArray("customerDocumentProfileV1","unknown");
        Assert.Throws<RackClick.Domain.DomainError>(()=>Profile("replace"));
    }
}

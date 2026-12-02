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

public sealed class InventoryRackJsonExportTests
{
    private static readonly Guid Customer = G(1);
    private static readonly Guid Rack = G(2);
    private static Guid G(int n) => Guid.Parse($"00000000-0000-4000-8000-{n:D12}");
    private static string Id(int n) => G(n).ToString("D");
    private static readonly string[] Collections = ["sites","buildings","rooms","racks","devices","portGroups","ports","connections"];
    private static object Invoke(string method, params object?[] args)
    {
        var target = typeof(InventoryStore).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(target);
        try { return target.Invoke(null, args)!; }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    private static JsonObject Project(JsonObject snapshot, Guid? rack = null)
    {
        object?[] args = [Customer, rack ?? Rack, 4L, snapshot.ToJsonString(), 0];
        var bytes = (byte[])Invoke("BuildInventoryRackJson", args);
        var document = JsonNode.Parse(bytes)!.AsObject();
        Assert.Equal(document["inventory"]!.AsObject().Sum(p => p.Value!.AsArray().Count), (int)args[4]!);
        Assert.False(bytes.AsSpan().StartsWith(new byte[]{0xef,0xbb,0xbf}));
        return document;
    }
    private static JsonObject RackRow(int id, int? room = null) => new()
    { ["id"]=Id(id),["roomId"]=room is null?null:Id(room.Value),["name"]="Rack Ω <img>",["location"]="literal",["sizeU"]=24,["properties"]=new JsonObject{["unknown"]=new JsonArray("literal",7)} };
    private static JsonObject Device(int id, int? rack, int? room = null, int? parent = null) => new()
    { ["id"]=Id(id),["kind"]=rack is null?"endDevice":"rackEquipment",["rackId"]=rack is null?null:Id(rack.Value),["roomId"]=room is null?null:Id(room.Value),["name"]="Device "+id,["sizeU"]=rack is null?null:1,["sortOrder"]=id,["poeBudget"]=null,["hardwareProfileKey"]=null,["mountParentId"]=parent is null?null:Id(parent.Value),["mountSlotKey"]=parent is null?null:"main",["properties"]=new JsonObject() };
    private static JsonObject Group(int id, int device) => new()
    { ["id"]=Id(id),["deviceId"]=Id(device),["type"]="rj45",["name"]="LAN",["prefix"]="P",["sortOrder"]=0 };
    private static JsonObject Port(int id,int device,int group) => new()
    { ["id"]=Id(id),["deviceId"]=Id(device),["groupId"]=Id(group),["type"]="rj45",["gn"]=1,["sortOrder"]=id,["label"]="Port Ω",["status"]="free",["poe"]=false,["watts"]=null,["color"]=null,["face"]="rear",["powerRole"]="unspecified",["properties"]=new JsonObject{["opaque"]=Id(999)} };
    private static JsonObject Cable(int id,int from,int to) => new()
    { ["id"]=Id(id),["fromPortId"]=Id(from),["toPortId"]=Id(to),["note"]="literal <svg>",["color"]=null,["patch"]="none",["createdAt"]="2026-12-01T00:00:00Z",["properties"]=new JsonObject() };
    private static JsonObject Empty()
    {
        var value = new JsonObject{["customerId"]=Customer.ToString("D"),["revision"]=4};
        foreach (var name in Collections) value[name] = new JsonArray();
        value["racks"]!.AsArray().Add(RackRow(2));
        return value;
    }
    private static JsonObject Network()
    {
        var s=Empty(); s["racks"]![0]!["roomId"]=Id(5);
        s["sites"]!.AsArray().Add(new JsonObject{["id"]=Id(3),["name"]="Site",["properties"]=new JsonObject()});
        s["buildings"]!.AsArray().Add(new JsonObject{["id"]=Id(4),["siteId"]=Id(3),["name"]="Building",["properties"]=new JsonObject()});
        s["rooms"]!.AsArray().Add(new JsonObject{["id"]=Id(5),["buildingId"]=Id(4),["name"]="Room",["properties"]=new JsonObject()});
        s["racks"]!.AsArray().Add(RackRow(6,5)); s["racks"]!.AsArray().Add(RackRow(7,5));
        foreach(var d in new[]{Device(10,2),Device(11,6),Device(12,null,5),Device(13,7)}) s["devices"]!.AsArray().Add(d);
        foreach(var pair in new[]{(20,10),(21,11),(22,12),(23,13),(24,11)})s["portGroups"]!.AsArray().Add(Group(pair.Item1,pair.Item2));
        foreach(var p in new[]{Port(30,10,20),Port(31,11,21),Port(32,12,22),Port(33,13,23),Port(34,11,24)})s["ports"]!.AsArray().Add(p);
        s["connections"]!.AsArray().Add(Cable(40,30,31)); s["connections"]!.AsArray().Add(Cable(41,34,32));
        return s;
    }
    private static string[] IDs(JsonNode doc,string collection) => doc["inventory"]![collection]!.AsArray().Select(x=>x!["id"]!.GetValue<string>()).ToArray();

    [Fact] public void RackComponentIncludesCrossRackRoomAndChainButExcludesDisconnectedObjects()
    {
        var s=Network(); string original=s.ToJsonString(); var d=Project(s);
        Assert.Equal("RackClickInventoryRack",d["kind"]!.GetValue<string>());
        Assert.Equal("rack",d["scope"]!.GetValue<string>()); Assert.Equal("connectedComponentV1",d["closure"]!.GetValue<string>());
        Assert.Equal(Rack.ToString("D"),d["rackId"]!.GetValue<string>());
        Assert.Equal(new[]{Id(10),Id(11),Id(12)},IDs(d,"devices")); Assert.Equal(new[]{Id(2),Id(6)},IDs(d,"racks"));
        Assert.Equal(new[]{Id(40),Id(41)},IDs(d,"connections"));Assert.Equal(4,IDs(d,"ports").Length);
        Assert.Equal(original,s.ToJsonString());
    }
    [Fact] public void EmptyRackRetainsItsHierarchyAndDoesNotIncludeOtherEmptyRacks()
    { var s=Network();s["devices"]=new JsonArray();s["portGroups"]=new JsonArray();s["ports"]=new JsonArray();s["connections"]=new JsonArray();var d=Project(s);Assert.Single(IDs(d,"racks"));Assert.Single(IDs(d,"sites"));Assert.Empty(IDs(d,"devices")); }
    [Fact] public void MountParentsAndChildrenAreClosedEvenWithoutCables()
    {
        var s=Empty();s["devices"]!.AsArray().Add(Device(10,2));s["devices"]!.AsArray().Add(Device(11,2,parent:10));
        var d=Project(s);Assert.Equal(new[]{Id(10),Id(11)},IDs(d,"devices"));Assert.Equal(Id(10),d["inventory"]!["devices"]![1]!["mountParentId"]!.GetValue<string>());
    }
    [Fact] public void KnownFieldsExtensionsAndExportableUuidsRemainByteSemanticData()
    { var s=Network();var d=Project(s);foreach(var name in Collections)foreach(var row in d["inventory"]![name]!.AsArray())Assert.Contains(s[name]!.AsArray(),source=>JsonNode.DeepEquals(source,row));Assert.DoesNotContain("accounts",d.ToJsonString()); }
    [Fact] public void MissingRackFailsWithoutExportingTheWholeCustomer()
    { Assert.Equal("not_found",Assert.Throws<DomainError>(()=>Project(Empty(),G(999))).Code); }
    [Fact] public void SnapshotIdentityAndRevisionMustMatchRequestedSource()
    { var s=Empty();s["customerId"]=Id(99);Assert.Throws<DomainError>(()=>Project(s));s=Empty();s["revision"]=5;Assert.Throws<DomainError>(()=>Project(s)); }
    [Fact] public void DuplicateIdentityRowsAreRejectedInsteadOfChoosingTheFirst()
    { var s=Network();s["ports"]!.AsArray().Add(s["ports"]![0]!.DeepClone());Assert.Throws<DomainError>(()=>Project(s)); }
    [Fact] public void DanglingConnectionAndWrongGroupOwnerAreRejected()
    { var s=Network();s["connections"]![0]!["toPortId"]=Id(999);Assert.Throws<DomainError>(()=>Project(s));s=Network();s["ports"]![0]!["groupId"]=Id(21);Assert.Throws<DomainError>(()=>Project(s)); }
    [Fact] public void MissingMountParentOrHierarchyFailsRatherThanTruncatingDependencies()
    { var s=Network();s["devices"]![0]!["mountParentId"]=Id(999);Assert.Throws<DomainError>(()=>Project(s));s=Network();s["racks"]![0]!["roomId"]=Id(999);Assert.Throws<DomainError>(()=>Project(s)); }
    [Fact] public void NullRowsAndUnknownCollectionsCannotBecomeAConfirmedProjection()
    { var s=Network();s["connections"]!.AsArray().Add((JsonNode?)null);Assert.Throws<DomainError>(()=>Project(s)); }
    [Fact] public void OversizeSourceAndOutputAreRejectedWithoutTruncation()
    {
        object?[] args=[Customer,Rack,4L,new string(' ',32*1024*1024+1),0];Assert.Equal("report_too_large",Assert.Throws<DomainError>(()=>Invoke("BuildInventoryRackJson",args)).Code);
        var s=Network();s["ports"]![0]!["label"]=new string('x',4*1024*1024);Assert.Equal("report_too_large",Assert.Throws<DomainError>(()=>Project(s)).Code);
    }
    [Fact] public void SourceRowBudgetIsCheckedBeforeInspectingOrAllocatingEveryRow()
    { var s=Empty();for(int i=0;i<100001;i++)s["devices"]!.AsArray().Add((JsonNode?)null);Assert.Equal("report_too_large",Assert.Throws<DomainError>(()=>Project(s)).Code); }
    [Fact] public void NativeRackCanBeInspectedButWrongScopeClosureAndRootAreBlocked()
    {
        var d=Project(Empty());var inspection=JsonSerializer.SerializeToNode(Invoke("InspectImportSource",Encoding.UTF8.GetBytes(d.ToJsonString())))!;
        Assert.Empty(inspection["BlockingCodes"]!.AsArray());Assert.Equal("RackClickInventoryRack-v1",inspection["Format"]!.GetValue<string>());
        foreach(var pair in new[]{("scope","customer"),("closure","unknown"),("rackId",Id(999))})
        {var bad=d.DeepClone().AsObject();bad[pair.Item1]=pair.Item2;var found=JsonSerializer.SerializeToNode(Invoke("InspectImportSource",Encoding.UTF8.GetBytes(bad.ToJsonString())))!;Assert.NotEmpty(found["BlockingCodes"]!.AsArray());}
    }
    [Fact] public void StoredRackReceiptValidatesActualBytesHashAndSourceBinding()
    {
        var d=Project(Empty());byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(d);var request=G(70);
        var receipt=new JsonObject{["kind"]="inventoryRackExport",["customerId"]=Customer.ToString(),["rackId"]=Rack.ToString(),["revision"]=4,["requestId"]=request.ToString(),["operationId"]=Id(71),["archive"]=new JsonObject{["format"]="RackClickInventoryRack-v1",["scope"]="rack",["filename"]=$"rackclick-rack-{Rack:D}-r4.json",["contentType"]="application/json; charset=utf-8",["encoding"]="utf-8",["rowCount"]=1,["byteLength"]=bytes.Length,["sha256"]=Convert.ToHexStringLower(SHA256.HashData(bytes)),["contentBase64"]=Convert.ToBase64String(bytes)}};
        Assert.NotNull(Invoke("StoredInventoryRackJsonExport",receipt.ToJsonString(),Customer,Rack,request));
        receipt["archive"]!["sha256"]=new string('0',64);Assert.Equal(404,Assert.Throws<DomainError>(()=>Invoke("StoredInventoryRackJsonExport",receipt.ToJsonString(),Customer,Rack,request)).Status);
    }
    [Fact] public void NativeRackClosureCannotImportAnUnrelatedDisconnectedRack()
    {
        var d=Project(Empty());d["inventory"]!["racks"]!.AsArray().Add(RackRow(6));
        var inspection=JsonSerializer.SerializeToNode(Invoke("InspectImportSource",Encoding.UTF8.GetBytes(d.ToJsonString())))!;
        Assert.NotEmpty(inspection["BlockingCodes"]!.AsArray());
    }
    [Fact] public void StoredReceiptCannotConfirmMissingRequiredRowFieldsEvenWithMatchingHash()
    {
        var d=Project(Empty());var row=d["inventory"]!["racks"]![0]!.AsObject();
        row.Remove("name");row.Remove("sizeU");row.Remove("properties");
        byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(d);var request=G(70);
        var receipt=new JsonObject{["kind"]="inventoryRackExport",["customerId"]=Customer.ToString(),["rackId"]=Rack.ToString(),["revision"]=4,["requestId"]=request.ToString(),["operationId"]=Id(71),["archive"]=new JsonObject{["format"]="RackClickInventoryRack-v1",["scope"]="rack",["filename"]=$"rackclick-rack-{Rack:D}-r4.json",["contentType"]="application/json; charset=utf-8",["encoding"]="utf-8",["rowCount"]=1,["byteLength"]=bytes.Length,["sha256"]=Convert.ToHexStringLower(SHA256.HashData(bytes)),["contentBase64"]=Convert.ToBase64String(bytes)}};
        Assert.Equal(404,Assert.Throws<DomainError>(()=>Invoke("StoredInventoryRackJsonExport",receipt.ToJsonString(),Customer,Rack,request)).Status);
    }
    [Fact] public void StoredNullInventoryOrCollectionIsNotAnUnhandledException()
    {
        foreach (bool whole in new[]{true,false})
        {
            var d=Project(Empty());if(whole)d["inventory"]=null;else d["inventory"]!["connections"]=null;
            byte[] bytes=JsonSerializer.SerializeToUtf8Bytes(d);var request=G(70);
            var receipt=new JsonObject{["kind"]="inventoryRackExport",["customerId"]=Customer.ToString(),["rackId"]=Rack.ToString(),["revision"]=4,["requestId"]=request.ToString(),["operationId"]=Id(71),["archive"]=new JsonObject{["format"]="RackClickInventoryRack-v1",["scope"]="rack",["filename"]=$"rackclick-rack-{Rack:D}-r4.json",["contentType"]="application/json; charset=utf-8",["encoding"]="utf-8",["rowCount"]=1,["byteLength"]=bytes.Length,["sha256"]=Convert.ToHexStringLower(SHA256.HashData(bytes)),["contentBase64"]=Convert.ToBase64String(bytes)}};
            Assert.Equal(404,Assert.Throws<DomainError>(()=>Invoke("StoredInventoryRackJsonExport",receipt.ToJsonString(),Customer,Rack,request)).Status);
        }
    }
}

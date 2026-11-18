using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Closed public transport and digest profile; never authorization.</summary>
public static class CompensationRequestProtocol
{
    public const string DigestProfile="inventory-request-v2-consent";
    public const int OrdinaryBodyBytes=16384,GroupBodyBytes=262144,AcknowledgementBodyBytes=524288;
    private static DomainError Invalid()=>new(422,"compensation_request_invalid");
    public static Guid? ReadConsentReference(IReadOnlyList<string> values)
    {
        if(values is null)throw Invalid();if(values.Count==0)return null;
        if(values.Count!=1||!Guid.TryParseExact(values[0],"D",out var id)||id==Guid.Empty)throw Invalid();return id;
    }
    public static string Digest(Guid house,Guid actor,Guid customer,InventoryCommandRequest request,long expected,Guid consent)
    {
        if(house==Guid.Empty||actor==Guid.Empty||customer==Guid.Empty||consent==Guid.Empty||expected is <1 or long.MaxValue
            ||request.Type is not ("operations.compensate" or "operations.redo"))throw Invalid();
        var payload=InventoryJson.Object(request.Payload);
        if(payload.Count!=1||!payload.ContainsKey("operationId"))throw Invalid();
        _=InventoryJson.Id(payload,"operationId");
        return Secrets.Digest(InventoryJson.Canonical(new JsonObject{["profile"]=DigestProfile,["systemhausId"]=house,
            ["actorId"]=actor,["customerId"]=customer,["type"]=request.Type,["expected"]=expected,
            ["payload"]=payload,["consentId"]=consent})).ToLowerInvariant();
    }
    public static CompensationConsentAcknowledgement ReadAcknowledgement(ReadOnlyMemory<byte> bytes)
    {
        if(bytes.Length>AcknowledgementBodyBytes)throw new DomainError(413,"request_too_large");
        try
        {
            using var doc=JsonDocument.Parse(bytes);var root=doc.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)throw Invalid();
            string[] allowed=["previewId","expectedRevision","acknowledgedImpact","reservedPortIds","acknowledgedReserved"];
            var found=new HashSet<string>(StringComparer.Ordinal);
            foreach(var field in root.EnumerateObject())if(!allowed.Contains(field.Name,StringComparer.Ordinal)||!found.Add(field.Name))throw Invalid();
            if(found.Count!=5)throw Invalid();
            var id=Uuid(root.GetProperty("previewId"));
            if(!root.GetProperty("expectedRevision").TryGetInt64(out long revision)||revision is <1 or long.MaxValue
                ||root.GetProperty("acknowledgedImpact").ValueKind!=JsonValueKind.True)throw Invalid();
            var ports=Ids(root.GetProperty("reservedPortIds"),CompensationConsentStore.MaximumReservedPorts);
            var reserved=root.GetProperty("acknowledgedReserved");
            if(reserved.ValueKind is not (JsonValueKind.True or JsonValueKind.False)||reserved.GetBoolean()!=(ports.Length!=0))throw Invalid();
            return new(id,revision,true,ports,reserved.GetBoolean());
        }
        catch(Exception e)when(e is JsonException or InvalidOperationException or ArgumentException){throw Invalid();}
    }
    public static void RequireCommandBody(string command,int byteLength,bool groupV2)
    {
        if(byteLength<0)throw Invalid();
        int maximum=groupV2&&command=="device.editPortGroups"?GroupBodyBytes:OrdinaryBodyBytes;
        if(byteLength>maximum)throw new DomainError(413,"request_too_large");
    }
    private static Guid Uuid(JsonElement value)
    {
        if(value.ValueKind!=JsonValueKind.String||!Guid.TryParseExact(value.GetString(),"D",out var id)||id==Guid.Empty)throw Invalid();return id;
    }
    private static Guid[] Ids(JsonElement value,int maximum)
    {
        if(value.ValueKind!=JsonValueKind.Array||value.GetArrayLength()>maximum)throw Invalid();
        var found=new HashSet<Guid>();var result=new Guid[value.GetArrayLength()];int index=0;
        foreach(var item in value.EnumerateArray()){Guid id=Uuid(item);if(!found.Add(id))throw Invalid();result[index++]=id;}return result;
    }
    public static Guid[] ReadGroupPortIds(JsonElement array)
    {
        try{return Ids(array,3072);}
        catch(Exception e)when(e is JsonException or InvalidOperationException or ArgumentException){throw Invalid();}
    }
}

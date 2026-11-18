using System.Text.Json;
using System.Text;
using System.Globalization;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Recognizes one schema48 group-evidence row. Not a streaming reader,
/// cross-section relation check, authorization decision or inverse executor.</summary>
public static class CompensationGroupEvidenceRows
{
    private static readonly IReadOnlyList<string> Group=Array.AsReadOnly(new[]
        {"id","systemhaus_id","customer_id","device_id","type","name","prefix","sort_order"});
    private static readonly IReadOnlyList<string> Port=Array.AsReadOnly(new[]
        {"id","systemhaus_id","customer_id","device_id","group_id","type","connector_family","gn","sort_order",
         "label","status","poe","watts","color","face","power_role","properties"});
    private static readonly IReadOnlyList<string> Connection=Array.AsReadOnly(new[]
        {"id","systemhaus_id","customer_id","note","color","patch","properties","created_at"});
    private static readonly IReadOnlyList<string> Endpoint=Array.AsReadOnly(new[]
        {"systemhaus_id","customer_id","connection_id","ordinal","port_id"});
    private static readonly IReadOnlyList<string> Device=Array.AsReadOnly(new[]
        {"id","systemhaus_id","customer_id","kind","rack_id","room_id","name","size_u","sort_order","poe_budget",
         "properties","hardware_profile_key","mount_parent_id","mount_slot_key","hardware_profile_revision"});

    public static IReadOnlyList<string> Columns(string section) => section switch
    {
        "beforeGroups" or "afterGroups" or "externalGroupAnchors"=>Group,
        "beforePorts" or "afterPorts" or "externalPortAnchors"=>Port,
        "beforeConnections" or "afterConnections"=>Connection,
        "beforeConnectionEndpoints" or "afterConnectionEndpoints"=>Endpoint,
        "deviceAnchor" or "externalDeviceAnchors"=>Device,
        _=>throw Invalid()
    };

    public static void Validate(CompensationEvidenceContext context, JsonElement row)
    {
        try
        {
            CompensationEvidenceTransport.ValidateContext(context);
            Require(context.RowSchemaProfile=="inventory48" && context.SourceCommand=="device.editPortGroups" && context.RowCount>0);
            var columns=Columns(context.Section);
            Require(row.ValueKind==JsonValueKind.Object);
            var fields=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
            foreach(var property in row.EnumerateObject())
                Require(columns.Contains(property.Name,StringComparer.Ordinal) && fields.TryAdd(property.Name,property.Value));
            Require(fields.Count==columns.Count);
            // Decode every string/name, including extensions, before any getter can
            // turn malformed escapes or duplicate keys into a last-value-wins row.
            ValidateTree(row,0);
            Require(Id(fields,"systemhaus_id")==context.SystemhausId && Id(fields,"customer_id")==context.CustomerId);
            if(ReferenceEquals(columns,Endpoint))
            { _=Id(fields,"connection_id");_=Id(fields,"port_id");_=Integer(fields,"ordinal",0,1);return; }

            Guid id=Id(fields,"id");
            if(ReferenceEquals(columns,Device))
            {
                Require(context.Section=="deviceAnchor"?id==context.ResourceId:id!=context.ResourceId);
                ValidateDevice(fields,id);return;
            }
            if(ReferenceEquals(columns,Connection))
            {
                _=Text(fields,"note");Color(fields);_=InventoryRules.Patch(Text(fields,"patch"));Properties(fields);
                string timestamp=Text(fields,"created_at");
                string[] formats=["yyyy-MM-dd'T'HH:mm:ss'Z'","yyyy-MM-dd'T'HH:mm:ss.FFFFFF'Z'",
                    "yyyy-MM-dd'T'HH:mm:sszzz","yyyy-MM-dd'T'HH:mm:ss.FFFFFFzzz"];
                Require(DateTimeOffset.TryParseExact(timestamp,formats,CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal,out var time) && time.Offset==TimeSpan.Zero);
                return;
            }
            Guid device=Id(fields,"device_id");
            Require(context.Section.StartsWith("external",StringComparison.Ordinal)?device!=context.ResourceId:device==context.ResourceId);
            string type=Text(fields,"type");string family=InventoryRules.Family(type);
            _=Integer(fields,"sort_order",0,int.MaxValue);
            if(ReferenceEquals(columns,Group))
            {Require(family==type);_=Text(fields,"name");_=Text(fields,"prefix");return;}

            _=Id(fields,"group_id");Require(Text(fields,"connector_family")==family);
            _=Integer(fields,"gn",1,int.MaxValue);_=Text(fields,"label");_=InventoryRules.Status(Text(fields,"status"));
            _=InventoryRules.Face(Text(fields,"face"));string role=InventoryRules.PowerRole(Text(fields,"power_role"));
            Require(fields["poe"].ValueKind is JsonValueKind.True or JsonValueKind.False);
            // Deliberately preserve both historical RJ45 spellings with either bool.
            Require(!fields["poe"].GetBoolean() || family=="rj45");
            Require(family is "power" or "power_dc" || role=="unspecified");
            Number(fields,"watts",90,false);Color(fields);Properties(fields);
        }
        catch(DomainError){throw Invalid();}
        catch(Exception error)when(error is JsonException or InvalidOperationException or FormatException or ArgumentException)
        {throw Invalid();}
    }

    private static void ValidateDevice(Dictionary<string,JsonElement> fields,Guid id)
    {
        string kind=Text(fields,"kind");string name=Text(fields,"name");_=Integer(fields,"sort_order",0,int.MaxValue);
        // PostgreSQL btrim(text) trims U+0020 and length(text) counts Unicode
        // characters, not UTF-16 code units. Validate without rewriting the name.
        int nameLength=name.Trim(' ').EnumerateRunes().Take(101).Count();
        Require(nameLength is >=1 and <=100);
        Number(fields,"poe_budget",1000000,true);Properties(fields);
        Guid? rack=NullableId(fields,"rack_id"),room=NullableId(fields,"room_id"),parent=NullableId(fields,"mount_parent_id");
        string? key=NullableText(fields,"hardware_profile_key"),revision=NullableText(fields,"hardware_profile_revision"),slot=NullableText(fields,"mount_slot_key");
        if(key is null)Require(revision is null && parent is null && slot is null);
        else
        {
            Require(key.Length>0 && revision is{Length:>0});
            Require(fields["properties"].TryGetProperty("hardwareProfileVersion",out var version)
                && version.ValueKind==JsonValueKind.String && version.GetString()==revision);
        }
        if(slot is not null)Require(slot.Length>0);
        if(kind=="rackEquipment")
        {
            Require(rack is not null && room is null);
            int size=Integer(fields,"size_u",0,1000);Require(size>0 || key is not null);
            if(parent is not null)Require(parent!=id && slot is not null && key is not null && size==0);
        }
        else
            Require(kind is "dose" or "endDevice" && rack is null && room is not null
                && fields["size_u"].ValueKind==JsonValueKind.Null && parent is null && slot is null);
        // Hardware definition/slot existence, ancestor placement and row membership
        // must still be checked against server-owned tables under transaction locks.
    }

    private static Guid Id(Dictionary<string,JsonElement> fields,string name)
    {
        string value=Text(fields,name);
        Require(Guid.TryParseExact(value,"D",out var id) && id!=Guid.Empty && value==id.ToString("D"));return id;
    }
    private static Guid? NullableId(Dictionary<string,JsonElement> fields,string name)
        =>fields[name].ValueKind==JsonValueKind.Null?null:Id(fields,name);
    private static string Text(Dictionary<string,JsonElement> fields,string name)
    {Require(fields[name].ValueKind==JsonValueKind.String);return fields[name].GetString()!;}
    private static string? NullableText(Dictionary<string,JsonElement> fields,string name)
        =>fields[name].ValueKind==JsonValueKind.Null?null:Text(fields,name);
    private static int Integer(Dictionary<string,JsonElement> fields,string name,int min,int max)
    {Require(fields[name].ValueKind==JsonValueKind.Number && fields[name].TryGetInt32(out _));int value=fields[name].GetInt32();Require(value>=min&&value<=max);return value;}
    private static void Number(Dictionary<string,JsonElement> fields,string name,decimal maximum,bool exclusive)
    {
        var value=fields[name];if(value.ValueKind==JsonValueKind.Null)return;
        Require(value.ValueKind==JsonValueKind.Number && value.TryGetDecimal(out _));decimal number=value.GetDecimal();
        // TryGetDecimal may round a JSON number to its representable precision.
        // These fields originate in decimal-valued forward commands: accept only
        // an exact numeric representation, without replacing the captured text.
        Require(JsonElement.DeepEquals(value,JsonSerializer.SerializeToElement(number)));
        Require(number>=0 && (exclusive?number<maximum:number<=maximum));
    }
    private static void Color(Dictionary<string,JsonElement> fields)
    {
        if(fields["color"].ValueKind==JsonValueKind.Null)return;string value=Text(fields,"color");
        Require(value.Length==7 && value[0]=='#' && value.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF")<0);
    }
    private static void Properties(Dictionary<string,JsonElement> fields)=>Require(fields["properties"].ValueKind==JsonValueKind.Object);
    private static void ValidateTree(JsonElement value,int depth)
    {
        Require(depth<=64);
        if(value.ValueKind==JsonValueKind.Object)
        {
            var names=new HashSet<string>(StringComparer.Ordinal);
            foreach(var property in value.EnumerateObject())
            {Require(names.Add(property.Name));ValidateTree(property.Value,depth+1);}
        }
        else if(value.ValueKind==JsonValueKind.Array)
            foreach(var item in value.EnumerateArray())ValidateTree(item,depth+1);
        else if(value.ValueKind==JsonValueKind.String)_=value.GetString();
    }
    private static void Require(bool valid){if(!valid)throw Invalid();}
    private static DomainError Invalid()=>new(422,"compensation_evidence_row_invalid");
}

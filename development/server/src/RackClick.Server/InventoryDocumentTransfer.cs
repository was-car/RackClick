using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    private static HashSet<Guid> ProfileTargets(ParsedInventoryData archive) =>
        archive.Customers.Where(c=>c!["documentProfile"] is not null).Select(c=>Id(c!.AsObject(),"id")).ToHashSet();

    private static async Task RequireDocumentTransfer(NpgsqlConnection db,NpgsqlTransaction tx,Actor actor,ParsedInventoryData archive,CancellationToken ct)
    {
        var targets=ProfileTargets(archive);
        if(targets.Count==0 || await PostgresStore.Can(db,tx,actor,null,Capabilities.CustomerManage,ct))return;
        foreach(var customer in targets)
            if(!await PostgresStore.Can(db,tx,actor,customer,Capabilities.CustomerManage,ct))throw new DomainError(403,"forbidden");
    }

    private sealed record OfflineProfileSource(string Key,string Label,JsonObject Row);

    private static List<OfflineProfileSource> OfflineDocumentSources(JsonObject root,string format)
    {
        var result=new List<OfflineProfileSource>();
        if(format!="rc9-project-0.8")return result;
        if(root["rackclickClientMeta"] is JsonArray meta && meta.Count<=500)
            for(int i=0;i<meta.Count;i++)
                if(meta[i] is JsonObject row && row["client"] is JsonValue value &&
                    value.TryGetValue<string>(out var label) && label.Length is >0 and <=200)
                    result.Add(new("meta:"+i.ToString(System.Globalization.CultureInfo.InvariantCulture),label,row));

        // An integrated or partitioned project cannot offer its root as a customer's profile.
        // Unknown/ill-formed partition hints also prevent a root selection.
        if(root.ContainsKey("rackclickClientMeta") || root.ContainsKey("rackclickLocations") ||
            root.ContainsKey("rackclickSystemhaus") || root["racks"] is not JsonArray racks ||
            racks.Any(r=>r is not JsonObject row || row.ContainsKey("rackclickLocation")) ||
            (root.ContainsKey("changeLog") && (root["changeLog"] is not JsonArray changes ||
                changes.Any(c=>c is not JsonObject row || row.ContainsKey("client")))))return result;
        if(root.ContainsKey("technician") || root.ContainsKey("logo") || root.ContainsKey("name"))
            result.Add(new("root","",root));
        return result;
    }

    private static void MapOfflineDocumentProfiles(JsonObject root,string format,JsonObject mapping,ImportBuild build)
    {
        var selected=Array(mapping,"customers",500).Select(c=>c!.AsObject()).Where(c=>c.ContainsKey("documentSource")).ToList();
        if(selected.Count==0)return;
        var available=OfflineDocumentSources(root,format).ToDictionary(s=>s.Key,StringComparer.Ordinal);
        foreach(var target in selected)
        {
            string key=String(target,"documentSource");
            if(!available.Remove(key,out var source) || key=="root" && build.Customers.Count!=1)
                throw new DomainError(422,"import_mapping_invalid");
            var row=source.Row;
            string? logo=null;
            if(row["logo"] is not null)
            {
                string url=String(row,"logo");
                if(url.Length>0)
                {
                    const string prefix="data:image/png;base64,";
                    if(!url.StartsWith(prefix,StringComparison.Ordinal))throw new DomainError(422,"document_logo_invalid");
                    logo=url[prefix.Length..];
                }
            }
            var profile=new CustomerDocumentProfile(String(row,"technician",""),key=="root"?String(row,"name",""):"","",logo);
            var node=JsonSerializer.SerializeToNode(profile,Json)!;
            _=CustomerDocumentProfile.Parse(JsonSerializer.SerializeToElement(node,Json));
            build.Destinations[String(target,"key")]["documentProfile"]=node;
        }
    }
}

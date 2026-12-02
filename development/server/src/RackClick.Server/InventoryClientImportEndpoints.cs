using System.Globalization;
using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public static class InventoryClientImportEndpoints
{
    internal const long MaximumBodyBytes=64L*1024*1024;
    internal static bool IsLargeClientImportRequest(HttpRequest request)
    {
        if(request.Method!="POST")return false;string[] parts=request.Path.Value?.Split('/')??[];
        return parts.Length==7&&parts[1].Equals("api",StringComparison.OrdinalIgnoreCase)&&parts[2].Equals("v1",StringComparison.OrdinalIgnoreCase)&&parts[3].Equals("customers",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(parts[4],"D",out _)&&parts[5].Equals("imports",StringComparison.OrdinalIgnoreCase)&&parts[6].Equals("preview",StringComparison.OrdinalIgnoreCase);
    }
    public static void MapInventoryClientImports(this WebApplication app,InventoryStore inventory)
    {
        const string prefix="/api/v1/customers/{id:guid}";
        app.MapPost(prefix+"/imports/preview",async Task<IResult>(Guid id,JsonElement input,HttpContext c)=>
            Results.Ok(await inventory.PreviewClientInventoryImport(Actor(c,true),id,input,Revision(c),Request(c),c.RequestAborted))).RequireRateLimiting("inventoryData");
        app.MapPost(prefix+"/imports/{planId:guid}/commit",async Task<IResult>(Guid id,Guid planId,JsonElement input,HttpContext c)=>
        {
            var result=await inventory.CommitClientInventoryImport(Actor(c,true),id,planId,input,Revision(c),Request(c),c.RequestAborted);c.Response.Headers.ETag=Revisions.ETag(result["systemhausRevision"]!.GetValue<long>());return Results.Ok(result);
        }).RequireRateLimiting("inventoryData");
        app.MapGet(prefix+"/imports/operations/{requestId:guid}",async Task<IResult>(Guid id,Guid requestId,HttpContext c)=>Results.Ok(await inventory.ClientInventoryImportOperation(Actor(c,false),id,requestId,c.RequestAborted)));
        app.MapPost(prefix+"/imports/operations/{requestId:guid}/cancel",async Task<IResult>(Guid id,Guid requestId,JsonElement input,HttpContext c)=>
        {
            if(Request(c)!=requestId)throw new DomainError(422,"request_id_mismatch");return Results.Ok(await inventory.CancelClientInventoryImport(Actor(c,true),id,requestId,input,Revision(c),c.RequestAborted));
        });
        app.MapGet(prefix+"/imports/{planId:guid}/rescue",async Task<IResult>(Guid id,Guid planId,HttpContext c)=>
        {
            byte[] bytes=await inventory.ReadClientInventoryImportRescue(Actor(c,false),id,planId,c.RequestAborted);c.Response.Headers.CacheControl="no-store";c.Response.Headers.XContentTypeOptions="nosniff";
            return Results.File(bytes,"application/json; charset=utf-8",$"rackclick-rescue-{id:D}-{planId:D}.json");
        });
        app.MapPost(prefix+"/snapshots",async Task<IResult>(Guid id,JsonElement input,HttpContext c)=>
        {
            var result=await inventory.CreateInventorySnapshot(Actor(c,true),id,input,Revision(c),Request(c),c.RequestAborted);c.Response.Headers.ETag=Revisions.ETag(result["revision"]!.GetValue<long>());c.Response.Headers.CacheControl="no-store";return Results.Ok(result);
        }).RequireRateLimiting("inventoryData");
        app.MapGet(prefix+"/snapshots",async Task<IResult>(Guid id,HttpContext c)=>
        {
            foreach(var pair in c.Request.Query)if(pair.Key is not ("offset" or "limit")||pair.Value.Count!=1)throw new DomainError(422,"request_invalid");
            int Page(string key,int fallback)=>!c.Request.Query.TryGetValue(key,out var raw)?fallback:int.TryParse(raw.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out int value)?value:throw new DomainError(422,"request_invalid");
            c.Response.Headers.CacheControl="no-store";return Results.Ok(await inventory.ListInventorySnapshots(Actor(c,false),id,Page("offset",0),Page("limit",20),c.RequestAborted));
        });
        app.MapGet(prefix+"/snapshots/operations/{requestId:guid}",async Task<IResult>(Guid id,Guid requestId,HttpContext c)=>
        {c.Response.Headers.CacheControl="no-store";return Results.Ok(await inventory.InventorySnapshotOperation(Actor(c,false),id,requestId,c.RequestAborted));});
        app.MapPost(prefix+"/snapshots/{snapshotRequestId:guid}/retire",async Task<IResult>(Guid id,Guid snapshotRequestId,JsonElement input,HttpContext c)=>Results.Ok(await inventory.RetireInventorySnapshot(Actor(c,true),id,snapshotRequestId,input,Revision(c),Request(c),c.RequestAborted)));
    }
    private static long Revision(HttpContext c)=>Revisions.Parse(c.Request.Headers.IfMatch.ToString());
    private static Guid Request(HttpContext c)=>Guid.TryParse(c.Request.Headers["Idempotency-Key"],out var id)&&id!=Guid.Empty?id:throw new DomainError(422,"request_id_invalid");
    private static Actor Actor(HttpContext c,bool mutation)
    {
        var actor=((SessionIdentity)c.Items["session"]!).Actor;if(!mutation)return actor;
        if(!c.Request.Headers.TryGetValue("X-RackClick-Actor",out var raw))throw new DomainError(422,"actor_required");
        if(!Guid.TryParse(raw.ToString(),out var id)||id==Guid.Empty)throw new DomainError(422,"actor_invalid");return id==actor.Id?actor:throw new DomainError(409,"actor_changed");
    }
}

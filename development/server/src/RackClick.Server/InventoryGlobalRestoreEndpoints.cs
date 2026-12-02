using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public static class InventoryGlobalRestoreEndpoints
{
    internal const long MaximumBodyBytes=45L*1024*1024;
    internal static bool IsLargeInventoryGlobalRestoreRequest(HttpRequest request)=>request.Method=="POST"&&request.Path.Equals("/api/v1/admin/inventory-data/replacement/preview",StringComparison.OrdinalIgnoreCase);
    public static void MapInventoryGlobalRestores(this WebApplication app,InventoryStore inventory)
    {
        const string prefix="/api/v1/admin/inventory-data/replacement";
        app.MapPost(prefix+"/preview",async Task<IResult>(JsonElement input,HttpContext c)=>
        {
            var result=await inventory.PreviewGlobalInventoryRestore(Actor(c,true),input,Revision(c),Request(c),c.RequestAborted);
            c.Response.Headers.ETag=Revisions.ETag(result["systemhausRevision"]!.GetValue<long>());NoStore(c);return Results.Ok(result);
        }).RequireRateLimiting("inventoryData");
        app.MapPost(prefix+"/plans/{planId:guid}/commit",async Task<IResult>(Guid planId,JsonElement input,HttpContext c)=>
        {
            var result=await inventory.CommitGlobalInventoryRestore(Actor(c,true),planId,input,Revision(c),Request(c),c.RequestAborted);
            c.Response.Headers.ETag=Revisions.ETag(result["systemhausRevision"]!.GetValue<long>());NoStore(c);return Results.Ok(result);
        }).RequireRateLimiting("inventoryData");
        app.MapGet(prefix+"/plans/{planId:guid}/rescue",async Task<IResult>(Guid planId,HttpContext c)=>
        {NoStore(c);return Results.Ok(await inventory.ReadGlobalInventoryRestoreRescue(Actor(c,false),planId,c.RequestAborted));});
        app.MapGet(prefix+"/operations/{requestId:guid}",async Task<IResult>(Guid requestId,HttpContext c)=>
        {NoStore(c);return Results.Ok(await inventory.GlobalInventoryRestoreOperation(Actor(c,false),requestId,c.RequestAborted));});
        app.MapPost(prefix+"/operations/{requestId:guid}/cancel",async Task<IResult>(Guid requestId,JsonElement input,HttpContext c)=>
        {
            if(Request(c)!=requestId)throw new DomainError(422,"request_id_mismatch");NoStore(c);
            return Results.Ok(await inventory.CancelGlobalInventoryRestore(Actor(c,true),requestId,input,Revision(c),c.RequestAborted));
        }).RequireRateLimiting("inventoryData");
    }
    private static void NoStore(HttpContext c){c.Response.Headers.CacheControl="no-store";c.Response.Headers.XContentTypeOptions="nosniff";}
    private static long Revision(HttpContext c)=>Revisions.Parse(c.Request.Headers.IfMatch.ToString());
    private static Guid Request(HttpContext c)=>Guid.TryParse(c.Request.Headers["Idempotency-Key"],out var id)&&id!=Guid.Empty?id:throw new DomainError(422,"request_id_invalid");
    private static Actor Actor(HttpContext c,bool mutation)
    {
        var actor=((SessionIdentity)c.Items["session"]!).Actor;if(!mutation)return actor;
        if(!c.Request.Headers.TryGetValue("X-RackClick-Actor",out var raw))throw new DomainError(422,"actor_required");
        if(!Guid.TryParse(raw.ToString(),out var id)||id==Guid.Empty)throw new DomainError(422,"actor_invalid");
        return id==actor.Id?actor:throw new DomainError(409,"actor_changed");
    }
}

using System.Globalization;
using System.Text.Json;
using RackClick.Domain;
namespace RackClick.Server;

public static class InventoryImportEndpoints
{
    internal static bool IsLargeImportRequest(HttpRequest request)
    {
        if(request.Method!="POST")return false;
        if(request.Path.Equals("/api/v1/imports/stage",StringComparison.OrdinalIgnoreCase))return true;
        string[] segments=request.Path.Value?.Split('/')??[];
        return segments.Length==6&&segments[1].Equals("api",StringComparison.OrdinalIgnoreCase)&&segments[2].Equals("v1",StringComparison.OrdinalIgnoreCase)&&segments[3].Equals("imports",StringComparison.OrdinalIgnoreCase)&&Guid.TryParseExact(segments[4],"D",out _)&&segments[5].Equals("preview",StringComparison.OrdinalIgnoreCase);
    }
    public static void MapInventoryImports(this WebApplication app,InventoryStore inventory)
    {
        app.MapPost("/api/v1/imports/stage",async Task<IResult>(JsonElement input,HttpContext c)=>Results.Ok(await inventory.StageInventoryImport(Actor(c,true),input,Revision(c),Request(c),c.RequestAborted))).RequireRateLimiting("inventoryData");
        app.MapPost("/api/v1/imports/{stageId:guid}/preview",async Task<IResult>(Guid stageId,JsonElement input,HttpContext c)=>Results.Ok(await inventory.PreviewInventoryImport(Actor(c,true),stageId,input,Revision(c),Request(c),c.RequestAborted))).RequireRateLimiting("inventoryData");
        app.MapPost("/api/v1/imports/{planId:guid}/commit",async Task<IResult>(Guid planId,JsonElement input,HttpContext c)=>
        {
            var result=await inventory.CommitInventoryImport(Actor(c,true),planId,input,Revision(c),Request(c),c.RequestAborted);
            c.Response.Headers.ETag=Revisions.ETag(result["systemhausRevision"]!.GetValue<long>());return Results.Ok(result);
        }).RequireRateLimiting("inventoryData");
        app.MapGet("/api/v1/imports/operations/{requestId:guid}",async Task<IResult>(Guid requestId,HttpContext c)=>Results.Ok(await inventory.InventoryImportOperation(Actor(c,false),requestId,c.RequestAborted)));
        app.MapPost("/api/v1/imports/operations/{requestId:guid}/cancel",async Task<IResult>(Guid requestId,JsonElement input,HttpContext c)=>
        {
            if(Request(c)!=requestId)throw new DomainError(422,"request_id_mismatch");
            return Results.Ok(await inventory.CancelInventoryImport(Actor(c,true),requestId,input,Revision(c),c.RequestAborted));
        });
        app.MapGet("/api/v1/imports/{stageId:guid}/original",async Task<IResult>(Guid stageId,HttpContext c)=>
        {
            var bytes=await inventory.ReadInventoryImportOriginal(Actor(c,false),stageId,c.RequestAborted);
            c.Response.Headers.XContentTypeOptions="nosniff";
            return Results.File(bytes,"application/octet-stream",$"rackclick-original-{stageId:D}.json");
        });
        app.MapGet("/api/v1/imports/{stageId:guid}/inspection",async Task<IResult>(Guid stageId,HttpContext c)=>
        {
            var query=c.Request.Query;
            foreach(var pair in query)
                if(pair.Key is not ("view" or "offset" or "limit" or "reference")||pair.Value.Count!=1)throw new DomainError(422,"request_invalid");
            string view=query.TryGetValue("view",out var v)?v.ToString():"records";
            int Parse(string key,int fallback)=>!query.TryGetValue(key,out var raw)?fallback:
                int.TryParse(raw.ToString(),NumberStyles.None,CultureInfo.InvariantCulture,out int number)?number:throw new DomainError(422,"request_invalid");
            int offset=Parse("offset",0),limit=Parse("limit",25);
            string? reference=query.TryGetValue("reference",out var r)?r.ToString():null;
            var result=await inventory.ReadInventoryImportInspection(Actor(c,false),stageId,view,offset,limit,reference,c.RequestAborted);
            c.Response.Headers.CacheControl="no-store";c.Response.Headers.XContentTypeOptions="nosniff";
            return Results.Ok(result);
        });
    }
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

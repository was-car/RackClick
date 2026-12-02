using RackClick.Domain;

namespace RackClick.Server;

public static class InventoryCsvImportEndpoints
{
    public static void MapInventoryCsvImports(this WebApplication app, InventoryStore inventory)
    {
        app.MapGet("/api/v1/customers/{customerId:guid}/racks/{rackId:guid}/imports/csv/{stageId:guid}/preview",
            async Task<IResult> (Guid customerId, Guid rackId, Guid stageId, HttpContext context) =>
            {
                var query = context.Request.Query;
                if (query.Count != 1 || !query.TryGetValue("originalSha256", out var hash) || hash.Count != 1)
                    throw new DomainError(422, "request_invalid");
                var actor = ((SessionIdentity)context.Items["session"]!).Actor;
                var result = await inventory.PreviewInventoryCsvImport(actor, customerId, rackId, stageId, hash.ToString(),
                    Revisions.Parse(context.Request.Headers.IfMatch.ToString()), context.RequestAborted);
                context.Response.Headers.ETag = Revisions.ETag(result["revision"]!.GetValue<long>());
                context.Response.Headers.CacheControl = "no-store"; context.Response.Headers.XContentTypeOptions = "nosniff";
                return Results.Ok(result);
            }).RequireRateLimiting("inventoryData");
    }
}

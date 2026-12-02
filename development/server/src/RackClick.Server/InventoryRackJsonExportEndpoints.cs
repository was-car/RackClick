using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public static class InventoryRackJsonExportEndpoints
{
    public static void MapInventoryRackJsonExports(this WebApplication app, InventoryStore inventory)
    {
        app.MapPost("/api/v1/customers/{id:guid}/racks/{rackId:guid}/exports/inventory-json", async Task<IResult> (Guid id, Guid rackId, JsonElement input, HttpContext context) =>
        {
            var actor = RackExportActor(context, mutation: true);
            if (!Guid.TryParse(context.Request.Headers["Idempotency-Key"], out Guid request) || request == Guid.Empty)
                throw new DomainError(422, "request_id_invalid");
            var result = await inventory.GenerateInventoryRackJsonExport(actor, id, rackId, input, Revisions.Parse(context.Request.Headers.IfMatch.ToString()), request, context.RequestAborted);
            context.Response.Headers.ETag = Revisions.ETag(result.Revision);
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.Ok(result);
        }).WithName("GenerateCurrentRackInventoryJson").WithSummary("Export this rack and its complete connected component from an authorized current customer snapshot.");
        app.MapGet("/api/v1/customers/{id:guid}/racks/{rackId:guid}/exports/inventory-json/operations/{requestId:guid}", async Task<IResult> (Guid id, Guid rackId, Guid requestId, HttpContext context) =>
        {
            var result = await inventory.InventoryRackJsonExportStatus(RackExportActor(context, mutation: false), id, rackId, requestId, context.RequestAborted);
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return TypedResults.Ok(result);
        }).WithName("ReadCurrentRackInventoryJsonReceipt").WithSummary("Retrieve this actor's immutable rack export after checking current inventory.read and reports.export.");
    }

    private static Actor RackExportActor(HttpContext context, bool mutation)
    {
        var actor = ((SessionIdentity)context.Items["session"]!).Actor;
        if (!mutation) return actor;
        if (!context.Request.Headers.TryGetValue("X-RackClick-Actor", out var header)) throw new DomainError(422, "actor_required");
        if (!Guid.TryParse(header.ToString(), out Guid expected) || expected == Guid.Empty) throw new DomainError(422, "actor_invalid");
        return expected == actor.Id ? actor : throw new DomainError(409, "actor_changed");
    }
}

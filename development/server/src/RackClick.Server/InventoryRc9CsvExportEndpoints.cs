using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

public static class InventoryRc9CsvExportEndpoints
{
    public const long MaximumBodyBytes = 65536;
    private const string Route = "/api/v1/exports/rc9-connections-csv";
    public static bool IsRc9CsvExportRequest(HttpRequest request)
    {
        if (request.Method != "POST") return false;
        string path = request.Path.Value ?? "";
        if (path.Equals(Route, StringComparison.OrdinalIgnoreCase)) return true;
        string prefix = Route + "/operations/";
        const string suffix = "/cancel";
        if (path.Length != prefix.Length + 36 + suffix.Length || !path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return false;
        string value = path.Substring(prefix.Length, 36);
        return Guid.TryParseExact(value, "D", out var requestId) && requestId != Guid.Empty;
    }
    private static Actor Identity(HttpContext context, bool mutation)
    {
        var actor = ((SessionIdentity)context.Items["session"]!).Actor;
        if (!mutation) return actor;
        if (!context.Request.Headers.TryGetValue("X-RackClick-Actor", out var raw)) throw new DomainError(422, "actor_required");
        if (!Guid.TryParse(raw.ToString(), out var id) || id == Guid.Empty) throw new DomainError(422, "actor_invalid");
        return actor.Id == id ? actor : throw new DomainError(409, "actor_changed");
    }
    private static Guid Request(HttpContext context) => Guid.TryParse(context.Request.Headers["Idempotency-Key"], out var id) && id != Guid.Empty ? id : throw new DomainError(422, "request_id_invalid");
    private static string Hash(HttpContext context)
    {
        var query = context.Request.Query;
        if (query.Count != 1 || query.Keys.Single() != "intentSha256" || !query.TryGetValue("intentSha256", out var hash) || hash.Count != 1) throw new DomainError(422, "request_invalid");
        return hash.ToString();
    }
    private static void Headers(HttpContext context)
    { context.Response.Headers.CacheControl = "no-store"; context.Response.Headers.XContentTypeOptions = "nosniff"; }
    public static void MapInventoryRc9CsvExports(this WebApplication app, InventoryStore inventory)
    {
        app.MapPost(Route, async Task<IResult> (JsonElement body, HttpContext context) =>
        {
            if (context.Request.Query.Count != 0) throw new DomainError(422, "request_invalid");
            var result = await inventory.GenerateInventoryRc9CsvExport(Identity(context, true), body, Request(context), context.RequestAborted);
            Headers(context); return TypedResults.Ok(result);
        }).RequireRateLimiting("inventoryData");
        app.MapGet(Route + "/operations/{requestId:guid}", async Task<IResult> (Guid requestId, HttpContext context) =>
        {
            var result = await inventory.InventoryRc9CsvExportOperation(Identity(context, false), requestId, Hash(context), context.RequestAborted);
            Headers(context); return TypedResults.Ok(result);
        });
        app.MapPost(Route + "/operations/{requestId:guid}/cancel", async Task<IResult> (Guid requestId, JsonElement body, HttpContext context) =>
        {
            if (Request(context) != requestId) throw new DomainError(422, "request_id_mismatch");
            var result = await inventory.CancelInventoryRc9CsvExport(Identity(context, true), requestId, Hash(context), body, context.RequestAborted);
            Headers(context); return TypedResults.Ok(result);
        }).RequireRateLimiting("inventoryData");
    }
}

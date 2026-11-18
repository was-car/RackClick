using System.Text.Json;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>HTTP transport for inventory commands and server-issued v2 inverse
/// consent. Current authority, evidence, exact reservations and commit belong to
/// InventoryStore; a header, route or preview is never an authorization grant.</summary>
public static class InventoryCompensationEndpoints
{
    public const string ConsentHeader="X-RackClick-Consent-Id";
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static bool CustomerPath(HttpRequest request,out string[] parts)
    {
        string path=request.Path.Value??"";parts=path.Split('/',StringSplitOptions.RemoveEmptyEntries);
        // Routing does not turn an empty interior segment into a separator.
        // Keep its optional single trailing slash, but never broaden a size
        // exception to a different path by dropping an interior empty segment.
        return path.StartsWith('/')&&!path.Contains("//",StringComparison.Ordinal)&&parts.Length>=4&&parts[0].Equals("api",StringComparison.OrdinalIgnoreCase)
            &&parts[1].Equals("v1",StringComparison.OrdinalIgnoreCase)&&parts[2].Equals("customers",StringComparison.OrdinalIgnoreCase)
            &&Guid.TryParse(parts[3],out var customer)&&customer!=Guid.Empty;
    }
    /// <summary>Only actual command/preview/cancel routes receive the closed group
    /// envelope maximum. Their typed handlers enforce ordinary16KiB afterwards.</summary>
    internal static bool IsCommandRequest(HttpRequest request)=>request.Method=="POST"&&CustomerPath(request,out var parts)
        &&((parts.Length is 5 or 6)&&parts[4].Equals("commands",StringComparison.OrdinalIgnoreCase)
            &&(parts.Length==5||parts[5].Equals("preview",StringComparison.OrdinalIgnoreCase))
          ||parts.Length==7&&parts[4].Equals("operations",StringComparison.OrdinalIgnoreCase)
            &&Guid.TryParse(parts[5],out var requestId)&&requestId!=Guid.Empty&&parts[6].Equals("cancel",StringComparison.OrdinalIgnoreCase));
    /// <summary>Only this exact action route defers body quota to the authorized
    /// store. The native quota derives from the trusted reserved count, not a
    /// browser length/count. Similar paths and invalid UUIDs keep default limits.</summary>
    internal static bool IsAcknowledgementRequest(HttpRequest request)=>request.Method=="POST"&&CustomerPath(request,out var parts)
        &&parts.Length==8&&parts[4].Equals("compensation",StringComparison.OrdinalIgnoreCase)
        &&parts[5].Equals("previews",StringComparison.OrdinalIgnoreCase)&&Guid.TryParse(parts[6],out var preview)&&preview!=Guid.Empty
        &&parts[7].Equals("ack",StringComparison.OrdinalIgnoreCase);

    public static void MapInventoryCompensation(this WebApplication app,InventoryStore inventory,OperationCancellation cancellations)
    {
        const string customer="/api/v1/customers/{id:guid}";
        app.MapPost(customer+"/commands",async Task<IResult>(Guid id,HttpContext c)=>
        {
            Actor actor=Identity(c,true);Guid? consent=ConsentReference(c.Request);
            var input=await CommandBody(c.Request,CompensationRequestProtocol.GroupBodyBytes,c.RequestAborted);
            CompensationRequestProtocol.RequireCommandBody(input.Type,input.Bytes,groupV2:true);
            string result;
            if(consent is Guid value)
                result=await inventory.ExecuteCompensationV2(actor,id,input.Request,Revision(c),RequestId(c),value,c.RequestAborted);
            else
            {
                if(input.Type=="operations.redo")throw new DomainError(409,"compensation_consent_required");
                result=await inventory.Execute(actor,id,input.Request,Revision(c),RequestId(c),c.RequestAborted);
            }
            return Results.Content(result,"application/json");
        });
        app.MapPost(customer+"/commands/preview",async Task<IResult>(Guid id,HttpContext c)=>
        {
            Actor actor=Identity(c,true);
            // Preview issues a fresh consent candidate. It never interprets an
            // already supplied consent as permission or silently ignores it.
            if(ConsentReference(c.Request)is not null)throw new DomainError(422,"compensation_request_invalid");
            var input=await CommandBody(c.Request,CompensationRequestProtocol.GroupBodyBytes,c.RequestAborted);
            CompensationRequestProtocol.RequireCommandBody(input.Type,input.Bytes,groupV2:true);
            if(input.Type is "operations.compensate"or"operations.redo")
            {
                var result=await inventory.PreviewCompensationV2(actor,id,input.Request,Revision(c),c.RequestAborted);
                c.Response.Headers.ETag=Revisions.ETag(result.Revision);return Results.Ok(result);
            }
            return Results.Content(await inventory.Preview(actor,id,input.Request,Revision(c),c.RequestAborted),"application/json");
        });
        app.MapGet(customer+"/compensation/eligibility",async Task<IResult>(Guid id,HttpContext c)=>
        {
            var result=await inventory.ReadCompensationEligibilityV2(Identity(c,false),id,c.RequestAborted);
            c.Response.Headers.ETag=Revisions.ETag(result.Revision);return Results.Ok(result);
        });
        app.MapPost(customer+"/compensation/previews/{previewId:guid}/ack",async Task<IResult>(Guid id,Guid previewId,HttpContext c)=>
        {
            Actor actor=Identity(c,true);RequireJson(c.Request);
            return Results.Ok(await inventory.AcknowledgeCompensationV2(actor,id,previewId,c.Request.Body,c.RequestAborted));
        });
        app.MapPost(customer+"/operations/{requestId:guid}/cancel",async Task<IResult>(Guid id,Guid requestId,HttpContext c)=>
        {
            Actor actor=Identity(c,true);if(RequestId(c)!=requestId)throw new DomainError(422,"request_id_mismatch");
            Guid? consent=ConsentReference(c.Request);
            var input=await CommandBody(c.Request,CompensationRequestProtocol.GroupBodyBytes,c.RequestAborted);
            CompensationRequestProtocol.RequireCommandBody(input.Type,input.Bytes,groupV2:true);
            string result;
            if(consent is Guid value)
                result=await inventory.CancelCompensationV2(actor,id,input.Request,Revision(c),requestId,value,c.RequestAborted);
            else
            {
                if(input.Type=="operations.redo")throw new DomainError(409,"compensation_consent_required");
                result=await cancellations.Cancel(actor,id,input.Request,Revision(c),requestId,c.RequestAborted);
            }
            return Results.Content(result,"application/json");
        });
        app.MapGet(customer+"/compensation/previews/{previewId:guid}/reserved-port-ids",async Task(Guid id,Guid previewId,HttpContext c)=>
        {
            Actor actor=Identity(c,false);c.Response.ContentType="application/json";
            try{await inventory.WriteCompensationReservedPortsV2(actor,id,previewId,c.Response.Body,c.RequestAborted);}
            catch(Exception error)when(c.Response.HasStarted)
            {
                // A streamed partial array is not a complete success. Do not
                // attempt a second JSON envelope/status after headers were sent.
                AbortPartial(c,error);
            }
        });
        app.MapGet(customer+"/compensation/previews/{previewId:guid}/impact",async Task(Guid id,Guid previewId,HttpContext c)=>
        {
            Actor actor=Identity(c,false);c.Response.ContentType="application/json";
            try{await inventory.WriteCompensationImpactV2(actor,id,previewId,c.Response.Body,c.RequestAborted);}
            catch(Exception error)when(c.Response.HasStarted){AbortPartial(c,error);}
        });
    }
    private static void AbortPartial(HttpContext context,Exception error)
    {
        // No exception object/message, payload, path, cookie or SQL is logged.
        context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("InventoryCompensationStream")
            .LogError("{Code}; {ErrorType}; {ErrorHResult}","inventory_compensation_stream_aborted",error.GetType().Name,error.HResult);
        context.Abort();
    }
    private static Guid? ConsentReference(HttpRequest request)
    {
        if(!request.Headers.TryGetValue(ConsentHeader,out var values))return null;
        if(values.Count==0)throw new DomainError(422,"compensation_request_invalid");
        return CompensationRequestProtocol.ReadConsentReference(values.Select(value=>value??string.Empty).ToArray());
    }
    private sealed record ParsedCommand(InventoryCommandRequest Request,int Bytes)
    {public string Type=>Request.Type??throw new DomainError(422,"command_required");}
    private static void RequireJson(HttpRequest request)
    {if(!request.HasJsonContentType())throw new DomainError(415,"content_type_invalid");}
    private static async Task<ParsedCommand> CommandBody(HttpRequest request,int maximum,CancellationToken ct)
    {
        RequireJson(request);using var buffer=new MemoryStream();byte[] part=new byte[8192];int read;
        while((read=await request.Body.ReadAsync(part.AsMemory(0,Math.Min(part.Length,maximum+1-checked((int)buffer.Length))),ct))!=0)
        {
            if(buffer.Length+read>maximum)throw new DomainError(413,"request_too_large");
            await buffer.WriteAsync(part.AsMemory(0,read),ct);
        }
        // Preserve the prior ASP.NET JSON binding charset/Web defaults instead
        // of introducing a separate UTF8-only or case-sensitive API dialect.
        buffer.Position=0;Stream original=request.Body;request.Body=buffer;
        try
        {
            var input=await request.ReadFromJsonAsync<InventoryCommandRequest>(Json,ct);
            if(input?.Type is null)throw new DomainError(422,"command_required");
            return new(input,checked((int)buffer.Length));
        }
        catch(JsonException){throw new DomainError(400,"request_invalid");}
        catch(InvalidOperationException){throw new DomainError(415,"content_type_invalid");}
        finally{request.Body=original;}
    }
    private static Actor Identity(HttpContext c,bool mutation)
    {
        var actor=((SessionIdentity)c.Items["session"]!).Actor;if(!mutation)return actor;
        if(!c.Request.Headers.TryGetValue("X-RackClick-Actor",out var header))throw new DomainError(422,"actor_required");
        if(!Guid.TryParse(header.ToString(),out var expected)||expected==Guid.Empty)throw new DomainError(422,"actor_invalid");
        return expected==actor.Id?actor:throw new DomainError(409,"actor_changed");
    }
    private static long Revision(HttpContext c)=>Revisions.Parse(c.Request.Headers.IfMatch.ToString());
    private static Guid RequestId(HttpContext c)=>Guid.TryParse(c.Request.Headers["Idempotency-Key"],out var value)&&value!=Guid.Empty
        ?value:throw new DomainError(422,"request_id_invalid");
}

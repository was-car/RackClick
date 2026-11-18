using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Http;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Actual Program/middleware/endpoints and restricted PostgreSQL runtime. The
// coordinator creates the isolated schema/component fixture; owner is used for
// synthetic seed/oracles only. TestServer is not native TCP/TLS/browser proof.
[Collection("MfaHttp")]
public sealed class CompensationInverseHttpTests
{
    private const string Origin="https://rackclick.test";
    private const string ConsentHeader="X-RackClick-Consent-Id";
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static JsonObject J(object value)=>JsonSerializer.SerializeToNode(value,Json)!.AsObject();
    private static MethodInfo SeedMethod=>typeof(CompensationForwardCaptureIntegrationTests)
        .GetMethod("Seed",BindingFlags.Static|BindingFlags.NonPublic)??throw new InvalidOperationException("Original fixture seed unavailable");
    private sealed class Harness:IAsyncDisposable
    {
        private readonly object seed;
        private readonly Dictionary<string,string?> previous=new(StringComparer.Ordinal);
        private WebApplicationFactory<Program>? factory;
        private HttpClient? client;
        private readonly string token=Secrets.Token();
        private readonly string csrf;
        private Harness(object value){seed=value;csrf=Secrets.Csrf(token);}
        public T Get<T>(string name)=>(T)(seed.GetType().GetProperty(name)?.GetValue(seed)??throw new InvalidOperationException("Original fixture property unavailable"));
        public Actor Actor=>Get<Actor>("Actor");
        public Guid Customer=>Get<Guid>("Customer");
        public Guid Device=>Get<Guid[]>("Devices")[0];
        public Guid Group=>Get<Guid[]>("Groups")[0];
        public Guid Port=>Get<Guid[][]>("Ports")[0][1];
        public string Path(string suffix)=>$"/api/v1/customers/{Customer:D}/"+suffix;
        public static async Task<Harness> Create()
        {
            var task=(Task)SeedMethod.Invoke(null,null)!;await task;
            var h=new Harness(task.GetType().GetProperty("Result")!.GetValue(task)!);
            try
            {
                await using var owner=await Open(true);
                await Scalar(owner,"""
                  INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at)
                  VALUES(@token,@actor,@csrf,clock_timestamp()+interval '1 hour',clock_timestamp())
                  """,("token",Secrets.Digest(h.token)),("actor",h.Actor.Id),("csrf",Secrets.Digest(h.csrf)));
                h.SetEnvironment("ConnectionStrings__RackClick",Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")
                    ??throw new InvalidOperationException("Restricted runtime connection required"));
                h.SetEnvironment("PublicOrigin",Origin);h.SetEnvironment("MfaKeyStore__Enabled","false");
                h.factory=new WebApplicationFactory<Program>();
                h.client=h.factory.CreateClient(new WebApplicationFactoryClientOptions{BaseAddress=new Uri(Origin),HandleCookies=false,AllowAutoRedirect=false});
                return h;
            }
            catch{await h.DisposeAsync();throw;}
        }
        private void SetEnvironment(string key,string? value)
        {previous.Add(key,Environment.GetEnvironmentVariable(key));Environment.SetEnvironmentVariable(key,value);}
        public async Task<HttpResponseMessage> Send(HttpMethod method,string path,string? body=null,
            string? consent=null,bool cookie=true,string? origin=Origin,string? csrfOverride=null,bool actor=true,
            Guid? actorId=null,long revision=1,Guid? requestId=null,bool unknownLength=false,string mediaType="application/json",bool duplicateConsent=false)
        {
            using var request=new HttpRequestMessage(method,path);
            if(cookie)request.Headers.TryAddWithoutValidation("Cookie","RackClick.Session="+token);
            if(origin is not null)request.Headers.TryAddWithoutValidation("Origin",origin);
            request.Headers.TryAddWithoutValidation("X-RackClick-CSRF",csrfOverride??csrf);
            if(actor)request.Headers.TryAddWithoutValidation("X-RackClick-Actor",(actorId??Actor.Id).ToString("D"));
            request.Headers.TryAddWithoutValidation("If-Match",Revisions.ETag(revision));
            request.Headers.TryAddWithoutValidation("Idempotency-Key",(requestId??Guid.NewGuid()).ToString("D"));
            if(consent is not null)request.Headers.TryAddWithoutValidation(ConsentHeader,duplicateConsent?[consent,consent]:[consent]);
            if(body is not null)
            {
                request.Content=unknownLength?new UnknownLengthContent(Encoding.UTF8.GetBytes(body)):new StringContent(body,Encoding.UTF8,mediaType);
                request.Content.Headers.ContentType=new MediaTypeHeaderValue(mediaType);
            }
            if(consent==string.Empty)
            {
                // HttpClient/TestServer's normal header transport treated the
                // empty value as absent in the coordinator's red run. Use the
                // raw TestServer request context for this single case and assert
                // that the actual pipeline input contains one explicit value.
                // Authentication/middleware/handler are still the real Program.
                using var input=new MemoryStream(Encoding.UTF8.GetBytes(body??""),false);
                var context=await factory!.Server.SendAsync(c=>
                {
                    c.Request.Method=method.Method;c.Request.Scheme="https";c.Request.Host=new HostString("rackclick.test");c.Request.Path=path;
                    foreach(var pair in request.Headers)c.Request.Headers[pair.Key]=new Microsoft.Extensions.Primitives.StringValues(pair.Value.ToArray());
                    c.Request.Headers[ConsentHeader]=new Microsoft.Extensions.Primitives.StringValues(string.Empty);
                    c.Request.ContentType=mediaType;c.Request.ContentLength=input.Length;c.Request.Body=input;
                    Assert.True(c.Request.Headers.ContainsKey(ConsentHeader));Assert.Equal(1,c.Request.Headers[ConsentHeader].Count);
                },Ct);
                if(context.Response.Body.CanSeek)context.Response.Body.Position=0;
                using var reader=new StreamReader(context.Response.Body,Encoding.UTF8,leaveOpen:true);
                return new HttpResponseMessage((HttpStatusCode)context.Response.StatusCode){Content=new StringContent(await reader.ReadToEndAsync(Ct),Encoding.UTF8,"application/json")};
            }
            return await client!.SendAsync(request,Ct);
        }
        public Task<HttpResponseMessage> Command(string type,JsonObject payload,long revision=1,string? consent=null,Guid? requestId=null,
            bool unknownLength=false,string padding="")=>Send(HttpMethod.Post,Path("commands"),padding+J(new{type,payload}).ToJsonString(Json),
                consent,revision:revision,requestId:requestId,unknownLength:unknownLength);
        public async Task<JsonElement> Original()
        {
            using var result=await Command("ports.update",J(new{deviceId=Device,groupId=Group,groupType="rj45",portIds=new[]{Port},changes=new{label="HTTP changed port"}}));
            Assert.Equal(HttpStatusCode.OK,result.StatusCode);return await Body(result);
        }
        public async Task<JsonElement> Preview(Guid operation,long revision=2,bool redo=false)
        {
            using var result=await Send(HttpMethod.Post,Path("commands/preview"),J(new{type=redo?"operations.redo":"operations.compensate",payload=new{operationId=operation}}).ToJsonString(Json),revision:revision);
            Assert.Equal(HttpStatusCode.OK,result.StatusCode);var body=await Body(result);Assert.Equal(2,body.GetProperty("formatVersion").GetInt32());return body;
        }
        public string PreviewPath(Guid preview,string action)=>Path($"compensation/previews/{preview:D}/{action}");
        public async Task<JsonElement> Ack(JsonElement preview,long revision=2)
        {
            Guid id=preview.GetProperty("previewId").GetGuid();
            using var reserved=await Send(HttpMethod.Get,PreviewPath(id,"reserved-port-ids"),revision:revision);
            Assert.Equal(HttpStatusCode.OK,reserved.StatusCode);var ports=await Body(reserved);Assert.Equal(JsonValueKind.Array,ports.ValueKind);
            using var result=await Send(HttpMethod.Post,PreviewPath(id,"ack"),J(new{previewId=id,expectedRevision=revision,acknowledgedImpact=true,
                reservedPortIds=ports,acknowledgedReserved=ports.GetArrayLength()>0}).ToJsonString(Json),revision:revision,unknownLength:true);
            Assert.Equal(HttpStatusCode.OK,result.StatusCode);return await Body(result);
        }
        public async Task<string> State()
        {
            await using var db=await Open(true);var state=new StringBuilder();
            foreach(string table in new[]{"inventory_site","inventory_building","inventory_room","inventory_rack","inventory_device","inventory_port_group",
                "inventory_port","inventory_connection","inventory_connection_endpoint"})
            {
                string order=table=="inventory_connection_endpoint"?"connection_id,ordinal":"id";
                await using var q=new NpgsqlCommand($"SELECT to_jsonb(t)::text FROM public.{table} t WHERE systemhaus_id=@h AND customer_id=@c ORDER BY {order}",db);
                q.Parameters.AddWithValue("h",Actor.HouseId);q.Parameters.AddWithValue("c",Customer);
                await using var rows=await q.ExecuteReaderAsync(Ct);while(await rows.ReadAsync(Ct))state.AppendLine(table+":"+rows.GetString(0));
            }
            state.AppendLine((string)(await Scalar(db,"""
              SELECT jsonb_build_object('revision',(SELECT revision FROM customer WHERE id=@c),
                'audit',(SELECT count(*) FROM audit_event WHERE systemhaus_id=@h AND actor_id=@a),
                'operation',(SELECT count(*) FROM operation WHERE systemhaus_id=@h AND actor_id=@a),
                'metadata',(SELECT count(*) FROM inventory_compensation_operation_metadata WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a),
                'consentUse',(SELECT count(*) FROM inventory_compensation_consent_use WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a))::text
              """,("h",Actor.HouseId),("c",Customer),("a",Actor.Id)))!);
            return state.ToString();
        }
        public async Task<string> PortLabel()
        {await using var db=await Open(false);return (string)(await Scalar(db,"SELECT label FROM inventory_port WHERE systemhaus_id=@h AND customer_id=@c AND id=@id",("h",Actor.HouseId),("c",Customer),("id",Port)))!;}
        public async Task<long> Revision()
        {await using var db=await Open(false);return (long)(await Scalar(db,"SELECT revision FROM customer WHERE systemhaus_id=@h AND id=@c",("h",Actor.HouseId),("c",Customer)))!;}
        public async Task<string> ConsentRecords()
        {
            await using var db=await Open(false);return (string)(await Scalar(db,"""
              SELECT jsonb_build_object('preview',(SELECT count(*) FROM inventory_compensation_preview WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a),
                'consent',(SELECT count(*) FROM inventory_compensation_consent WHERE systemhaus_id=@h AND customer_id=@c AND actor_id=@a))::text
              """,("h",Actor.HouseId),("c",Customer),("a",Actor.Id)))!;
        }
        public async Task<string> NewSession()
        {
            string next=Secrets.Token();await using var db=await Open(true);
            await Scalar(db,"""
              INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at)
              VALUES(@token,@actor,@csrf,clock_timestamp()+interval '1 hour',clock_timestamp())
              """,("token",Secrets.Digest(next)),("actor",Actor.Id),("csrf",Secrets.Digest(Secrets.Csrf(next))));return next;
        }
        public void ReloadClient()
        {
            client!.Dispose();client=factory!.CreateClient(new WebApplicationFactoryClientOptions
                {BaseAddress=new Uri(Origin),HandleCookies=false,AllowAutoRedirect=false});
        }
        public async Task<HttpResponseMessage> GetOnlySession(string path,string? session=null)
        {
            // Reload reconstruction needs no client stack, actor header,
            // If-Match, Idempotency-Key, Origin or CSRF on this read-only GET.
            using var request=new HttpRequestMessage(HttpMethod.Get,path);
            request.Headers.TryAddWithoutValidation("Cookie","RackClick.Session="+(session??token));
            return await client!.SendAsync(request,Ct);
        }
        public async ValueTask DisposeAsync()
        {
            try{client?.Dispose();if(factory is not null)await factory.DisposeAsync();}
            finally
            {
                try{foreach(var pair in previous)Environment.SetEnvironmentVariable(pair.Key,pair.Value);}
                finally{await ((IAsyncDisposable)seed).DisposeAsync();}
            }
        }
    }
    private sealed class UnknownLengthContent(byte[] bytes):HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream,TransportContext? context)=>stream.WriteAsync(bytes).AsTask();
        protected override bool TryComputeLength(out long length){length=0;return false;}
    }
    private static async Task<NpgsqlConnection> Open(bool owner)
    {
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG")
            ??throw new InvalidOperationException("Isolated HTTP fixture required"));await db.OpenAsync(Ct);return db;
    }
    private static async Task<object?> Scalar(NpgsqlConnection db,string sql,params(string,object)[] values)
    {await using var query=new NpgsqlCommand(sql,db);foreach(var(name,value)in values)query.Parameters.AddWithValue(name,value);return await query.ExecuteScalarAsync(Ct);}
    private static async Task<JsonElement> Body(HttpResponseMessage response)
    {using var document=JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));return document.RootElement.Clone();}
    private static async Task Reject(HttpResponseMessage response,HttpStatusCode status,string error)
    {using(response){Assert.Equal(status,response.StatusCode);Assert.Equal(error,(await Body(response)).GetProperty("error").GetString());}}

    [Fact]
    public void BodyLimitExceptionsDoNotNormalizeDoubleSlashesIntoAnActionRoute()
    {
        var context=new DefaultHttpContext();context.Request.Method="POST";
        context.Request.Path=$"/api/v1/customers/{Guid.NewGuid():D}/compensation/previews/{Guid.NewGuid():D}/ack";
        Assert.True(InventoryCompensationEndpoints.IsAcknowledgementRequest(context.Request));
        context.Request.Path=context.Request.Path.Value!.Replace("/compensation/","//compensation/",StringComparison.Ordinal);
        Assert.False(InventoryCompensationEndpoints.IsAcknowledgementRequest(context.Request));
        context.Request.Path=$"/api/v1/customers/{Guid.NewGuid():D}//commands";
        Assert.False(InventoryCompensationEndpoints.IsCommandRequest(context.Request));
        context.Request.Path=$"/api/v1/customers/{Guid.NewGuid():D}";
        Assert.False(InventoryCompensationEndpoints.IsCommandRequest(context.Request));
    }

    [Fact]
    public async Task OriginalUndoRedoAndReplayUseActualHttpWithRestrictedRuntime()
    {
        await using var h=await Harness.Create();string originalLabel=await h.PortLabel();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid();
        var preview=await h.Preview(op);var consent=await h.Ack(preview);Guid request=Guid.NewGuid();
        using var undo=await h.Command("operations.compensate",J(new{operationId=op}),2,consent.GetProperty("consentId").GetGuid().ToString("D"),request);
        Assert.Equal(HttpStatusCode.OK,undo.StatusCode);var committed=await Body(undo);Assert.Equal("undoV2",committed.GetProperty("result").GetProperty("direction").GetString());
        Assert.Equal(originalLabel,await h.PortLabel());
        Guid undoId=committed.GetProperty("operationId").GetGuid();var redoPreview=await h.Preview(undoId,3,true);var redoConsent=await h.Ack(redoPreview,3);
        using var redo=await h.Command("operations.redo",J(new{operationId=undoId}),3,redoConsent.GetProperty("consentId").GetGuid().ToString("D"));
        Assert.Equal(HttpStatusCode.OK,redo.StatusCode);Assert.Equal("redoV2",(await Body(redo)).GetProperty("result").GetProperty("direction").GetString());
        Assert.Equal("HTTP changed port",await h.PortLabel());
        string beforeReplay=await h.State();using var replay=await h.Command("operations.compensate",J(new{operationId=op}),2,consent.GetProperty("consentId").GetGuid().ToString("D"),request);
        Assert.Equal(HttpStatusCode.OK,replay.StatusCode);Assert.True(JsonElement.DeepEquals(committed,await Body(replay)));Assert.Equal(beforeReplay,await h.State());
    }
    [Theory]
    [InlineData("")]
    [InlineData("not-a-uuid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task PresentInvalidConsentNeverFallsBackToLegacy(string header)
    {
        await using var h=await Harness.Create();var original=await h.Original();string state=await h.State();
        await Reject(await h.Command("operations.compensate",J(new{operationId=original.GetProperty("operationId").GetGuid()}),2,header),
            HttpStatusCode.UnprocessableEntity,"compensation_request_invalid");Assert.Equal(state,await h.State());
    }
    [Fact]
    public async Task DuplicateConsentHeaderIsRejectedWithoutMutation()
    {
        await using var h=await Harness.Create();var original=await h.Original();var preview=await h.Preview(original.GetProperty("operationId").GetGuid());var consent=await h.Ack(preview);string state=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands"),J(new{type="operations.compensate",payload=new{operationId=original.GetProperty("operationId").GetGuid()}}).ToJsonString(Json),
            consent.GetProperty("consentId").GetGuid().ToString("D"),revision:2,duplicateConsent:true),HttpStatusCode.UnprocessableEntity,"compensation_request_invalid");Assert.Equal(state,await h.State());
    }
    [Fact]
    public async Task ConsentOnOrdinaryCommandDoesNotSwitchToLegacy()
    {
        await using var h=await Harness.Create();string state=await h.State();
        await Reject(await h.Command("site.create",J(new{name="Must not exist"}),consent:Guid.NewGuid().ToString("D")),HttpStatusCode.UnprocessableEntity,"compensation_request_invalid");Assert.Equal(state,await h.State());
    }
    [Fact]
    public async Task NewCapturedOperationCannotUndoWithoutConsent()
    {
        await using var h=await Harness.Create();var original=await h.Original();string state=await h.State();
        await Reject(await h.Command("operations.compensate",J(new{operationId=original.GetProperty("operationId").GetGuid()}),2),HttpStatusCode.Conflict,"compensation_consent_required");Assert.Equal(state,await h.State());
    }
    [Fact]
    public async Task RedoWithoutConsentIsExplicitlyRejected()
    {
        await using var h=await Harness.Create();string state=await h.State();
        await Reject(await h.Command("operations.redo",J(new{operationId=Guid.NewGuid()})),HttpStatusCode.Conflict,"compensation_consent_required");Assert.Equal(state,await h.State());
    }
    [Fact]
    public async Task PreviewAndAcknowledgementRetainSessionOriginCsrfAndActorBoundary()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid();
        string body=J(new{type="operations.compensate",payload=new{operationId=op}}).ToJsonString(Json);
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands/preview"),body,cookie:false,revision:2),HttpStatusCode.Unauthorized,"authentication_required");
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands/preview"),body,origin:"https://evil.test",revision:2),HttpStatusCode.Forbidden,"origin_invalid");
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands/preview"),body,csrfOverride:"wrong",revision:2),HttpStatusCode.Forbidden,"csrf_invalid");
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands/preview"),body,actor:false,revision:2),HttpStatusCode.UnprocessableEntity,"actor_required");
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands/preview"),body,actorId:Guid.NewGuid(),revision:2),HttpStatusCode.Conflict,"actor_changed");
        var preview=await h.Preview(op);Guid id=preview.GetProperty("previewId").GetGuid();string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.PreviewPath(id,"ack"),"{}",cookie:false,revision:2),HttpStatusCode.Unauthorized,"authentication_required");
        await Reject(await h.Send(HttpMethod.Post,h.PreviewPath(id,"ack"),"{}",origin:"https://evil.test",revision:2),HttpStatusCode.Forbidden,"origin_invalid");
        await Reject(await h.Send(HttpMethod.Post,h.PreviewPath(id,"ack"),"{}",csrfOverride:"wrong",revision:2),HttpStatusCode.Forbidden,"csrf_invalid");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task PreviewCannotBeReadOrAcknowledgedThroughAnotherCustomer()
    {
        await using var h=await Harness.Create();var original=await h.Original();var preview=await h.Preview(original.GetProperty("operationId").GetGuid());Guid id=preview.GetProperty("previewId").GetGuid();
        string other=$"/api/v1/customers/{Guid.NewGuid():D}/compensation/previews/{id:D}/";
        await Reject(await h.Send(HttpMethod.Get,other+"reserved-port-ids"),HttpStatusCode.NotFound,"not_found");
        await Reject(await h.Send(HttpMethod.Post,other+"ack","{}",revision:2),HttpStatusCode.NotFound,"not_found");
    }
    [Fact]
    public async Task ReservedListMustBeAcknowledgedExactlyOverHttp()
    {
        await using var h=await Harness.Create();await using(var owner=await Open(true))await Scalar(owner,"UPDATE inventory_port SET status='reserved' WHERE id=@id",("id",h.Port));
        var original=await h.Original();var preview=await h.Preview(original.GetProperty("operationId").GetGuid());Assert.Equal(1,preview.GetProperty("reservedCount").GetInt64());
        Guid id=preview.GetProperty("previewId").GetGuid();string before=await h.State();
        using var invalid=await h.Send(HttpMethod.Post,h.PreviewPath(id,"ack"),J(new{previewId=id,expectedRevision=2,acknowledgedImpact=true,reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false}).ToJsonString(Json),revision:2);
        Assert.Contains(invalid.StatusCode,new[]{HttpStatusCode.Conflict,HttpStatusCode.UnprocessableEntity});Assert.Equal(before,await h.State());
        _=await h.Ack(preview);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OrdinaryCommandStaysAt16KiBEvenWhenLengthIsUnknown(bool unknownLength)
    {
        await using var h=await Harness.Create();string before=await h.State();
        await Reject(await h.Command("site.create",J(new{name="No oversized ordinary command"}),unknownLength:unknownLength,padding:new string(' ',17000)),HttpStatusCode.RequestEntityTooLarge,"request_too_large");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task GroupForwardCommandCanUseItsExplicit262144ByteProfile()
    {
        await using var h=await Harness.Create();Guid[] groups=h.Get<Guid[]>("Groups"),powerPorts=h.Get<Guid[]>("PowerPorts");Guid[][] ports=h.Get<Guid[][]>("Ports");
        var payload=J(new{deviceId=h.Device,groups=new object[]{new{id=groups[0],type="rj45",name="LAN",prefix="P",retainedPortIds=ports[0],addCount=1},
            new{id=h.Get<Guid>("PowerGroup"),type="power",name="Power",prefix="",retainedPortIds=powerPorts,addCount=0}},removedPortIds=Array.Empty<Guid>()});
        using var result=await h.Command("device.editPortGroups",payload,unknownLength:true,padding:new string(' ',17000));Assert.Equal(HttpStatusCode.OK,result.StatusCode);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GroupForwardPreviewCanUseItsExplicit262144ByteProfile(bool unknownLength)
    {
        await using var h=await Harness.Create();Guid[] groups=h.Get<Guid[]>("Groups"),powerPorts=h.Get<Guid[]>("PowerPorts");Guid[][] ports=h.Get<Guid[][]>("Ports");
        var payload=J(new{deviceId=h.Device,groups=new object[]{new{id=groups[0],type="rj45",name="LAN",prefix="P",retainedPortIds=ports[0],addCount=1},
            new{id=h.Get<Guid>("PowerGroup"),type="power",name="Power",prefix="",retainedPortIds=powerPorts,addCount=0}},removedPortIds=Array.Empty<Guid>()});
        string before=await h.State();
        using var result=await h.Send(HttpMethod.Post,h.Path("commands/preview"),new string(' ',17000)+J(new{type="device.editPortGroups",payload}).ToJsonString(Json),unknownLength:unknownLength);
        Assert.Equal(HttpStatusCode.OK,result.StatusCode);Assert.True((await Body(result)).TryGetProperty("confirmationToken",out _));Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task PreviewRemainsAtOrdinary16KiBLimit()
    {
        await using var h=await Harness.Create();string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands/preview"),new string(' ',17000)+J(new{type="operations.compensate",payload=new{operationId=Guid.NewGuid()}}).ToJsonString(Json),unknownLength:true),HttpStatusCode.RequestEntityTooLarge,"request_too_large");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task NativeAcknowledgementQuotaUsesTrustedCountForUnknownLengthStream()
    {
        await using var h=await Harness.Create();var original=await h.Original();var preview=await h.Preview(original.GetProperty("operationId").GetGuid());Guid id=preview.GetProperty("previewId").GetGuid();
        Assert.Equal(0,preview.GetProperty("reservedCount").GetInt64());string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.PreviewPath(id,"ack"),new string(' ',5000)+J(new{previewId=id,expectedRevision=2,acknowledgedImpact=true,
            reservedPortIds=Array.Empty<Guid>(),acknowledgedReserved=false}).ToJsonString(Json),revision:2,unknownLength:true),HttpStatusCode.RequestEntityTooLarge,"compensation_consent_body_too_large");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task InvalidAcknowledgementRouteDoesNotReceiveLargeBodyException()
    {
        await using var h=await Harness.Create();await Reject(await h.Send(HttpMethod.Post,h.Path("compensation/previews/not-a-uuid/ack"),new string(' ',17000)+"{}"),HttpStatusCode.RequestEntityTooLarge,"request_too_large");
    }
    [Fact]
    public async Task CommandWrongMediaTypeIsRejectedBeforeMutation()
    {
        await using var h=await Harness.Create();string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path("commands"),"{}",mediaType:"text/plain"),HttpStatusCode.UnsupportedMediaType,"content_type_invalid");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task CancelUncommittedV2IntentPreventsExecutionOfThatExactDigest()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid();
        var preview=await h.Preview(op);var consent=await h.Ack(preview);string reference=consent.GetProperty("consentId").GetGuid().ToString("D");
        Guid request=Guid.NewGuid();string body=J(new{type="operations.compensate",payload=new{operationId=op}}).ToJsonString(Json);
        using var cancel=await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),body,reference,revision:2,requestId:request);
        Assert.Equal(HttpStatusCode.OK,cancel.StatusCode);var cancelled=await Body(cancel);Assert.Equal("cancelled",cancelled.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null,cancelled.GetProperty("operation").ValueKind);Assert.Equal(2,await h.Revision());Assert.Equal("HTTP changed port",await h.PortLabel());
        string afterCancel=await h.State();
        await Reject(await h.Command("operations.compensate",J(new{operationId=op}),2,reference,request),HttpStatusCode.Conflict,"operation_cancelled");
        Assert.Equal(afterCancel,await h.State());
        using var repeated=await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),body,reference,revision:2,requestId:request);
        Assert.Equal(HttpStatusCode.OK,repeated.StatusCode);Assert.True(JsonElement.DeepEquals(cancelled,await Body(repeated)));Assert.Equal(afterCancel,await h.State());
    }
    [Fact]
    public async Task CancelCommittedV2IntentReturnsItsReceiptWithoutUndoingAgain()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid();var preview=await h.Preview(op);var consent=await h.Ack(preview);
        string reference=consent.GetProperty("consentId").GetGuid().ToString("D");Guid request=Guid.NewGuid();
        using var execute=await h.Command("operations.compensate",J(new{operationId=op}),2,reference,request);Assert.Equal(HttpStatusCode.OK,execute.StatusCode);var receipt=await Body(execute);
        string before=await h.State();using var cancel=await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),J(new{type="operations.compensate",payload=new{operationId=op}}).ToJsonString(Json),reference,revision:2,requestId:request);
        Assert.Equal(HttpStatusCode.OK,cancel.StatusCode);var result=await Body(cancel);Assert.Equal("committed",result.GetProperty("state").GetString());
        Assert.True(JsonElement.DeepEquals(receipt,result.GetProperty("operation")));Assert.Equal(before,await h.State());Assert.Equal(3,await h.Revision());
    }
    [Fact]
    public async Task CancellationDigestCannotBeReboundToAnotherConsent()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid();
        var first=await h.Ack(await h.Preview(op));var second=await h.Ack(await h.Preview(op));Guid request=Guid.NewGuid();
        string body=J(new{type="operations.compensate",payload=new{operationId=op}}).ToJsonString(Json);
        using var cancel=await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),body,first.GetProperty("consentId").GetGuid().ToString("D"),revision:2,requestId:request);
        Assert.Equal(HttpStatusCode.OK,cancel.StatusCode);string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),body,second.GetProperty("consentId").GetGuid().ToString("D"),revision:2,requestId:request),HttpStatusCode.Conflict,"request_id_reused");
        Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task InvalidConsentOnCancellationNeverFallsBackToV1()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid(),request=Guid.NewGuid();string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),J(new{type="operations.compensate",payload=new{operationId=op}}).ToJsonString(Json),
            "not-a-uuid",revision:2,requestId:request),HttpStatusCode.UnprocessableEntity,"compensation_request_invalid");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task CancellationRouteAndIdempotencyKeyMustMatch()
    {
        await using var h=await Harness.Create();string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path($"operations/{Guid.NewGuid():D}/cancel"),J(new{type="site.create",payload=new{name="No mismatched cancellation"}}).ToJsonString(Json)),
            HttpStatusCode.UnprocessableEntity,"request_id_mismatch");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task GroupCancellationCanUseItsExplicitLargeTransportWithoutChangingInventory()
    {
        await using var h=await Harness.Create();Guid[] groups=h.Get<Guid[]>("Groups"),powerPorts=h.Get<Guid[]>("PowerPorts");Guid[][] ports=h.Get<Guid[][]>("Ports");
        var payload=J(new{deviceId=h.Device,groups=new object[]{new{id=groups[0],type="rj45",name="LAN",prefix="P",retainedPortIds=ports[0],addCount=1},
            new{id=h.Get<Guid>("PowerGroup"),type="power",name="Power",prefix="",retainedPortIds=powerPorts,addCount=0}},removedPortIds=Array.Empty<Guid>()});
        Guid request=Guid.NewGuid();using var cancel=await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),new string(' ',17000)+J(new{type="device.editPortGroups",payload}).ToJsonString(Json),requestId:request);
        Assert.Equal(HttpStatusCode.OK,cancel.StatusCode);Assert.Equal("cancelled",(await Body(cancel)).GetProperty("state").GetString());Assert.Equal(1,await h.Revision());Assert.Equal("Synthetic port",await h.PortLabel());
        string before=await h.State();await Reject(await h.Command("device.editPortGroups",payload,requestId:request),HttpStatusCode.Conflict,"operation_cancelled");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task OrdinaryCancellationDoesNotInheritTheGroupBodyLimit()
    {
        await using var h=await Harness.Create();Guid request=Guid.NewGuid();string before=await h.State();
        await Reject(await h.Send(HttpMethod.Post,h.Path($"operations/{request:D}/cancel"),new string(' ',17000)+J(new{type="site.create",payload=new{name="No large ordinary cancellation"}}).ToJsonString(Json),
            requestId:request,unknownLength:true),HttpStatusCode.RequestEntityTooLarge,"request_too_large");Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task ImpactEndpointListsExactDirectionalNativeChangeWithoutMutatingInventory()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid op=original.GetProperty("operationId").GetGuid();var preview=await h.Preview(op);Guid id=preview.GetProperty("previewId").GetGuid();
        string before=await h.State();using var response=await h.Send(HttpMethod.Get,h.PreviewPath(id,"impact"));Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var impact=await Body(response);Assert.Equal(2,impact.GetProperty("formatVersion").GetInt32());Assert.Equal("undoV2",impact.GetProperty("direction").GetString());
        var changes=impact.GetProperty("changes");Assert.Equal(JsonValueKind.Array,changes.ValueKind);Assert.Equal(1,changes.GetArrayLength());Assert.Equal(1,preview.GetProperty("impactCount").GetInt64());
        var row=changes[0];Assert.Equal("inventory_port",row.GetProperty("table").GetString());Assert.Equal(h.Port,row.GetProperty("id").GetGuid());Assert.Equal(-1,row.GetProperty("ordinal").GetInt32());
        Assert.Equal("update",row.GetProperty("effect").GetString());Assert.Equal("HTTP changed port",row.GetProperty("before").GetProperty("label").GetString());
        Assert.Equal("Synthetic port",row.GetProperty("after").GetProperty("label").GetString());
        Assert.Equal(JsonValueKind.Null,row.GetProperty("before").GetProperty("watts").ValueKind);Assert.Equal(JsonValueKind.Null,row.GetProperty("after").GetProperty("watts").ValueKind);
        Assert.Equal(before,await h.State());
    }
    [Fact]
    public async Task EligibilityReconstructsOwnOriginalFromServerWithoutIssuingConsent()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid operation=original.GetProperty("operationId").GetGuid();
        string before=await h.State(),consents=await h.ConsentRecords();using var response=await h.GetOnlySession(h.Path("compensation/eligibility"));
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Equal(Revisions.ETag(2),response.Headers.ETag?.ToString());var state=await Body(response);
        Assert.Equal(2,state.GetProperty("formatVersion").GetInt32());Assert.Equal(h.Customer,state.GetProperty("customerId").GetGuid());Assert.Equal(2,state.GetProperty("revision").GetInt64());
        Assert.Equal(operation,state.GetProperty("causalOperationId").GetGuid());Assert.Equal(operation,state.GetProperty("originalOperationId").GetGuid());
        Assert.Equal("ports.update",state.GetProperty("sourceCommand").GetString());Assert.True(state.GetProperty("canUndo").GetBoolean());Assert.False(state.GetProperty("canRedo").GetBoolean());
        Assert.False(state.GetProperty("requiresLegacyPreview").GetBoolean());Assert.Equal(JsonValueKind.Null,state.GetProperty("unavailableCode").ValueKind);
        Assert.Equal(before,await h.State());Assert.Equal(consents,await h.ConsentRecords());
    }
    [Fact]
    public async Task EligibilityAfterUndoSurvivesClientReloadAndAnotherSession()
    {
        await using var h=await Harness.Create();var original=await h.Original();Guid operation=original.GetProperty("operationId").GetGuid();var consent=await h.Ack(await h.Preview(operation));
        using var undo=await h.Command("operations.compensate",J(new{operationId=operation}),2,consent.GetProperty("consentId").GetGuid().ToString("D"));
        Assert.Equal(HttpStatusCode.OK,undo.StatusCode);Guid causal=(await Body(undo)).GetProperty("operationId").GetGuid();
        using var observed=await h.GetOnlySession(h.Path("compensation/eligibility"));Assert.Equal(HttpStatusCode.OK,observed.StatusCode);var first=await Body(observed);
        Assert.Equal(causal,first.GetProperty("causalOperationId").GetGuid());Assert.Equal(operation,first.GetProperty("originalOperationId").GetGuid());
        Assert.False(first.GetProperty("canUndo").GetBoolean());Assert.True(first.GetProperty("canRedo").GetBoolean());Assert.Equal(3,first.GetProperty("revision").GetInt64());
        string nextSession=await h.NewSession();h.ReloadClient();string before=await h.State(),consents=await h.ConsentRecords();
        using var reloaded=await h.GetOnlySession(h.Path("compensation/eligibility"),nextSession);Assert.Equal(HttpStatusCode.OK,reloaded.StatusCode);
        Assert.Equal(Revisions.ETag(3),reloaded.Headers.ETag?.ToString());Assert.True(JsonElement.DeepEquals(first,await Body(reloaded)));
        Assert.Equal(before,await h.State());Assert.Equal(consents,await h.ConsentRecords());
    }
    [Fact]
    public async Task EligibilityWithReadButNoWriteReturnsForbiddenFlagsWithoutMutation()
    {
        await using var h=await Harness.Create();_=await h.Original();
        await using(var owner=await Open(true))await Scalar(owner,"""
          DELETE FROM permission_grant p USING user_group_member m
          WHERE p.user_group_id=m.group_id AND p.systemhaus_id=m.systemhaus_id AND m.user_id=@actor
            AND p.systemhaus_id=@h AND p.customer_id=@c AND p.capability IN('inventory.edit','inventory.delete')
          """,("actor",h.Actor.Id),("h",h.Actor.HouseId),("c",h.Customer));
        string before=await h.State(),consents=await h.ConsentRecords();using var response=await h.GetOnlySession(h.Path("compensation/eligibility"));
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);var result=await Body(response);
        Assert.False(result.GetProperty("canUndo").GetBoolean());Assert.False(result.GetProperty("canRedo").GetBoolean());Assert.Equal("forbidden",result.GetProperty("unavailableCode").GetString());
        Assert.Equal(before,await h.State());Assert.Equal(consents,await h.ConsentRecords());
    }
    [Fact]
    public async Task EligibilityForExistingCustomerOutsideScopeIsNotFound()
    {
        await using var h=await Harness.Create();Guid foreign=Guid.NewGuid();
        await using(var owner=await Open(true))await Scalar(owner,"INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@id,@h,'Synthetic foreign eligibility',1)",("id",foreign),("h",h.Actor.HouseId));
        string before=await h.State(),consents=await h.ConsentRecords();
        await Reject(await h.GetOnlySession($"/api/v1/customers/{foreign:D}/compensation/eligibility"),HttpStatusCode.NotFound,"not_found");
        Assert.Equal(before,await h.State());Assert.Equal(consents,await h.ConsentRecords());
    }
}

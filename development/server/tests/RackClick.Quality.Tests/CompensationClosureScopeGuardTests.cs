using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// I-02.06 closes the evidence gap, without altering the reviewed product.
// Reuse the frozen original/variant fixtures and the step56 native-state oracle.
// These are real PostgreSQL commands under its restricted runtime, not HTTP/GUI.
public sealed class CompensationClosureScopeGuardTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string[] Commands =
    [
        "building.create", "building.delete", "building.update", "connections.create", "connections.createBatch",
        "connections.disconnect", "connections.reconnect", "connections.update", "device.create", "device.createFromCatalog",
        "device.createFromPrivateTemplate", "device.createFromSharedTemplate", "device.createHardware", "device.delete",
        "device.editPortGroups", "device.move", "device.reorder", "device.update", "devices.delete", "operations.compensate",
        "ports.update", "rack.assignRoom", "rack.create", "rack.createHardware", "rack.delete", "rack.duplicate", "rack.update",
        "room.create", "room.delete", "room.update", "site.create", "site.delete", "site.update"
    ];

    public static IEnumerable<object[]> Scope => Commands.Concat(Enumerable.Range(1, 8).Select(i => $"V{i:00}"))
        .SelectMany(item => new[] { new object[] { item, false }, new object[] { item, true } });

    private static MethodInfo Method(Type type, string name) => type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("Reviewed fixture method missing");
    private sealed class Fixture(object value) : IAsyncDisposable
    {
        public object Value => value;
        public T Get<T>(string name) => (T)value.GetType().GetProperty(name)!.GetValue(value)!;
        public Actor Actor => Get<Actor>("Actor");
        public Guid Customer => Get<Guid>("Customer");
        public InventoryStore Store => Get<InventoryStore>("Store");
        public ValueTask DisposeAsync() => ((IAsyncDisposable)value).DisposeAsync();
    }
    private static async Task<Fixture> Seed()
    {
        var task = (Task)Method(typeof(CompensationForwardCaptureIntegrationTests), "Seed").Invoke(null, null)!;
        await task;
        return new(task.GetType().GetProperty("Result")!.GetValue(task)!);
    }
    private static object Adapter(Type outer, Fixture f)
    {
        string name = outer == typeof(CompensationInverseIntegrationTests) ? "OriginalFixture" : "Fixture";
        var type = outer.GetNestedType(name, BindingFlags.NonPublic) ?? throw new InvalidOperationException("Reviewed fixture adapter missing");
        // The adapter is not disposed: f alone owns the underlying fixture.
        return Activator.CreateInstance(type, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, [f.Value], null)!;
    }
    private static async Task<Guid> Original(Fixture f, string item)
    {
        string command = item == "operations.compensate" ? "ports.update" : item;
        JsonObject payload;
        if (item.StartsWith('V'))
        {
            (command, payload) = await (Task<(string, JsonObject)>)Method(typeof(CompensationInverseIntegrationTests), "Variant")
                .Invoke(null, [Adapter(typeof(CompensationInverseIntegrationTests), f), item])!;
        }
        else payload = (JsonObject)Method(typeof(CompensationForwardCaptureIntegrationTests), "Payload").Invoke(null, [f.Value, command])!;
        var receipt = await (Task<JsonObject>)Method(typeof(CompensationForwardCaptureIntegrationTests), "ExecuteOriginal")
            .Invoke(null, [f.Value, command, payload])!;
        return receipt["operationId"]!.GetValue<Guid>();
    }

    private sealed record Plan(InventoryCommandRequest Request, long Revision, Guid Consent, Guid RequestId);
    private static async Task<Plan> Prepare(Fixture f, Guid operation, bool redo, long revision)
    {
        var request = new InventoryCommandRequest(redo ? "operations.redo" : "operations.compensate",
            JsonSerializer.SerializeToElement(new { operationId = operation }, Json));
        var preview = await f.Store.PreviewCompensationV2(f.Actor, f.Customer, request, revision, Ct);
        Assert.Equal(redo ? "redoV2" : "undoV2", preview.Direction);
        using var bytes = new MemoryStream();
        await f.Store.WriteCompensationReservedPortsV2(f.Actor, f.Customer, preview.PreviewId, bytes, Ct);
        bytes.Position = 0;
        var reserved = (await JsonSerializer.DeserializeAsync<Guid[]>(bytes, Json, Ct))!;
        using var ack = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new
        {
            previewId = preview.PreviewId, expectedRevision = revision,
            acknowledgedImpact = true, reservedPortIds = reserved, acknowledgedReserved = reserved.Length > 0
        }, Json));
        var consent = await f.Store.AcknowledgeCompensationV2(f.Actor, f.Customer, preview.PreviewId, ack, Ct);
        Assert.NotEqual(Guid.Empty, consent.ConsentId);
        return new(request, revision, consent.ConsentId, Guid.NewGuid());
    }
    private static Task<string> Execute(Fixture f, Plan p) => f.Store.ExecuteCompensationV2(f.Actor, f.Customer, p.Request,
        p.Revision, p.RequestId, p.Consent, Ct);
    private static async Task<Guid> CommitControl(Fixture f, Guid operation, bool redo, long revision)
    {
        using var result = JsonDocument.Parse(await Execute(f, await Prepare(f, operation, redo, revision)));
        Assert.Equal(revision + 1, result.RootElement.GetProperty("revision").GetInt64());
        return result.RootElement.GetProperty("operationId").GetGuid();
    }
    private static async Task<NpgsqlConnection> OpenOwner()
    {
        var db = new NpgsqlConnection(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_OWNER_PG")
            ?? throw new InvalidOperationException("Fresh isolated PostgreSQL laboratory required"));
        await db.OpenAsync(Ct);
        return db;
    }
    private static async Task<object?> Sql(NpgsqlConnection db, string sql, params (string, object)[] args)
    {
        await using var command = new NpgsqlCommand(sql, db);
        foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task OtherActorCommit(Fixture f, long revision)
    {
        Guid other = Guid.NewGuid();
        string token = (Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")).ToUpperInvariant();
        string username = "scope_other_" + other.ToString("N");
        await using (var db = await OpenOwner())
            await Sql(db, """
              INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@other,@h,@name,'unusable synthetic fixture');
              INSERT INTO user_group_member(systemhaus_id,user_id,group_id)
                SELECT systemhaus_id,@other,group_id FROM user_group_member WHERE user_id=@actor;
              INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at)
                VALUES(@token,@other,@token,clock_timestamp()+interval '1 hour',clock_timestamp())
              """, ("other", other), ("h", f.Actor.HouseId), ("actor", f.Actor.Id), ("name", username), ("token", token));
        var actor = new Actor(other, f.Actor.HouseId, username) { SessionTokenHash = token };
        var request = new InventoryCommandRequest("site.create", JsonSerializer.SerializeToElement(new { name = "Preserved other actor site" }, Json));
        using var result = JsonDocument.Parse(await f.Store.Execute(actor, f.Customer, request, revision, Guid.NewGuid(), Ct));
        Assert.Equal(revision + 1, result.RootElement.GetProperty("revision").GetInt64());
    }
    private static async Task<string> State(Fixture f)
    {
        string native = await (Task<string>)Method(typeof(CompensationGuiFamilyGuardTests), "State")
            .Invoke(null, [Adapter(typeof(CompensationGuiFamilyGuardTests), f)])!;
        // Step56 covers nine native tables, revision, metadata/use, operation and audit.
        // Also compare every preview/consent/reserved-ACK row in this owned lab.
        var state = new StringBuilder(native);
        await using var db = await OpenOwner();
        foreach (string table in new[] { "inventory_compensation_preview", "inventory_compensation_consent",
            "inventory_compensation_native_preview", "inventory_compensation_native_reserved", "inventory_compensation_native_ack" })
            state.Append(await Sql(db, $"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]')::text FROM public.{table} t"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(state.ToString())));
    }

    [Theory, MemberData(nameof(Scope))]
    public async Task EveryPromisedInverseRejectsALaterOtherActorCommitWithoutAnyWrite(string item, bool redo)
    {
        await using var f = await Seed();
        Guid causal = await Original(f, item);
        long revision = 2;
        if (item == "operations.compensate")
        {
            // C20 is a typed causal control, never arbitrary recursive inversion:
            // O -> U -> R -> [U2 when testing redo] -> stale U2/R2 attempt.
            causal = await CommitControl(f, causal, false, revision++);
            causal = await CommitControl(f, causal, true, revision++);
        }
        if (redo) causal = await CommitControl(f, causal, false, revision++);
        var plan = await Prepare(f, causal, redo, revision);
        await OtherActorCommit(f, revision);
        string before = await State(f);
        var error = await Assert.ThrowsAsync<DomainError>(() => Execute(f, plan));
        Assert.Equal(412, error.Status);
        Assert.Equal(before, await State(f));
    }
}

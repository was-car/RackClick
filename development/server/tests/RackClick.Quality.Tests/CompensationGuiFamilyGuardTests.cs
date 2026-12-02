using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Additional integrated family guards for I-02.05. The original fixtures and
// all product methods are reused unchanged. These are not browser tests.
public sealed class CompensationGuiFamilyGuardTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly string[] NativeTables = ["inventory_site", "inventory_building", "inventory_room", "inventory_rack",
        "inventory_device", "inventory_port_group", "inventory_port", "inventory_connection", "inventory_connection_endpoint"];
    public static TheoryData<string> Families => new()
    {
        "site.create", "device.update", "connections.update", "device.createHardware",
        "device.createFromPrivateTemplate", "device.editPortGroups", "ports.update", "rack.duplicate"
    };
    private sealed class Fixture(object value) : IAsyncDisposable
    {
        public object Value => value;
        public T Get<T>(string name) => (T)value.GetType().GetProperty(name)!.GetValue(value)!;
        public Actor Actor => Get<Actor>("Actor");
        public Guid Customer => Get<Guid>("Customer");
        public InventoryStore Store => Get<InventoryStore>("Store");
        public ValueTask DisposeAsync() => ((IAsyncDisposable)value).DisposeAsync();
    }
    private static MethodInfo Forward(string name) => typeof(CompensationForwardCaptureIntegrationTests)
        .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static) ?? throw new InvalidOperationException("Frozen fixture missing");
    private static async Task<Fixture> Seed()
    {
        var task = (Task)Forward("Seed").Invoke(null, null)!; await task;
        return new(task.GetType().GetProperty("Result")!.GetValue(task)!);
    }
    private static async Task<NpgsqlConnection> Open(bool owner)
    {
        var db = new NpgsqlConnection(Environment.GetEnvironmentVariable(owner
            ? "RACKCLICK_TEST_COMPENSATION_OWNER_PG" : "RACKCLICK_TEST_COMPENSATION_PG")
            ?? throw new InvalidOperationException("New isolated PostgreSQL fixture required"));
        await db.OpenAsync(Ct);
        Assert.Equal(owner, await Sql(db, null, "SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()"));
        if (!owner) Assert.Equal(false, await Sql(db, null,
            "SELECT rolsuper OR has_schema_privilege(current_user,'public','CREATE') FROM pg_roles WHERE rolname=current_user"));
        return db;
    }
    private static async Task<object?> Sql(NpgsqlConnection db, NpgsqlTransaction? tx, string sql, params (string, object)[] args)
    {
        await using var command = new NpgsqlCommand(sql, db, tx);
        foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
        return await command.ExecuteScalarAsync(Ct);
    }
    private static async Task<JsonObject> Original(Fixture f, string type)
    {
        var payload = (JsonObject)Forward("Payload").Invoke(null, [f.Value, type])!;
        return await (Task<JsonObject>)Forward("ExecuteOriginal").Invoke(null, [f.Value, type, payload])!;
    }
    private static InventoryCommandRequest Undo(Guid operation) => new("operations.compensate",
        JsonSerializer.SerializeToElement(new { operationId = operation }, Json));
    private static Guid Operation(JsonObject result) => result["operationId"]!.GetValue<Guid>();
    private static async Task<Dictionary<string, string>> Native(Fixture f)
    {
        await using var db = await Open(true); await using var tx = await db.BeginTransactionAsync(Ct);
        await Sql(db, tx, "SET TRANSACTION READ ONLY; SET LOCAL TIME ZONE 'UTC'");
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string table in NativeTables)
        {
            string order = table == "inventory_connection_endpoint" ? "t.connection_id,t.ordinal" : "t.id";
            values.Add(table, (string)(await Sql(db, tx,
                $"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY {order}),'[]')::text FROM public.{table} t WHERE systemhaus_id=@h AND customer_id=@c",
                ("h", f.Actor.HouseId), ("c", f.Customer)))!);
        }
        await tx.CommitAsync(Ct); return values;
    }
    private static void EqualNative(Dictionary<string, string> expected, Dictionary<string, string> actual)
    { foreach (string table in NativeTables) Assert.Equal(expected[table], actual[table]); }
    private static async Task<string> State(Fixture f)
    {
        var rows = await Native(f); var state = new StringBuilder();
        foreach (string table in NativeTables) state.Append(table).Append(rows[table]);
        await using var db = await Open(true);
        state.Append(await Sql(db, null, "SELECT revision FROM customer WHERE systemhaus_id=@h AND id=@c", ("h", f.Actor.HouseId), ("c", f.Customer)));
        foreach (string table in new[] { "inventory_compensation_operation_metadata", "inventory_compensation_consent_use" })
            state.Append(await Sql(db, null, $"SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY to_jsonb(t)::text),'[]')::text FROM public.{table} t WHERE systemhaus_id=@h AND customer_id=@c",
                ("h", f.Actor.HouseId), ("c", f.Customer)));
        state.Append(await Sql(db, null, "SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY id),'[]')::text FROM audit_event t WHERE systemhaus_id=@h AND after_json->>'customerId'=@c",
            ("h", f.Actor.HouseId), ("c", f.Customer.ToString("D"))));
        state.Append(await Sql(db, null, "SELECT coalesce(jsonb_agg(to_jsonb(t) ORDER BY request_id),'[]')::text FROM operation t WHERE systemhaus_id=@h AND result_json->>'customerId'=@c",
            ("h", f.Actor.HouseId), ("c", f.Customer.ToString("D"))));
        return state.ToString();
    }
    private sealed record Plan(InventoryCommandRequest Request, CompensationV2Preview Preview, Guid Consent, Guid RequestId);
    private static async Task<Plan> Prepare(Fixture f, Guid operation)
    {
        var request = Undo(operation); var preview = await f.Store.PreviewCompensationV2(f.Actor, f.Customer, request, 2, Ct);
        using var bytes = new MemoryStream(); await f.Store.WriteCompensationReservedPortsV2(f.Actor, f.Customer, preview.PreviewId, bytes, Ct);
        bytes.Position = 0; var reserved = (await JsonSerializer.DeserializeAsync<Guid[]>(bytes, Json, Ct))!;
        using var ack = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new { previewId = preview.PreviewId, expectedRevision = 2,
            acknowledgedImpact = true, reservedPortIds = reserved, acknowledgedReserved = reserved.Length > 0 }, Json));
        var consent = await f.Store.AcknowledgeCompensationV2(f.Actor, f.Customer, preview.PreviewId, ack, Ct);
        return new(request, preview, consent.ConsentId, Guid.NewGuid());
    }
    private static Task<string> Execute(Fixture f, Plan p) => f.Store.ExecuteCompensationV2(f.Actor, f.Customer, p.Request, 2, p.RequestId, p.Consent, Ct);

    [Theory, MemberData(nameof(Families))]
    public async Task LaterOtherActorCommitRejectsEveryFamilyWithoutTouchingItsRows(string type)
    {
        await using var f = await Seed(); var original = await Original(f, type); var plan = await Prepare(f, Operation(original));
        Guid other = Guid.NewGuid(); string token = (Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")).ToUpperInvariant();
        await using (var db = await Open(true))
            await Sql(db, null, """
              INSERT INTO app_user(id,systemhaus_id,username,password_hash) VALUES(@other,@h,@name,'unusable synthetic fixture');
              INSERT INTO user_group_member(systemhaus_id,user_id,group_id) SELECT systemhaus_id,@other,group_id FROM user_group_member WHERE user_id=@actor;
              INSERT INTO app_session(token_hash,user_id,csrf_hash,expires_at,mfa_verified_at) VALUES(@token,@other,@token,clock_timestamp()+interval '1 hour',clock_timestamp())
              """, ("other", other), ("h", f.Actor.HouseId), ("actor", f.Actor.Id), ("name", "synthetic_other_" + other.ToString("N")), ("token", token));
        var actor = new Actor(other, f.Actor.HouseId, "synthetic_other_" + other.ToString("N")) { SessionTokenHash = token };
        var unrelated = new InventoryCommandRequest("site.create", JsonSerializer.SerializeToElement(new { name = "Other actor preserved site" }, Json));
        await f.Store.Execute(actor, f.Customer, unrelated, 2, Guid.NewGuid(), Ct);
        string before = await State(f);
        var error = await Assert.ThrowsAsync<DomainError>(() => Execute(f, plan));
        Assert.Equal(412, error.Status); Assert.Equal(before, await State(f));
    }

    [Theory, MemberData(nameof(Families))]
    public async Task RealDeletedAndReinsertedUuidIsNotOverwrittenByHistoricalInverse(string type)
    {
        await using var f = await Seed(); var original = await Original(f, type); var plan = await Prepare(f, Operation(original));
        var rows = await Native(f);
        string table = type switch { "site.create" => "inventory_site", "rack.duplicate" => "inventory_rack",
            "connections.update" => "inventory_connection", "device.editPortGroups" or "ports.update" => "inventory_port", _ => "inventory_device" };
        Guid target = type is "device.editPortGroups" or "ports.update" ? f.Get<Guid[][]>("Ports")[0][1] : original["result"]!["resourceId"]!.GetValue<Guid>();
        string field = table == "inventory_connection" ? "note" : table == "inventory_port" ? "label" : "name";
        var targets = JsonNode.Parse(rows[table])!.AsArray(); var item = targets.Single(row => row!["id"]!.GetValue<string>() == target.ToString("D"))!;
        item[field] = "Unrelated replacement owns this UUID"; rows[table] = targets.ToJsonString(Json);
        await using (var db = await Open(true))
        {
            string oldXmin = (string)(await Sql(db, null, $"SELECT xmin::text FROM public.{table} WHERE id=@id", ("id", target)))!;
            await using var tx = await db.BeginTransactionAsync(Ct);
            // Owner replaces only this synthetic customer's fixture, in FK order;
            // every UUID is retained and one touched value is deliberately foreign.
            foreach (string name in NativeTables.Reverse()) await Sql(db, tx,
                $"DELETE FROM public.{name} WHERE systemhaus_id=@h AND customer_id=@c", ("h", f.Actor.HouseId), ("c", f.Customer));
            foreach (string name in NativeTables)
            {
                string columns = (string)(await Sql(db, tx,
                    "SELECT string_agg(quote_ident(attname),',' ORDER BY attnum) FROM pg_attribute WHERE attrelid=to_regclass(@name) AND attnum>0 AND NOT attisdropped AND attgenerated=''",
                    ("name", "public." + name)))!;
                await Sql(db, tx, $"INSERT INTO public.{name}({columns}) SELECT {columns} FROM jsonb_populate_recordset(NULL::public.{name},CAST(@rows AS jsonb))", ("rows", rows[name]));
            }
            await tx.CommitAsync(Ct);
            Assert.NotEqual(oldXmin, (string)(await Sql(db, null, $"SELECT xmin::text FROM public.{table} WHERE id=@id", ("id", target)))!);
        }
        string replacement = await State(f);
        var error = await Assert.ThrowsAsync<DomainError>(() => Execute(f, plan));
        Assert.Equal(409, error.Status); Assert.Equal(replacement, await State(f));
    }

    [Theory, MemberData(nameof(Families))]
    public async Task CorruptEvidenceContextAfterConsentCannotMutateAnyFamily(string type)
    {
        await using var f = await Seed(); var original = await Original(f, type); var plan = await Prepare(f, Operation(original));
        await using (var db = await Open(true)) await Sql(db, null, """
          UPDATE inventory_compensation_evidence_manifest SET context_json=jsonb_set(context_json,'{customerId}',to_jsonb(CAST(@alien AS text)))
          WHERE evidence_id=(SELECT evidence_id FROM inventory_compensation_operation_metadata WHERE operation_id=@operation)
          """, ("alien", Guid.NewGuid().ToString("D")), ("operation", Operation(original)));
        string before = await State(f);
        var error = await Assert.ThrowsAsync<DomainError>(() => Execute(f, plan));
        Assert.Equal(409, error.Status); Assert.Equal(before, await State(f));
    }

    [Theory, MemberData(nameof(Families))]
    public async Task AuditFailureRollsBackEveryFamilyIncludingConsentAndRevision(string type)
    {
        await using var f = await Seed(); var original = await Original(f, type); var plan = await Prepare(f, Operation(original));
        string before = await State(f); string hook = "i0205_" + Guid.NewGuid().ToString("N");
        await using var owner = await Open(true);
        await Sql(owner, null, $"""
          CREATE FUNCTION public.{hook}() RETURNS trigger LANGUAGE plpgsql AS $$BEGIN RAISE EXCEPTION 'synthetic audit rejection'; END$$;
          CREATE TRIGGER {hook} BEFORE INSERT ON public.audit_event FOR EACH ROW
          WHEN(NEW.actor_id='{f.Actor.Id:D}'::uuid) EXECUTE FUNCTION public.{hook}()
          """);
        try { await Assert.ThrowsAsync<PostgresException>(() => Execute(f, plan)); Assert.Equal(before, await State(f)); }
        finally { await Sql(owner, null, $"DROP TRIGGER {hook} ON public.audit_event; DROP FUNCTION public.{hook}()"); }
        // The failed transaction did not consume the consent: the exact intention
        // may now commit once without issuing another preview or acknowledgement.
        await Execute(f, plan); string committed = await State(f);
        await Execute(f, plan); Assert.Equal(committed, await State(f));
    }

    [Theory, MemberData(nameof(Families))]
    public async Task TwoObservedWaitingExecutionsCommitOneInverseAndReturnOneReceipt(string type)
    {
        await using var f = await Seed(); var expected = await Native(f); var original = await Original(f, type); var plan = await Prepare(f, Operation(original));
        await using var blocker = await Open(true); await using var transaction = await blocker.BeginTransactionAsync(Ct);
        int blockerId = (int)(await Sql(blocker, transaction, "SELECT pg_backend_pid()"))!;
        await Sql(blocker, transaction, "SELECT id FROM systemhaus WHERE id=@id FOR UPDATE", ("id", f.Actor.HouseId));
        var first = Execute(f, plan); var second = Execute(f, plan);
        bool observed = false;
        try
        {
            await using var observer = await Open(true);
            for (int attempt = 0; attempt < 120; attempt++)
            {
                // A database owner is deliberately not pg_read_all_stats: other
                // users' wait_event_type may be hidden. pg_locks exposes real
                // ungranted locks; follow also a soft blocker queued behind the
                // first runtime transaction, rather than requiring two direct
                // edges to the owner lock.
                long waiting = (long)(await Sql(observer, null, """
                  WITH RECURSIVE blocked(pid) AS(
                    SELECT DISTINCT l.pid FROM pg_locks l WHERE NOT l.granted AND @pid=ANY(pg_blocking_pids(l.pid))
                    UNION
                    SELECT l.pid FROM pg_locks l JOIN blocked b ON b.pid=ANY(pg_blocking_pids(l.pid)) WHERE NOT l.granted
                  ) SELECT count(DISTINCT pid) FROM blocked
                  """, ("pid", blockerId)))!;
                if (waiting >= 2)
                {
                    long oldVisibility = (long)(await Sql(observer, null,
                        "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND wait_event_type='Lock' AND @pid=ANY(pg_blocking_pids(pid))", ("pid", blockerId)))!;
                    Console.WriteLine($"Synthetic observer: ungranted chained runtime waits={waiting}; old direct wait_event view={oldVisibility}");
                    observed = true; break;
                }
                await Task.Delay(25, Ct);
            }
        }
        finally { await transaction.RollbackAsync(CancellationToken.None); }
        string[] results = await Task.WhenAll(first, second);
        Assert.True(observed, "Both runtime transactions must actually wait on the held house lock");
        // Fresh commit is serializer JSON; replay is PostgreSQL jsonb text.
        // Key order/whitespace differ while every typed receipt field is equal.
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(results[0]), JsonNode.Parse(results[1])));
        EqualNative(expected, await Native(f));
        await using var db = await Open(false);
        Assert.Equal(3L, await Sql(db, null, "SELECT revision FROM customer WHERE id=@id", ("id", f.Customer)));
        Assert.Equal(2L, await Sql(db, null, "SELECT count(*) FROM inventory_compensation_operation_metadata WHERE customer_id=@id", ("id", f.Customer)));
        string committed = await State(f); await Execute(f, plan); Assert.Equal(committed, await State(f));
    }
}

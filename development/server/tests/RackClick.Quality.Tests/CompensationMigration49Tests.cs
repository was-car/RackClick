using Npgsql;
using RackClick.Domain;
using RackClick.Server;
using System.Security.Cryptography;
using Xunit;

namespace RackClick.Quality.Tests;

[CollectionDefinition("CompensationSchema49",DisableParallelization=true)]
public sealed class CompensationSchema49Collection;

// Runner: NEW inventory48 database, WITHOUT laboratory components applied.
// The runtime role is generated rc_runtime_<32hex>. Each owner test rolls back
// migration49, preserving a reusable source48 between test methods/classes.
[Collection("CompensationSchema49")]
public sealed class CompensationMigration49Tests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    internal static string RuntimeRole=>new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")).Username
        ??throw new InvalidOperationException("Isolated runtime role required");
    internal static async Task<NpgsqlConnection> Open(bool owner=true)
    {
        var db=new NpgsqlConnection(Environment.GetEnvironmentVariable(owner?"RACKCLICK_TEST_COMPENSATION_OWNER_PG":"RACKCLICK_TEST_COMPENSATION_PG"));await db.OpenAsync(Ct);
        await using var check=new NpgsqlCommand("SELECT current_user=pg_get_userbyid(datdba) FROM pg_database WHERE datname=current_database()",db);
        Assert.Equal(owner,(bool)(await check.ExecuteScalarAsync(Ct))!);return db;
    }
    internal static async Task<object?> Sql(NpgsqlConnection db,NpgsqlTransaction? tx,string text,params(string,object)[]values)
    {await using var cmd=new NpgsqlCommand(text,db,tx);foreach(var(n,v)in values)cmd.Parameters.AddWithValue(n,v);return await cmd.ExecuteScalarAsync(Ct);}
    internal static Task Apply49(NpgsqlConnection db,NpgsqlTransaction tx)
    {Assert.Equal(49,SchemaMigrations.LatestVersion);return SchemaMigrations.Apply(db,tx,Ct);}
    [Fact]
    public void RegisteredMigration49IncludesEveryComponentAndPreservesThe48Bytes()
    {
        Assert.Equal(49,SchemaMigrations.LatestVersion);
        string folder=Path.Combine(AppContext.BaseDirectory,"database");
        Assert.Equal("e730ac80059aac986a086aa6c7737bdd0c3f8a24c3c653cc365c2ea9c3d7e210",Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(folder,"048-mfa-loss-startup.sql")))));
        string sql=File.ReadAllText(Path.Combine(folder,"049-inventory-compensation-v2.sql"));
        Assert.Equal(15,sql.Split("-- BEGIN COMPONENT ",StringSplitOptions.None).Length-1);
        Assert.Contains("-- BEGIN COMPONENT compensation-inverse-admission-v2.sql",sql,StringComparison.Ordinal);
        Assert.Contains("-- BEGIN COMPONENT compensation-journal-legacy-ports-v2.sql",sql,StringComparison.Ordinal);
    }
    [Fact]
    public async Task Migration49IsAdditiveAndDoesNotFabricateEvidenceForAnOldOperation()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        Assert.Equal(48L,await Sql(db,tx,"SELECT count(*) FROM schema_migration"));
        Guid old=Guid.NewGuid(),request=Guid.NewGuid();
        await Sql(db,tx,"""
          INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            SELECT @old,h.id,u.id,@request,'fixture.pre49',h.id,'{"literal":0.12345678901234567890123456789}', '{"old":true}'
            FROM systemhaus h JOIN app_user u ON u.systemhaus_id=h.id ORDER BY u.id LIMIT 1;
          """,("old",old),("request",request));
        object? bytes=await Sql(db,tx,"SELECT before_json::text||'|'||after_json::text FROM audit_event WHERE id=@id",("id",old));
        await Apply49(db,tx);Assert.Equal(49L,await Sql(db,tx,"SELECT count(*) FROM schema_migration"));
        Assert.Equal(21L,await Sql(db,tx,"SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='r' AND c.relname LIKE 'inventory_compensation_%'"));
        Assert.Equal(bytes,await Sql(db,tx,"SELECT before_json::text||'|'||after_json::text FROM audit_event WHERE id=@id",("id",old)));
        Assert.Equal(0L,await Sql(db,tx,"SELECT count(*) FROM inventory_compensation_operation_metadata"));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task ApplyingTheRegistered49AgainIsIdempotentInTheCallerTransaction()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);
        object? digest=await Sql(db,tx,"SELECT digest FROM schema_migration WHERE version=49");await SchemaMigrations.Apply(db,tx,Ct);
        Assert.Equal(digest,await Sql(db,tx,"SELECT digest FROM schema_migration WHERE version=49"));Assert.Equal(49L,await Sql(db,tx,"SELECT count(*) FROM schema_migration"));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task CallerRollbackRemoves49ObjectsAndItsReceiptTogether()
    {
        await using var db=await Open();await using(var tx=await db.BeginTransactionAsync(Ct)){await Apply49(db,tx);await tx.RollbackAsync(Ct);}
        Assert.Equal(48L,await Sql(db,null,"SELECT count(*) FROM schema_migration"));
        Assert.Equal(true,await Sql(db,null,"SELECT to_regclass('public.inventory_compensation_operation_metadata') IS NULL"));
    }
    [Fact]
    public async Task AChangedHistorical48DigestIsRejectedBeforeAny49ObjectIsCreated()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await Sql(db,tx,"UPDATE schema_migration SET digest=repeat('F',64) WHERE version=48");
        var error=await Assert.ThrowsAsync<DomainError>(()=>SchemaMigrations.Apply(db,tx,Ct));Assert.Equal("migration_digest_mismatch",error.Code);
        Assert.Equal(true,await Sql(db,tx,"SELECT to_regclass('public.inventory_compensation_operation_metadata') IS NULL"));await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RuntimeGrantsRemoveBroadAndColumnWritesButKeepInventoryAndTheNarrowLock()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);await Apply49(db,tx);
        string role=new NpgsqlCommandBuilder().QuoteIdentifier(RuntimeRole);
        await Sql(db,tx,$"GRANT SELECT,INSERT,UPDATE,DELETE ON public.inventory_compensation_operation_metadata TO {role}; GRANT UPDATE(request_sha256) ON public.inventory_compensation_operation_metadata TO {role};");
        object? inventoryRights=await Sql(db,tx,"SELECT has_table_privilege(@role,'public.inventory_port','UPDATE,DELETE')",("role",RuntimeRole));
        await CompensationSchemaAdministration.GrantRuntimeAsync(db,tx,RuntimeRole,Ct);
        Assert.Equal(0L,await Sql(db,tx,"""
          SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
          WHERE n.nspname='public' AND c.relkind='r' AND c.relname LIKE 'inventory_compensation_%'
            AND (NOT has_table_privilege(@role,c.oid,'SELECT') OR NOT has_table_privilege(@role,c.oid,'INSERT')
              OR has_table_privilege(@role,c.oid,'UPDATE,DELETE,TRUNCATE,REFERENCES,TRIGGER,MAINTAIN')
              OR has_any_column_privilege(@role,c.oid,'UPDATE'))
          """,("role",RuntimeRole)));
        Assert.Equal(inventoryRights,await Sql(db,tx,"SELECT has_table_privilege(@role,'public.inventory_port','UPDATE,DELETE')",("role",RuntimeRole)));
        Assert.Equal(true,await Sql(db,tx,"SELECT has_sequence_privilege(@role,'public.inventory_compensation_journal_event_event_id_seq','USAGE') AND has_sequence_privilege(@role,'public.inventory_compensation_journal_event_event_id_seq','SELECT') AND NOT has_sequence_privilege(@role,'public.inventory_compensation_journal_event_event_id_seq','UPDATE')",("role",RuntimeRole)));
        Assert.Equal(true,await Sql(db,tx,"SELECT has_function_privilege(@role,'public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)','EXECUTE')",("role",RuntimeRole)));
        Assert.Equal(0L,await Sql(db,tx,"SELECT count(*) FROM pg_proc p CROSS JOIN LATERAL aclexplode(coalesce(p.proacl,acldefault('f',p.proowner))) a WHERE p.oid='public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)'::regprocedure AND a.grantee=0 AND a.privilege_type='EXECUTE'"));
        await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task RuntimeCannotInvokeTheOwnerGrantHelper()
    {
        await using var db=await Open(false);await using var tx=await db.BeginTransactionAsync(Ct);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.GrantRuntimeAsync(db,tx,RuntimeRole,Ct));Assert.Equal(403,error.Status);await tx.RollbackAsync(Ct);
    }
    [Fact]
    public async Task AnUntrustedRoleIdentifierIsRejectedWithoutCreatingAnything()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        var error=await Assert.ThrowsAsync<DomainError>(()=>CompensationSchemaAdministration.GrantRuntimeAsync(db,tx,"x;CREATE ROLE unexpected",Ct));Assert.Equal(422,error.Status);
        Assert.Equal(false,await Sql(db,tx,"SELECT EXISTS(SELECT 1 FROM pg_roles WHERE rolname='unexpected')"));await tx.RollbackAsync(Ct);
    }
}

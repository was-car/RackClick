using Npgsql;
using NpgsqlTypes;
using RackClick.Domain;
using System.Data;

namespace RackClick.Server;

public sealed record CompensationRestoreValidation(long Groups,long Journals,long Operations,long Sources,long HistoricalConsents);

/// <summary>Owner-only schema51 administration. Never an HTTP/runtime authority.
/// The caller owns the transaction, deployment marker, recovery and commit.</summary>
public static class CompensationSchemaAdministration
{
    private static readonly string[] Tables=["inventory_compensation_evidence_manifest","inventory_compensation_evidence_part",
        "inventory_compensation_group_document","inventory_compensation_group_row","inventory_compensation_group_row_part","inventory_compensation_group_validation",
        "inventory_compensation_journal_document","inventory_compensation_journal_event","inventory_compensation_journal_validation",
        "inventory_compensation_journal_rows_document","inventory_compensation_journal_rows_row","inventory_compensation_journal_rows_part","inventory_compensation_journal_rows_validation",
        "inventory_compensation_preview","inventory_compensation_consent","inventory_compensation_consent_use",
        "inventory_compensation_native_preview","inventory_compensation_native_reserved","inventory_compensation_native_ack",
        "inventory_compensation_operation_metadata","inventory_compensation_operation_source"];
    private static DomainError Invalid()=>new(409,"compensation_restore_invalid");
    private static NpgsqlCommand Cmd(NpgsqlConnection db,NpgsqlTransaction tx,string sql,params(string,object)[]values)
    {var cmd=new NpgsqlCommand(sql,db,tx);foreach(var(n,v)in values)cmd.Parameters.AddWithValue(n,v);return cmd;}
    private static void Active(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {ct.ThrowIfCancellationRequested();if(db.State!=ConnectionState.Open||!ReferenceEquals(tx.Connection,db))throw new InvalidOperationException("Active owner transaction required");}
    private static async Task Owner(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {
        await using var cmd=Cmd(db,tx,"""
          SELECT current_user=session_user AND current_user=pg_get_userbyid(d.datdba) AND NOT r.rolsuper
          FROM pg_database d JOIN pg_roles r ON r.rolname=current_user WHERE d.datname=current_database()
          """);if(await cmd.ExecuteScalarAsync(ct)is not true)throw new DomainError(403,"compensation_owner_required");
    }
    private static async Task Schema51(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {
        int registered=SchemaMigrations.LatestVersion;
        if(registered!=51)throw new DomainError(409,"compensation_schema51_required");
        await using(var cmd=Cmd(db,tx,"SELECT version FROM public.schema_migration ORDER BY version"))
        await using(var rows=await cmd.ExecuteReaderAsync(ct))
        {
            for(int i=1;i<=registered;i++)if(!await rows.ReadAsync(ct)||rows.GetInt32(0)!=i)throw new DomainError(409,"compensation_schema51_required");
            if(await rows.ReadAsync(ct))throw new DomainError(409,"compensation_schema51_required");
        }
        // All51 receipts were already proven present: Apply verifies their SQL
        // digests only. It cannot bootstrap or silently upgrade an older source.
        await SchemaMigrations.Apply(db,tx,ct);
        await using var tables=Cmd(db,tx,"""
          SELECT count(*) FROM unnest(@tables) t(name) LEFT JOIN pg_namespace n ON n.nspname='public'
            LEFT JOIN pg_class c ON c.relnamespace=n.oid AND c.relname=t.name
          WHERE c.oid IS NULL OR c.relkind<>'r' OR c.relowner<>(SELECT oid FROM pg_roles WHERE rolname=current_user)
          """);tables.Parameters.AddWithValue("tables",NpgsqlDbType.Array|NpgsqlDbType.Text,Tables);
        if(await tables.ExecuteScalarAsync(ct)is not 0L)throw new DomainError(409,"compensation_schema51_required");
    }
    public static async Task GrantRuntimeAsync(NpgsqlConnection db,NpgsqlTransaction tx,string runtimeRole,CancellationToken ct)
    {
        Active(db,tx,ct);await Owner(db,tx,ct);
        if(runtimeRole is null||runtimeRole.Length!=43||!runtimeRole.StartsWith("rc_runtime_",StringComparison.Ordinal)
            ||!runtimeRole.AsSpan(11).ToString().All(c=>c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            throw new DomainError(422,"compensation_runtime_role_invalid");
        await Schema51(db,tx,ct);
        await using(var role=Cmd(db,tx,"""
          SELECT r.oid<>d.datdba AND NOT r.rolsuper AND NOT r.rolcreatedb AND NOT r.rolcreaterole
            AND NOT r.rolbypassrls AND NOT r.rolreplication
            AND NOT EXISTS(SELECT 1 FROM pg_auth_members m WHERE m.member=r.oid)
            AND NOT has_schema_privilege(r.oid,'public','CREATE')
            AND NOT has_database_privilege(r.oid,d.oid,'CREATE,TEMP')
          FROM pg_roles r CROSS JOIN pg_database d WHERE r.rolname=@role AND d.datname=current_database()
          """,("role",runtimeRole)))if(await role.ExecuteScalarAsync(ct)is not true)throw new DomainError(403,"compensation_runtime_role_rejected");
        string point="rcc_grants49_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            using var quote=new NpgsqlCommandBuilder();string role=quote.QuoteIdentifier(runtimeRole);
            foreach(string table in Tables)
            {
                // Table names are the closed schema49 list. Column names come
                // from those actual owner-owned relations, never request text.
                var columns=new List<string>();
                await using(var query=Cmd(db,tx,"SELECT attname FROM pg_attribute WHERE attrelid=to_regclass(@table) AND attnum>0 AND NOT attisdropped ORDER BY attnum",("table","public."+table)))
                await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))columns.Add(quote.QuoteIdentifier(rows.GetString(0)));
                string fields=string.Join(',',columns),target="public."+quote.QuoteIdentifier(table);
                await using var change=Cmd(db,tx,$"""
                  REVOKE ALL PRIVILEGES ON TABLE {target} FROM PUBLIC,{role};
                  REVOKE SELECT({fields}),INSERT({fields}),UPDATE({fields}),REFERENCES({fields}) ON TABLE {target} FROM PUBLIC,{role};
                  GRANT SELECT,INSERT ON TABLE {target} TO {role};
                  """);await change.ExecuteNonQueryAsync(ct);
            }
            await using(var change=Cmd(db,tx,$"""
              REVOKE ALL PRIVILEGES ON SEQUENCE public.inventory_compensation_journal_event_event_id_seq FROM PUBLIC,{role};
              GRANT USAGE,SELECT ON SEQUENCE public.inventory_compensation_journal_event_event_id_seq TO {role};
              REVOKE ALL PRIVILEGES ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) FROM PUBLIC,{role};
              GRANT EXECUTE ON FUNCTION public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid) TO {role};
              """))await change.ExecuteNonQueryAsync(ct);
            await tx.ReleaseAsync(point,ct);
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Schema49 grant rollback failed",original,cleanup);}throw;
        }
    }
    private static async Task Require(NpgsqlConnection db,NpgsqlTransaction tx,string sql,CancellationToken ct)
    {await using var cmd=Cmd(db,tx,sql);if(await cmd.ExecuteScalarAsync(ct)is not true)throw Invalid();}
    private static async Task<long> Count(NpgsqlConnection db,NpgsqlTransaction tx,string sql,CancellationToken ct)
    {await using var cmd=Cmd(db,tx,sql);return(long)(await cmd.ExecuteScalarAsync(ct)??throw Invalid());}
    public static async Task<CompensationRestoreValidation> ValidateRestoreAsync(NpgsqlConnection db,NpgsqlTransaction tx,CancellationToken ct)
    {
        Active(db,tx,ct);await Owner(db,tx,ct);await Schema51(db,tx,ct);
        foreach(string queue in CompensationBackupRestoreContract.ValidationQueueTables)
            if(await Count(db,tx,"SELECT count(*) FROM "+queue,ct)!=0)throw new DomainError(409,"compensation_restore_queue_not_empty");
        try
        {
            // A native restore inserts device rows before their ports. Deferred
            // triggers and this explicit final scan validate the restored map;
            // receipt/digest checks alone do not prove JSON reference integrity.
            await Require(db,tx,"""
              SELECT NOT EXISTS(SELECT 1 FROM public.inventory_device d
                WHERE d.properties ? 'rackclickInternalTopologyV1' AND
                  (public.rc_internal_json_compact_size(d.properties-'rackclickInternalTopologyV1')>8192
                    OR public.rc_internal_topology_valid(d.systemhaus_id,d.customer_id,d.id,d.properties->'rackclickInternalTopologyV1') IS NOT TRUE))
              """,ct);
            // --no-acl restores a function's default ACL, including PUBLIC
            // EXECUTE. Validation diagnoses this; only the explicit owner grant
            // step may revoke it. Never repair permissions while validating.
            await Require(db,tx,"""
              SELECT EXISTS(SELECT 1 FROM pg_proc p WHERE p.oid=to_regprocedure('public.rc_comp_consent_lock(text,uuid,uuid,uuid,uuid,text,uuid)')
                AND p.proowner=(SELECT oid FROM pg_roles WHERE rolname=current_user) AND p.prosecdef
                AND p.proconfig=ARRAY['search_path=pg_catalog']::text[]
                AND NOT EXISTS(SELECT 1 FROM aclexplode(coalesce(p.proacl,acldefault('f',p.proowner))) acl
                  WHERE acl.grantee=0 AND acl.privilege_type='EXECUTE'))
              """,ct);
            // Never enqueue old xids, regenerate rows, change origins, consume
            // pending consents or impose a current TTL/causal/live-source fence.
            await Require(db,tx,"""
              SELECT NOT EXISTS(SELECT 1 FROM public.inventory_compensation_group_document d
                WHERE NOT public.rc_comp_group_storage_valid(d.evidence_id)
                  OR NOT public.rc_comp_group_graph_valid(d.evidence_id) OR NOT public.rc_comp_group_legacy_binding_valid(d.evidence_id)
                  OR NOT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata m
                    WHERE m.mode='original' AND m.operation_id=d.source_operation_id AND m.request_id=d.source_request_id
                      AND m.systemhaus_id=d.systemhaus_id AND m.customer_id=d.customer_id AND m.actor_id=d.actor_id AND m.resource_id=d.resource_id
                      AND m.source_command=d.source_command AND m.before_revision=d.before_revision AND m.after_revision=d.after_revision
                      AND m.evidence_id=d.evidence_id AND m.evidence_kind='group' AND m.evidence_root_sha256=d.root_sha256
                      AND m.original_operation_id=m.operation_id AND m.causal_operation_id=m.operation_id
                      AND m.guard_profile=2 AND m.digest_profile='inventory-request-v1' AND m.consent_id IS NULL))
                AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_document d
                  WHERE NOT public.rc_comp_journal_storage_valid(d.operation_id)
                    OR NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document r WHERE r.evidence_id=d.operation_id))
                AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document d
                  WHERE NOT public.rc_comp_journal_rows_storage_valid(d.evidence_id)
                    OR NOT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata m
                      WHERE m.mode='original' AND m.operation_id=d.source_operation_id AND m.request_id=d.source_request_id
                        AND m.systemhaus_id=d.systemhaus_id AND m.customer_id=d.customer_id AND m.actor_id=d.actor_id AND m.resource_id=d.resource_id
                        AND m.source_command=d.source_command AND m.before_revision=d.before_revision AND m.after_revision=d.after_revision
                        AND m.evidence_id=d.evidence_id AND m.evidence_kind='journal' AND m.evidence_root_sha256=d.root_sha256
                        AND m.original_operation_id=m.operation_id AND m.causal_operation_id=m.operation_id
                        AND m.guard_profile=2 AND m.digest_profile='inventory-request-v1' AND m.consent_id IS NULL))
              """,ct);
            await Require(db,tx,"""
              SELECT NOT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata m
                WHERE NOT public.rc_comp_operation_metadata_valid(m.operation_id)
                  OR (m.evidence_kind='group' AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_group_document g
                    WHERE g.evidence_id=m.evidence_id AND g.systemhaus_id=m.systemhaus_id AND g.customer_id=m.customer_id AND g.actor_id=m.actor_id
                      AND g.resource_id=m.resource_id AND g.source_operation_id=m.original_operation_id AND g.source_command=m.source_command AND g.root_sha256=m.evidence_root_sha256))
                  OR (m.evidence_kind='journal' AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_journal_rows_document j
                    WHERE j.evidence_id=m.evidence_id AND j.systemhaus_id=m.systemhaus_id AND j.customer_id=m.customer_id AND j.actor_id=m.actor_id
                      AND j.resource_id=m.resource_id AND j.source_operation_id=m.original_operation_id AND j.source_command=m.source_command AND j.root_sha256=m.evidence_root_sha256))
                  OR (m.mode='original' AND m.source_command IN('device.createFromCatalog','device.createFromPrivateTemplate','device.createFromSharedTemplate','device.createHardware','rack.createHardware')
                    AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_source s WHERE s.original_operation_id=m.operation_id)))
                AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_source s WHERE NOT public.rc_comp_operation_source_valid(s.original_operation_id))
              """,ct);
            await Require(db,tx,"""
              SELECT NOT EXISTS(SELECT 1 FROM public.inventory_compensation_preview p
                WHERE NOT EXISTS(SELECT 1 FROM public.audit_event a JOIN public.operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
                  WHERE a.id=p.original_operation_id AND a.systemhaus_id=p.systemhaus_id AND a.actor_id=p.actor_id AND a.resource_id=p.resource_id
                    AND a.before_json->>'customerId'=p.customer_id::text AND a.after_json->>'customerId'=p.customer_id::text
                    AND o.result_json->>'customerId'=p.customer_id::text AND o.result_json->>'requestId'=a.request_id::text AND o.result_json->>'operationId'=a.id::text)
                OR NOT EXISTS(SELECT 1 FROM public.audit_event a JOIN public.operation o ON o.systemhaus_id=a.systemhaus_id AND o.actor_id=a.actor_id AND o.request_id=a.request_id
                  WHERE a.id=p.causal_operation_id AND a.systemhaus_id=p.systemhaus_id AND a.actor_id=p.actor_id AND a.resource_id=p.resource_id
                    AND a.before_json->>'customerId'=p.customer_id::text AND a.after_json->>'customerId'=p.customer_id::text
                    AND o.result_json->>'customerId'=p.customer_id::text AND o.result_json->>'requestId'=a.request_id::text AND o.result_json->>'operationId'=a.id::text
                    AND a.after_json->'revision'=to_jsonb(p.expected_revision) AND o.result_json->'revision'=to_jsonb(p.expected_revision)))
              AND NOT EXISTS(SELECT 1 FROM public.inventory_compensation_consent c LEFT JOIN public.inventory_compensation_preview p ON p.preview_id=c.preview_id
                WHERE p.preview_id IS NULL OR ROW(c.systemhaus_id,c.customer_id,c.actor_id,c.epoch,c.session_binding_sha256,c.expires_at,c.reserved_profile,c.reserved_count)
                  IS DISTINCT FROM ROW(p.systemhaus_id,p.customer_id,p.actor_id,p.epoch,p.session_binding_sha256,p.expires_at,p.reserved_profile,p.reserved_count)
                  OR c.acknowledged_at<p.issued_at OR c.acknowledged_at>=p.expires_at OR NOT public.rc_comp_consent_reservations_valid(c.consent_id))
              """,ct);
            await Require(db,tx,"""
              SELECT NOT EXISTS(SELECT 1 FROM public.inventory_compensation_consent_use u
                LEFT JOIN public.inventory_compensation_consent c ON c.consent_id=u.consent_id
                LEFT JOIN public.inventory_compensation_preview p ON p.preview_id=c.preview_id
                LEFT JOIN public.operation o ON o.systemhaus_id=u.systemhaus_id AND o.actor_id=u.actor_id AND o.request_id=u.request_id
                LEFT JOIN public.audit_event a ON a.id=u.operation_id
                WHERE c.consent_id IS NULL OR p.preview_id IS NULL OR o.request_id IS NULL OR a.id IS NULL
                  OR ROW(u.systemhaus_id,u.customer_id,u.actor_id) IS DISTINCT FROM ROW(c.systemhaus_id,c.customer_id,c.actor_id)
                  OR u.used_at<c.acknowledged_at OR u.used_at>=c.expires_at OR o.request_hash IS DISTINCT FROM u.request_sha256
                  OR a.systemhaus_id IS DISTINCT FROM u.systemhaus_id OR a.actor_id IS DISTINCT FROM u.actor_id OR a.request_id IS DISTINCT FROM u.request_id
                  OR a.resource_id IS DISTINCT FROM p.resource_id OR o.result_json->>'customerId' IS DISTINCT FROM u.customer_id::text
                  OR o.result_json->>'requestId' IS DISTINCT FROM u.request_id::text OR o.result_json->>'operationId' IS DISTINCT FROM u.operation_id::text
                  OR o.result_json->'revision' IS DISTINCT FROM to_jsonb(p.expected_revision+1)
                  OR a.before_json->>'customerId' IS DISTINCT FROM u.customer_id::text OR a.after_json->>'customerId' IS DISTINCT FROM u.customer_id::text
                  OR a.before_json->'revision' IS DISTINCT FROM to_jsonb(p.expected_revision) OR a.after_json->'revision' IS DISTINCT FROM to_jsonb(p.expected_revision+1)
                  OR NOT EXISTS(SELECT 1 FROM public.inventory_compensation_operation_metadata m
                    WHERE m.operation_id=u.operation_id AND m.request_id=u.request_id AND m.consent_id=u.consent_id
                      AND m.systemhaus_id=u.systemhaus_id AND m.customer_id=u.customer_id AND m.actor_id=u.actor_id
                      AND m.request_sha256=u.request_sha256 AND m.mode IN('undo','redo') AND m.guard_profile=2
                      AND m.digest_profile='inventory-request-v2-consent'))
              """,ct);
            long groups=await VerifyDocuments(db,tx,true,ct),journals=await VerifyDocuments(db,tx,false,ct);
            return new(groups,journals,await Count(db,tx,"SELECT count(*) FROM public.inventory_compensation_operation_metadata",ct),
                await Count(db,tx,"SELECT count(*) FROM public.inventory_compensation_operation_source",ct),
                await Count(db,tx,"SELECT count(*) FROM public.inventory_compensation_consent_use",ct));
        }
        catch(DomainError error)when(error.Status is 404 or 422){throw Invalid();}
        catch(PostgresException){throw Invalid();}
    }
    private static async Task<long> VerifyDocuments(NpgsqlConnection db,NpgsqlTransaction tx,bool group,CancellationToken ct)
    {
        Guid? after=null;long count=0;
        while(true)
        {
            CompensationEvidenceContext context;
            // Keyset pagination keeps one tiny header and one streaming section
            // in memory. No complete document, audit bundle or global UUID set.
            string sql=group?"""
              SELECT d.evidence_id,d.systemhaus_id,d.customer_id,d.actor_id,d.source_operation_id,d.source_request_id,d.resource_id,d.source_command,
                d.row_schema_profile,d.before_revision,d.after_revision,d.source_result_sha256,
                (SELECT count(*) FROM public.inventory_compensation_group_row r WHERE r.evidence_id=d.evidence_id AND r.section='beforeGroups')
              FROM public.inventory_compensation_group_document d WHERE(@after::uuid IS NULL OR d.evidence_id>@after) ORDER BY d.evidence_id LIMIT 1
              """:"""
              SELECT d.evidence_id,d.systemhaus_id,d.customer_id,d.actor_id,d.source_operation_id,d.source_request_id,d.resource_id,d.source_command,
                d.row_schema_profile,d.before_revision,d.after_revision,d.source_result_sha256,
                (SELECT count(*) FROM public.inventory_compensation_journal_rows_row r WHERE r.evidence_id=d.evidence_id AND r.phase='before' AND r.table_name='inventory_site')
              FROM public.inventory_compensation_journal_rows_document d WHERE(@after::uuid IS NULL OR d.evidence_id>@after) ORDER BY d.evidence_id LIMIT 1
              """;
            await using(var cmd=Cmd(db,tx,sql))
            {
                cmd.Parameters.AddWithValue("after",NpgsqlDbType.Uuid,(object?)after??DBNull.Value);
                await using var row=await cmd.ExecuteReaderAsync(ct);if(!await row.ReadAsync(ct))break;
                context=new(row.GetGuid(0),row.GetGuid(1),row.GetGuid(2),row.GetGuid(3),row.GetGuid(4),row.GetGuid(5),row.GetGuid(6),row.GetString(7),
                    row.GetString(8),row.GetInt64(9),row.GetInt64(10),row.GetString(11),group?"beforeGroups":"before.inventory_site",row.GetInt64(12));
            }
            if(group)await CompensationGroupEvidenceRepository.VerifyAsync(db,tx,context,ct);
            else await CompensationJournalEvidenceRepository.VerifyAsync(db,tx,context,ct);
            after=context.EvidenceId;count=checked(count+1);
        }
        return count;
    }
}

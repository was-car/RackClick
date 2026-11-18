using RackClick.Domain;
using System.Text.Json;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    private static string InverseDeltaSql(bool group)=>!group?"""
      SELECT table_name,row_id,row_ordinal,first_old,last_new FROM public.rc_comp_journal_reduced(@ev)
      """:"""
      WITH before_rows AS(SELECT CASE section WHEN 'beforeGroups' THEN 'inventory_port_group' WHEN 'beforePorts' THEN 'inventory_port'
          WHEN 'beforeConnections' THEN 'inventory_connection' ELSE 'inventory_connection_endpoint' END table_name,row_id,row_ordinal,row_data
        FROM public.inventory_compensation_group_row WHERE evidence_id=@ev
          AND section IN('beforeGroups','beforePorts','beforeConnections','beforeConnectionEndpoints')),
      after_rows AS(SELECT CASE section WHEN 'afterGroups' THEN 'inventory_port_group' WHEN 'afterPorts' THEN 'inventory_port'
          WHEN 'afterConnections' THEN 'inventory_connection' ELSE 'inventory_connection_endpoint' END table_name,row_id,row_ordinal,row_data
        FROM public.inventory_compensation_group_row WHERE evidence_id=@ev
          AND section IN('afterGroups','afterPorts','afterConnections','afterConnectionEndpoints'))
      SELECT table_name,row_id,row_ordinal,b.row_data first_old,a.row_data last_new
        FROM before_rows b FULL JOIN after_rows a USING(table_name,row_id,row_ordinal)
      """;
    private static string InverseImpactDescriptor(string expression)=>$"""
      CASE WHEN {expression} IS NULL THEN NULL ELSE(
        SELECT coalesce(jsonb_object_agg(k,v) FILTER(WHERE octet_length(v::text)<=8192),jsonb_build_object())
          ||jsonb_build_object('_omittedFields',coalesce(jsonb_agg(jsonb_build_object('field',k,'utf8Bytes',octet_length(v::text),
             'sha256',encode(sha256(convert_to(v::text,'UTF8')),'hex'))) FILTER(WHERE octet_length(v::text)>8192),'[]'::jsonb))
        FROM jsonb_each({expression}) field(k,v) WHERE k IN('id','site_id','building_id','room_id','rack_id','device_id','group_id',
          'connection_id','ordinal','port_id','kind','type','name','location','size_u','sort_order','poe_budget','hardware_profile_key',
          'hardware_profile_revision','mount_parent_id','mount_slot_key','prefix','gn','label','status','poe','watts','color','face',
          'power_role','connector_family','note','patch','created_at','properties')) END
      """;
    /// <summary>Exact typed impact enumeration, streamed one bounded descriptor
    /// at a time. Huge individual values have size/hash annotations; their full
    /// source stays in the verified evidence. No all-row managed allocation.</summary>
    public async Task WriteCompensationImpactV2(Actor actor,Guid customer,Guid previewId,Stream destination,CancellationToken ct)
    {
        await using var db=await source.OpenConnectionAsync(ct);await using var tx=await db.BeginTransactionAsync(ct);
        long revision=await InventoryInverseAuthority.AcquireAsync(db,tx,actor,customer,Guid.NewGuid(),ct);
        var stored=await ReadStoredInversePreview(db,tx,actor,customer,previewId,false,ConsentIssuer,ct);
        var candidate=await RevalidatePreview(db,tx,actor,customer,stored,revision,ct);
        await using var writer=new Utf8JsonWriter(destination);writer.WriteStartObject();writer.WriteNumber("formatVersion",2);
        writer.WriteString("direction",candidate.Consent.Direction);writer.WriteString("originalOperationId",candidate.Original.OperationId);
        writer.WriteString("causalOperationId",candidate.Causal.OperationId);writer.WriteString("evidenceRootSha256",candidate.Original.EvidenceRootSha256);
        writer.WriteNumber("impactCount",candidate.ImpactCount);writer.WriteStartArray("changes");
        string sql="WITH delta AS MATERIALIZED("+InverseDeltaSql(candidate.Original.EvidenceKind=="group")+") SELECT table_name,row_id,row_ordinal,"+
            InverseImpactDescriptor(candidate.Redo?"first_old":"last_new")+","+InverseImpactDescriptor(candidate.Redo?"last_new":"first_old")+
            " FROM delta WHERE first_old IS DISTINCT FROM last_new ORDER BY table_name,row_id,row_ordinal";
        long count=0;
        await using(var query=Cmd(db,tx,sql,("ev",candidate.Evidence.EvidenceId)))
        await using(var rows=await query.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))
        {
            count=checked(count+1);writer.WriteStartObject();writer.WriteString("table",rows.GetString(0));writer.WriteString("id",rows.GetGuid(1));
            writer.WriteNumber("ordinal",rows.GetInt16(2));bool before= !rows.IsDBNull(3),after= !rows.IsDBNull(4);
            writer.WriteString("effect",!before?"restore":!after?"delete":"update");
            for(int column=3;column<=4;column++)
            {
                writer.WritePropertyName(column==3?"before":"after");
                if(rows.IsDBNull(column))writer.WriteNullValue();
                else
                {
                    // At most the closed field count times8192 plus annotations.
                    // JSON numbers remain JSON text; never cast NUMERIC to double.
                    using var descriptor=JsonDocument.Parse(rows.GetString(column));descriptor.RootElement.WriteTo(writer);
                }
            }
            writer.WriteEndObject();if(writer.BytesPending>=32768)await writer.FlushAsync(ct);
        }
        if(count!=candidate.ImpactCount)throw InverseConflict();
        await CommitInversePreview(db,tx,actor,customer,candidate,previewId,ct);
        // A failure before commit leaves the JSON deliberately unfinished.
        writer.WriteEndArray();writer.WriteEndObject();await writer.FlushAsync(ct);
    }
}

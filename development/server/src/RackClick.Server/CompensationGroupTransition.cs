using Npgsql;
using RackClick.Domain;

namespace RackClick.Server;

/// <summary>Exact row transition only. Caller supplies current authority/fence and
/// the shared physical validator; neither is inferred from evidence hashes.</summary>
public static class CompensationGroupTransition
{
    // Admission has already locked the complete typed scope. Read-only preview
    // shares the exact current membership/absence checks used by the mutation.
    public static async Task ValidateCurrentAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext identity,
        bool redo,CancellationToken ct)
    {
        string from=redo?"before":"after",to=redo?"after":"before";
        await Match(db,tx,identity,from,ct);await Absence(db,tx,identity,from,to,ct);
    }
    public static Task ApplyAsync(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext identity,
        bool redo,IReadOnlyCollection<Guid> confirmedReserved,Func<CancellationToken,Task> validateTarget,CancellationToken ct)
        =>Apply(db,tx,identity,redo,confirmedReserved,validateTarget,ct);

    private sealed record Shape(string Table,string Section,string Columns,bool Endpoint=false)
    {
        public string Key(string alias)=>Endpoint?$"{alias}.connection_id,{alias}.ordinal":$"{alias}.id";
        public string Join(string a,string b)=>Endpoint?$"{a}.connection_id={b}.connection_id AND {a}.ordinal={b}.ordinal":$"{a}.id={b}.id";
        public string RowKey(string live,string evidence)=>Endpoint?$"{live}.connection_id={evidence}.row_id AND {live}.ordinal={evidence}.row_ordinal":$"{live}.id={evidence}.row_id";
        public string Data(string a)=>Table=="inventory_connection"?$"to_jsonb({a})||jsonb_build_object('created_at',to_char({a}.created_at AT TIME ZONE 'UTC','YYYY-MM-DD\"T\"HH24:MI:SS.US\"+00:00\"'))":$"to_jsonb({a})";
    }
    private static readonly Shape[] Shapes=[
        new("inventory_port_group","Groups","id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order"),
        new("inventory_port","Ports","id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,color,face,power_role,properties"),
        new("inventory_connection","Connections","id,systemhaus_id,customer_id,note,color,patch,properties,created_at"),
        new("inventory_connection_endpoint","ConnectionEndpoints","systemhaus_id,customer_id,connection_id,ordinal,port_id",true)];
    private static DomainError Conflict()=>new(409,"compensation_state_conflict");
    private static NpgsqlCommand Cmd(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,string sql,params(string,object)[]values)
    {
        var command=new NpgsqlCommand(sql,db,tx);command.Parameters.AddWithValue("ev",c.EvidenceId);command.Parameters.AddWithValue("h",c.SystemhausId);
        command.Parameters.AddWithValue("c",c.CustomerId);command.Parameters.AddWithValue("d",c.ResourceId);
        foreach(var(name,value)in values)command.Parameters.AddWithValue(name,value);return command;
    }
    private static string Incident(string connection)=>$"""
        EXISTS(SELECT 1 FROM inventory_connection_endpoint ep JOIN inventory_port p ON p.id=ep.port_id
          WHERE ep.connection_id={connection} AND p.systemhaus_id=@h AND p.customer_id=@c AND p.device_id=@d)
        """;
    private static string Scope(Shape s,string a)=>s.Section switch
    {
        "Groups" or "Ports"=>$"{a}.systemhaus_id=@h AND {a}.customer_id=@c AND {a}.device_id=@d",
        "Connections"=>$"{a}.systemhaus_id=@h AND {a}.customer_id=@c AND "+Incident(a+".id"),
        _=>$"{a}.systemhaus_id=@h AND {a}.customer_id=@c AND ("+Incident(a+".connection_id")+")"
    };
    private static async Task Require(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,string sql,CancellationToken ct,params(string,object)[]values)
    {await using var command=Cmd(db,tx,c,sql,values);if(await command.ExecuteScalarAsync(ct)is not true)throw Conflict();}
    private static async Task LockRows(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,CancellationToken ct)
    {
        // House/customer and identity precede these locks at the authorized caller.
        foreach(var(table,predicate,order)in new[]{
            ("inventory_device","t.id=@d OR EXISTS(SELECT 1 FROM inventory_compensation_group_row e WHERE e.evidence_id=@ev AND e.section='externalDeviceAnchors' AND e.row_id=t.id)","t.id"),
            ("inventory_port_group","t.device_id=@d OR EXISTS(SELECT 1 FROM inventory_compensation_group_row e WHERE e.evidence_id=@ev AND e.section='externalGroupAnchors' AND e.row_id=t.id)","t.id"),
            ("inventory_port","t.device_id=@d OR EXISTS(SELECT 1 FROM inventory_compensation_group_row e WHERE e.evidence_id=@ev AND e.section='externalPortAnchors' AND e.row_id=t.id)","t.id"),
            ("inventory_connection",Incident("t.id")+" OR EXISTS(SELECT 1 FROM inventory_compensation_group_row e WHERE e.evidence_id=@ev AND e.section IN ('beforeConnections','afterConnections') AND e.row_id=t.id)","t.id"),
            ("inventory_connection_endpoint",Incident("t.connection_id")+" OR EXISTS(SELECT 1 FROM inventory_compensation_group_row e WHERE e.evidence_id=@ev AND e.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints') AND e.row_id=t.connection_id)","t.connection_id,t.ordinal")})
        {
            await using var command=Cmd(db,tx,c,$"SELECT 1 FROM {table} t WHERE t.systemhaus_id=@h AND t.customer_id=@c AND ({predicate}) ORDER BY {order} FOR UPDATE");
            await using var reader=await command.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct)){}
        }
    }
    private static async Task Match(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,string side,CancellationToken ct)
    {
        foreach(var s in Shapes)
            await Require(db,tx,c,$"""
              SELECT NOT EXISTS(SELECT 1 FROM {s.Table} t LEFT JOIN inventory_compensation_group_row e
                 ON e.evidence_id=@ev AND e.section=@section AND {s.RowKey("t","e")}
                 WHERE {Scope(s,"t")} AND (e.row_id IS NULL OR {s.Data("t")} IS DISTINCT FROM e.row_data))
               AND NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row e LEFT JOIN {s.Table} t
                 ON {s.RowKey("t","e")} AND t.systemhaus_id=@h AND t.customer_id=@c
                 WHERE e.evidence_id=@ev AND e.section=@section AND (t.customer_id IS NULL OR {s.Data("t")} IS DISTINCT FROM e.row_data))
              """,ct,("section",side+s.Section));
        foreach(var(table,section)in new[]{("inventory_device","deviceAnchor"),("inventory_device","externalDeviceAnchors"),("inventory_port_group","externalGroupAnchors"),("inventory_port","externalPortAnchors")})
            await Require(db,tx,c,$"""
              SELECT NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row e LEFT JOIN {table} t
                ON t.id=e.row_id AND t.systemhaus_id=@h AND t.customer_id=@c
                WHERE e.evidence_id=@ev AND e.section=@section AND (t.id IS NULL OR to_jsonb(t) IS DISTINCT FROM e.row_data))
              """,ct,("section",section));
    }
    private static async Task Absence(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,string from,string to,CancellationToken ct)
    {
        foreach(var s in Shapes)
            await Require(db,tx,c,$"""
               SELECT NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row e JOIN {s.Table} t ON {s.RowKey("t","e")}
                WHERE e.evidence_id=@ev AND e.section=@target AND NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row old
                 WHERE old.evidence_id=@ev AND old.section=@source AND old.row_id=e.row_id AND old.row_ordinal=e.row_ordinal))
               """,ct,("target",to+s.Section),("source",from+s.Section));
        // A remote endpoint may have acquired an unrelated cable even though its
        // port row is unchanged. Never make room by disconnecting that occupant.
        await Require(db,tx,c,"""
          SELECT NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row e JOIN inventory_connection_endpoint occupied
             ON occupied.port_id=(e.row_data->>'port_id')::uuid
           WHERE e.evidence_id=@ev AND e.section=@target
             AND NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row old WHERE old.evidence_id=@ev
               AND old.section=@source AND old.row_id=occupied.connection_id AND old.row_ordinal=occupied.ordinal))
          """,ct,("target",to+"ConnectionEndpoints"),("source",from+"ConnectionEndpoints"));
    }
    private static async Task Reservations(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,IReadOnlyCollection<Guid> confirmed,CancellationToken ct)
    {
        if(confirmed.Count>9216||confirmed.Any(x=>x==Guid.Empty)||confirmed.Distinct().Count()!=confirmed.Count)throw new DomainError(409,"reserved_confirmation_required");
        await using var command=Cmd(db,tx,c,"""
          WITH changed_ports AS(
            SELECT a.row_id FROM inventory_compensation_group_row a LEFT JOIN inventory_compensation_group_row b
             ON b.evidence_id=a.evidence_id AND b.row_id=a.row_id AND b.section=CASE a.section WHEN 'beforePorts' THEN 'afterPorts' ELSE 'beforePorts' END
             WHERE a.evidence_id=@ev AND a.section IN ('beforePorts','afterPorts') AND a.row_data IS DISTINCT FROM b.row_data),
          changed_cables AS(
            SELECT a.row_id FROM inventory_compensation_group_row a LEFT JOIN inventory_compensation_group_row b
             ON b.evidence_id=a.evidence_id AND b.row_id=a.row_id AND b.section=CASE a.section WHEN 'beforeConnections' THEN 'afterConnections' ELSE 'beforeConnections' END
             WHERE a.evidence_id=@ev AND a.section IN ('beforeConnections','afterConnections') AND a.row_data IS DISTINCT FROM b.row_data),
          affected AS(SELECT row_id id FROM changed_ports UNION SELECT (e.row_data->>'port_id')::uuid
             FROM inventory_compensation_group_row e JOIN changed_cables c ON c.row_id=e.row_id
             WHERE e.evidence_id=@ev AND e.section IN ('beforeConnectionEndpoints','afterConnectionEndpoints'))
          SELECT DISTINCT e.row_id FROM inventory_compensation_group_row e JOIN affected a ON a.id=e.row_id
           WHERE e.evidence_id=@ev AND e.section IN ('beforePorts','afterPorts','externalPortAnchors') AND e.row_data->>'status'='reserved'
          """);
        var required=new HashSet<Guid>();await using(var rows=await command.ExecuteReaderAsync(ct))while(await rows.ReadAsync(ct))required.Add(rows.GetGuid(0));
        if(!required.SetEquals(confirmed))throw new DomainError(409,"reserved_confirmation_required");
    }
    private static async Task Mutate(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,string from,string to,CancellationToken ct)
    {
        // Child first for removals; the already checked two endpoints are exactly
        // the enumerated cascade of each removed connection, never extra rows.
        foreach(var s in Shapes.Reverse())
        {
            await using var command=Cmd(db,tx,c,$"""
              DELETE FROM {s.Table} t USING inventory_compensation_group_row old WHERE old.evidence_id=@ev
                AND old.section=@source AND {s.RowKey("t","old")} AND t.systemhaus_id=@h AND t.customer_id=@c
                AND NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row next WHERE next.evidence_id=@ev
                 AND next.section=@target AND next.row_id=old.row_id AND next.row_ordinal=old.row_ordinal)
              """,("source",from+s.Section),("target",to+s.Section));await command.ExecuteNonQueryAsync(ct);
        }
        foreach(var s in Shapes)
        {
            string selected=string.Join(',',s.Columns.Split(',').Select(x=>"v."+x));
            await using(var insert=Cmd(db,tx,c,$"""
              INSERT INTO {s.Table}({s.Columns}) SELECT {selected} FROM inventory_compensation_group_row next
               CROSS JOIN LATERAL jsonb_populate_record(NULL::{s.Table},next.row_data)v
               WHERE next.evidence_id=@ev AND next.section=@target AND NOT EXISTS(SELECT 1 FROM inventory_compensation_group_row old
                 WHERE old.evidence_id=@ev AND old.section=@source AND old.row_id=next.row_id AND old.row_ordinal=next.row_ordinal)
              """,("source",from+s.Section),("target",to+s.Section)))await insert.ExecuteNonQueryAsync(ct);
            // Retained cable/endpoint rows are equal by the graph profile. Only
            // groups and ports can change, including literal type aliases/order.
            if(s.Section is not ("Groups" or "Ports"))continue;
            string assignments=string.Join(',',s.Columns.Split(',').Where(x=>x is not ("id" or "systemhaus_id" or "customer_id" or "device_id")).Select(x=>$"{x}=v.{x}"));
            await using var update=Cmd(db,tx,c,$"""
              UPDATE {s.Table} t SET {assignments} FROM inventory_compensation_group_row next
               CROSS JOIN LATERAL jsonb_populate_record(NULL::{s.Table},next.row_data)v
               WHERE next.evidence_id=@ev AND next.section=@target AND {s.RowKey("t","next")}
                AND t.systemhaus_id=@h AND t.customer_id=@c AND EXISTS(SELECT 1 FROM inventory_compensation_group_row old
                 WHERE old.evidence_id=@ev AND old.section=@source AND old.row_id=next.row_id AND old.row_ordinal=next.row_ordinal)
              """,("source",from+s.Section),("target",to+s.Section));await update.ExecuteNonQueryAsync(ct);
        }
    }
    private static async Task Apply(NpgsqlConnection db,NpgsqlTransaction tx,CompensationEvidenceContext c,bool redo,
        IReadOnlyCollection<Guid> confirmed,Func<CancellationToken,Task> validate,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(validate);ct.ThrowIfCancellationRequested();string point="rcc_group_apply_"+Guid.NewGuid().ToString("N");await tx.SaveAsync(point,ct);
        try
        {
            await CompensationGroupEvidenceRepository.VerifyAsync(db,tx,c,ct);await LockRows(db,tx,c,ct);
            string from=redo?"before":"after",to=redo?"after":"before";
            await Match(db,tx,c,from,ct);await Absence(db,tx,c,from,to,ct);await Reservations(db,tx,c,confirmed,ct);
            await Mutate(db,tx,c,from,to,ct);await Match(db,tx,c,to,ct);await validate(ct);await tx.ReleaseAsync(point,ct);
        }
        catch(Exception original)
        {
            try{await tx.RollbackAsync(point,CancellationToken.None);await tx.ReleaseAsync(point,CancellationToken.None);}
            catch(Exception cleanup){throw new AggregateException("Group transition rollback failed",original,cleanup);}
            if(original is PostgresException{SqlState:"23503"or"23505"or"23514"})throw Conflict();throw;
        }
    }
}

using System.Text.Json;
using Npgsql;
using RackClick.Domain;

namespace RackClick.Server;

public sealed partial class PostgresStore
{
    private const string DocumentProfileAction = "customer.documentProfile.set";

    public async Task<CustomerDocumentProfileResponse> ReadDocumentProfile(Actor actor, Guid customer, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        // House SHARE fences changes to grants. Customer SHARE makes the revision and the document one snapshot.
        await using (var house = Command(db, tx, "SELECT id FROM systemhaus WHERE id=@house FOR SHARE", ("house", actor.HouseId)))
            if (await house.ExecuteScalarAsync(ct) is null) throw new DomainError(404, "not_found");
        long revision;
        await using (var scope = Command(db, tx, "SELECT revision FROM customer WHERE systemhaus_id=@house AND id=@customer FOR SHARE",
            ("house", actor.HouseId), ("customer", customer)))
            revision = await scope.ExecuteScalarAsync(ct) is long value ? value : throw new DomainError(404, "not_found");
        await RequireDocumentAuthority(db, tx, actor, customer, false, ct);
        var stored = await CustomerDocumentProfile.ReadRow(db, tx, actor.HouseId, customer, ct);
        await RequireDocumentAuthority(db, tx, actor, customer, false, ct);
        await tx.CommitAsync(ct);
        return new(customer, revision, stored?.Profile ?? CustomerDocumentProfile.Empty, stored?.CreatedAt, stored?.UpdatedAt);
    }

    private static async Task RequireDocumentAuthority(NpgsqlConnection db, NpgsqlTransaction tx, Actor actor, Guid customer,
        bool write, CancellationToken ct)
    {
        await RequireCurrentSession(db, tx, actor, ct);
        if (!await Can(db, tx, actor, customer, Capabilities.InventoryRead, ct)) throw new DomainError(404, "not_found");
        if (write && !await Can(db, tx, actor, customer, Capabilities.CustomerManage, ct)) throw new DomainError(403, "forbidden");
    }

    public async Task<CustomerDocumentProfileResponse> SetDocumentProfile(Actor actor, Guid customer,
        JsonElement input, long expected, Guid request, CancellationToken ct)
    {
        await using var db = await source.OpenConnectionAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        long revision = await InventoryInverseAuthority.AcquireAsync(db, tx, actor, customer, request, ct);
        await RequireDocumentAuthority(db, tx, actor, customer, true, ct);
        var profile = CustomerDocumentProfile.Parse(input);
        string hash = Secrets.Digest(JsonSerializer.Serialize(new { action = DocumentProfileAction, customer, expected, profile }, Json));
        await OperationCancellation.EnsureNotCanceled(db, tx, actor, request, hash, ct);
        CustomerDocumentProfileResponse? replay = null;
        await using (var lookup = Command(db, tx, """
            SELECT request_hash,result_json->>'kind',result_json->>'revision',
                (CASE WHEN result_json->>'kind'='customerDocumentProfile' THEN result_json->>'createdAt' END)::timestamptz,
                (CASE WHEN result_json->>'kind'='customerDocumentProfile' THEN result_json->>'updatedAt' END)::timestamptz
            FROM operation
            WHERE systemhaus_id=@house AND actor_id=@actor AND request_id=@request
            """, ("house", actor.HouseId), ("actor", actor.Id), ("request", request)))
        await using (var row = await lookup.ExecuteReaderAsync(ct))
            if (await row.ReadAsync(ct))
            {
                if (row.GetString(0) != hash || row.IsDBNull(1) || row.GetString(1) != "customerDocumentProfile")
                    throw new DomainError(409, "request_id_reused");
                replay = new(customer, long.Parse(row.GetString(2), System.Globalization.CultureInfo.InvariantCulture),
                    profile, row.GetFieldValue<DateTimeOffset>(3), row.GetFieldValue<DateTimeOffset>(4));
            }
        if (replay is not null)
        {
            await RequireDocumentAuthority(db, tx, actor, customer, true, ct);
            await tx.CommitAsync(ct);
            return replay;
        }
        Revisions.Require(expected, revision);
        if (revision >= 9_007_199_254_740_991L) throw new DomainError(409, "inventory_revision_exhausted");
        long next = checked(revision + 1);
        var dates = await profile.Save(db, tx, actor.HouseId, customer, ct);
        // The original intent supplies the four fields on replay. The receipt retains its committed revision and local dates.
        await using (var record = Command(db, tx, """
            UPDATE customer SET revision=@next WHERE systemhaus_id=@house AND id=@customer;
            INSERT INTO audit_event(id,systemhaus_id,actor_id,request_id,action,resource_id,before_json,after_json)
            VALUES(@event,@house,@actor,@request,@action,@customer,
                jsonb_build_object('customerId',@customer,'revision',@before),
                jsonb_build_object('customerId',@customer,'revision',@next));
            INSERT INTO operation(systemhaus_id,actor_id,request_id,request_hash,result_json)
            VALUES(@house,@actor,@request,@hash,jsonb_build_object('kind','customerDocumentProfile','customerId',@customer,
                'revision',@next,'createdAt',@createdAt,'updatedAt',@updatedAt))
            """, ("next", next), ("house", actor.HouseId), ("customer", customer), ("event", Guid.NewGuid()),
            ("actor", actor.Id), ("request", request), ("action", DocumentProfileAction), ("before", revision), ("hash", hash),
            ("createdAt", dates.CreatedAt), ("updatedAt", dates.UpdatedAt)))
            await record.ExecuteNonQueryAsync(ct);
        await RequireDocumentAuthority(db, tx, actor, customer, true, ct);
        await tx.CommitAsync(ct);
        return new(customer, next, profile, dates.CreatedAt, dates.UpdatedAt);
    }
}

using System.Text.Json.Nodes;
using Npgsql;
using RackClick.Domain;
using static RackClick.Server.InventoryJson;

namespace RackClick.Server;

public sealed partial class InventoryStore
{
    // A standalone room object can change its documented room without changing
    // its fixed physical profile. Rack assemblies retain their existing guard.
    private static async Task<Change> MoveRoomHardware(NpgsqlConnection db, NpgsqlTransaction tx,
        Actor actor, Guid customer, JsonObject payload, JsonObject before, CancellationToken ct)
    {
        if (payload.Count != 2 || payload.Any(field => field.Key is not ("id" or "roomId"))
            || String(before, "kind") != "endDevice" || before["room_id"] is null
            || before["rack_id"] is not null || before["size_u"] is not null
            || before["mount_parent_id"] is not null || before["mount_slot_key"] is not null)
            throw new DomainError(422, "hardware_operation_unsupported");

        string? revision = before["properties"]?["hardwareProfileVersion"] is JsonValue recorded
            && recorded.TryGetValue<string>(out var value) ? value : null;
        var compiled = InventoryHardwareProfiles.Find(String(before, "hardware_profile_key"), revision)
            ?? throw new DomainError(422, "hardware_revision_unknown");
        var profile = await ReadHardwareDefinition(db, tx, compiled, ct);
        if (!FamilyLRules.IsRoom(profile.Kind)) throw new DomainError(422, "hardware_operation_unsupported");

        Guid id = Id(before, "id"), room = Id(payload, "roomId");
        await Row(db, tx, actor, customer, "inventory_room", room, ct);
        int order = await NextOrder(db, tx, actor, customer, null, room, ct);
        await Exec(db, tx,
            "UPDATE inventory_device SET room_id=@room,sort_order=@order WHERE systemhaus_id=@house AND customer_id=@customer AND id=@id",
            ct, ("room", room), ("order", order), ("house", actor.HouseId), ("customer", customer), ("id", id));
        return new(id, before, await Row(db, tx, actor, customer, "inventory_device", id, ct), new { resourceId = id });
    }
}

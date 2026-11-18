using RackClick.Domain;

namespace RackClick.Server;

public enum CompensationEffectKind
{
    CreateEntity,
    DeleteEntity,
    UpdateEntity,
    MoveDevice,
    ReorderDevice,
    EditGroups,
    UpdatePorts,
    CreateConnection,
    DisconnectConnection,
    UpdateConnection,
    ReconnectConnection,
    ResolveCausal
}

public sealed record CompensationEffectProfile(string Command, CompensationEffectKind Kind)
{
    // This is metadata, not an authorization grant. Callers still require current read/scope
    // and write permissions, resolving trusted command metadata through Get first.
    public string RequiredCapability(bool redo) => Kind switch
    {
        CompensationEffectKind.CreateEntity => redo ? Capabilities.InventoryEdit : Capabilities.InventoryDelete,
        CompensationEffectKind.DeleteEntity => redo ? Capabilities.InventoryDelete : Capabilities.InventoryEdit,
        CompensationEffectKind.UpdateEntity or
        CompensationEffectKind.MoveDevice or
        CompensationEffectKind.ReorderDevice or
        CompensationEffectKind.EditGroups or
        CompensationEffectKind.UpdatePorts or
        CompensationEffectKind.CreateConnection or
        CompensationEffectKind.DisconnectConnection or
        CompensationEffectKind.UpdateConnection or
        CompensationEffectKind.ReconnectConnection => Capabilities.InventoryEdit,
        // C20 and invalid enum values cannot choose a capability before causal resolution.
        _ => throw new DomainError(409, "compensation_effect_unresolved")
    };
}

/// <summary>Effect metadata only; resolving a profile never executes or enables an inverse.</summary>
public static class InventoryCompensationEffects
{
    // String constant patterns compare ordinally and exactly; no normalization or suffix inference.
    // This is the closed C01..C33 catalog. A profile never declares an inverse available.
    public static CompensationEffectProfile Get(string command) => command switch
    {
        "building.create" or
        "device.create" or
        "device.createFromCatalog" or
        "device.createFromPrivateTemplate" or
        "device.createFromSharedTemplate" or
        "device.createHardware" or
        "rack.create" or
        "rack.createHardware" or
        "rack.duplicate" or
        "room.create" or
        "site.create" => new(command, CompensationEffectKind.CreateEntity),

        "building.delete" or
        "device.delete" or
        "devices.delete" or
        "rack.delete" or
        "room.delete" or
        "site.delete" => new(command, CompensationEffectKind.DeleteEntity),

        "building.update" or
        "device.update" or
        "rack.assignRoom" or
        "rack.update" or
        "room.update" or
        "site.update" => new(command, CompensationEffectKind.UpdateEntity),

        "device.move" => new(command, CompensationEffectKind.MoveDevice),
        "device.reorder" => new(command, CompensationEffectKind.ReorderDevice),
        "device.editPortGroups" => new(command, CompensationEffectKind.EditGroups),
        "ports.update" => new(command, CompensationEffectKind.UpdatePorts),
        "connections.create" or
        "connections.createBatch" => new(command, CompensationEffectKind.CreateConnection),
        "connections.disconnect" => new(command, CompensationEffectKind.DisconnectConnection),
        "connections.update" => new(command, CompensationEffectKind.UpdateConnection),
        "connections.reconnect" => new(command, CompensationEffectKind.ReconnectConnection),
        "operations.compensate" => new(command, CompensationEffectKind.ResolveCausal),
        _ => throw new DomainError(422, "compensation_command_unknown")
    };
}

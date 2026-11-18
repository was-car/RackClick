using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryCompensationEffectsTests
{
    // Hand-checked from matrix C01..C33; never generated from the production catalog.
    // Capability literals keep this fixture independent of the implementation's mapping.
    public static TheoryData<string, CompensationEffectKind, string?, string?> ExpectedProfiles => new()
    {
        { "building.create", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "building.delete", CompensationEffectKind.DeleteEntity, "inventory.edit", "inventory.delete" },
        { "building.update", CompensationEffectKind.UpdateEntity, "inventory.edit", "inventory.edit" },
        { "connections.create", CompensationEffectKind.CreateConnection, "inventory.edit", "inventory.edit" },
        { "connections.createBatch", CompensationEffectKind.CreateConnection, "inventory.edit", "inventory.edit" },
        { "connections.disconnect", CompensationEffectKind.DisconnectConnection, "inventory.edit", "inventory.edit" },
        { "connections.reconnect", CompensationEffectKind.ReconnectConnection, "inventory.edit", "inventory.edit" },
        { "connections.update", CompensationEffectKind.UpdateConnection, "inventory.edit", "inventory.edit" },
        { "device.create", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "device.createFromCatalog", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "device.createFromPrivateTemplate", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "device.createFromSharedTemplate", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "device.createHardware", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "device.delete", CompensationEffectKind.DeleteEntity, "inventory.edit", "inventory.delete" },
        { "device.editPortGroups", CompensationEffectKind.EditGroups, "inventory.edit", "inventory.edit" },
        { "device.move", CompensationEffectKind.MoveDevice, "inventory.edit", "inventory.edit" },
        { "device.reorder", CompensationEffectKind.ReorderDevice, "inventory.edit", "inventory.edit" },
        { "device.update", CompensationEffectKind.UpdateEntity, "inventory.edit", "inventory.edit" },
        { "devices.delete", CompensationEffectKind.DeleteEntity, "inventory.edit", "inventory.delete" },
        { "operations.compensate", CompensationEffectKind.ResolveCausal, null, null },
        { "ports.update", CompensationEffectKind.UpdatePorts, "inventory.edit", "inventory.edit" },
        { "rack.assignRoom", CompensationEffectKind.UpdateEntity, "inventory.edit", "inventory.edit" },
        { "rack.create", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "rack.createHardware", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "rack.delete", CompensationEffectKind.DeleteEntity, "inventory.edit", "inventory.delete" },
        { "rack.duplicate", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "rack.update", CompensationEffectKind.UpdateEntity, "inventory.edit", "inventory.edit" },
        { "room.create", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "room.delete", CompensationEffectKind.DeleteEntity, "inventory.edit", "inventory.delete" },
        { "room.update", CompensationEffectKind.UpdateEntity, "inventory.edit", "inventory.edit" },
        { "site.create", CompensationEffectKind.CreateEntity, "inventory.delete", "inventory.edit" },
        { "site.delete", CompensationEffectKind.DeleteEntity, "inventory.edit", "inventory.delete" },
        { "site.update", CompensationEffectKind.UpdateEntity, "inventory.edit", "inventory.edit" }
    };

    [Theory]
    [MemberData(nameof(ExpectedProfiles))]
    public void ContractCommandsRequireExactNameAndBothEffectCapabilities(
        string command, CompensationEffectKind kind, string? undoCapability, string? redoCapability)
    {
        var profile = InventoryCompensationEffects.Get(command);

        Assert.Equal(command, profile.Command);
        Assert.Equal(kind, profile.Kind);
        AssertCapability(profile, false, undoCapability);
        AssertCapability(profile, true, redoCapability);
        // A normalized or suffix-based lookup would accept at least one of these.
        AssertUnknown(command.ToUpperInvariant());
        AssertUnknown(" " + command);
        AssertUnknown(command + " ");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("unknown")]
    [InlineData("operations.redo")]
    [InlineData("operations.compensate.delete")]
    [InlineData("operations.compensate.inventory.edit")]
    [InlineData("inventory.edit")]
    [InlineData("inventory.delete")]
    [InlineData("unknown.create")]
    [InlineData("unknown.delete")]
    [InlineData("devices.create")]
    [InlineData("ports.delete")]
    [InlineData("rack.createHardwareExtra")]
    [InlineData("connections.createBatch\0")]
    public void UnknownOrCallerProposedCommandNeverAcquiresAnEffect(string? command)
        => AssertUnknown(command);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void C20RequiresCausalResolutionInsteadOfAnArbitraryWriteCapability(bool redo)
    {
        var profile = InventoryCompensationEffects.Get("operations.compensate");

        Assert.Equal(CompensationEffectKind.ResolveCausal, profile.Kind);
        var error = Assert.Throws<DomainError>(() => profile.RequiredCapability(redo));
        Assert.Equal(409, error.Status);
        Assert.Equal("compensation_effect_unresolved", error.Code);
    }

    [Theory]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, int.MaxValue)]
    [InlineData(true, int.MaxValue)]
    public void UnknownEffectKindDoesNotDefaultToAnEditCapability(bool redo, int kind)
    {
        // A public metadata constructor is not a trusted command resolver.
        var profile = new CompensationEffectProfile("device.update", (CompensationEffectKind)kind);

        var error = Assert.Throws<DomainError>(() => profile.RequiredCapability(redo));
        Assert.Equal(409, error.Status);
        Assert.Equal("compensation_effect_unresolved", error.Code);
    }

    [Fact]
    public void ChangingARecordCopyCannotReplaceTheCatalogEffectOrItsCapabilities()
    {
        var original = InventoryCompensationEffects.Get("rack.duplicate");
        var changedCopy = original with
        {
            Command = "device.editPortGroups",
            Kind = CompensationEffectKind.EditGroups
        };

        Assert.Equal("device.editPortGroups", changedCopy.Command);
        Assert.Equal("rack.duplicate", original.Command);
        Assert.Equal(CompensationEffectKind.CreateEntity, original.Kind);
        Assert.Equal("inventory.delete", original.RequiredCapability(false));
        Assert.Equal("inventory.edit", original.RequiredCapability(true));

        var reread = InventoryCompensationEffects.Get("rack.duplicate");
        Assert.Equal("rack.duplicate", reread.Command);
        Assert.Equal(CompensationEffectKind.CreateEntity, reread.Kind);
        Assert.Equal("inventory.delete", reread.RequiredCapability(false));
        Assert.Equal("inventory.edit", reread.RequiredCapability(true));
    }

    private static void AssertCapability(CompensationEffectProfile profile, bool redo, string? expected)
    {
        if (expected is null)
        {
            var error = Assert.Throws<DomainError>(() => profile.RequiredCapability(redo));
            Assert.Equal(409, error.Status);
            Assert.Equal("compensation_effect_unresolved", error.Code);
            return;
        }

        Assert.Equal(expected, profile.RequiredCapability(redo));
    }

    private static void AssertUnknown(string? command)
    {
        var error = Assert.Throws<DomainError>(() => InventoryCompensationEffects.Get(command!));
        Assert.Equal(422, error.Status);
        Assert.Equal("compensation_command_unknown", error.Code);
    }
}

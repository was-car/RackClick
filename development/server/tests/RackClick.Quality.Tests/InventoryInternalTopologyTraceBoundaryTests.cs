using System.Reflection;
using System.Text.Json.Nodes;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryInternalTopologyTraceBoundaryTests
{
    [Theory]
    [InlineData(255, false, "documented_path")]
    [InlineData(256, false, "open_end")]
    [InlineData(256, true, "documented_path")]
    [InlineData(257, false, "limit_reached")]
    public void InclusiveHopBudgetDoesNotClaimTruncationAtARealTerminal(int count, bool reverse, string status)
    {
        var customer = Guid.NewGuid(); var rack = Guid.NewGuid();
        var terminals = Enumerable.Range(0, count + 1).Select(_ => Guid.NewGuid()).ToArray();
        var devices = new JsonArray(); var ports = new JsonArray(); var connections = new JsonArray();
        var owner = new Dictionary<Guid, Guid>();
        for (int i = 0; i < count; i++)
            if (i % 2 == 1)
            {
                Guid device = Guid.NewGuid(); owner[terminals[i]] = device; owner[terminals[i + 1]] = device;
                devices.Add(Device(device, rack, new JsonObject { [InventoryStore.InternalTopologyKey] = new JsonObject {
                    ["version"] = 1, ["nodes"] = new JsonArray(new JsonObject {
                        ["id"] = Guid.NewGuid(), ["kind"] = "data", ["source"] = "manual", ["name"] = "Literal <step>",
                        ["ports"] = new JsonArray(terminals[i].ToString("D"), terminals[i + 1].ToString("D")) }) } }));
            }
            else connections.Add(new JsonObject { ["id"] = Guid.NewGuid(), ["fromPortId"] = terminals[i], ["toPortId"] = terminals[i + 1] });
        foreach (var port in terminals)
        {
            if (!owner.TryGetValue(port, out var device)) { device = Guid.NewGuid(); devices.Add(Device(device, rack, new JsonObject())); }
            ports.Add(new JsonObject { ["id"] = port, ["deviceId"] = device, ["type"] = "rj45", ["label"] = "Port", ["gn"] = 1, ["status"] = "free", ["poe"] = false });
        }
        var snapshot = new JsonObject { ["sites"] = new JsonArray(), ["buildings"] = new JsonArray(), ["rooms"] = new JsonArray(),
            ["racks"] = new JsonArray(new JsonObject { ["id"] = rack, ["name"] = "Synthetic", ["roomId"] = null }),
            ["devices"] = devices, ["ports"] = ports, ["connections"] = connections };
        var method = typeof(InventoryStore).GetMethod("ProjectTrace", BindingFlags.NonPublic | BindingFlags.Static)!;
        var result = (InventoryTrace)method.Invoke(null, [customer, 7L, reverse ? terminals[^1] : terminals[0], "data", snapshot.ToJsonString(), CancellationToken.None])!;
        Assert.Equal(status, result.Status);
        Assert.Single(result.Paths);
        Assert.Equal(Math.Min(count, 256), result.Paths[0].Hops.Length);
        Assert.Equal(status == "limit_reached", result.Warnings.Contains("limit_reached"));
        Assert.Equal("not_verified", result.ServiceVerification);
    }
    private static JsonObject Device(Guid id, Guid rack, JsonObject properties) => new() {
        ["id"] = id, ["name"] = "Synthetic", ["kind"] = "rackEquipment", ["rackId"] = rack,
        ["roomId"] = null, ["hardwareProfileKey"] = null, ["properties"] = properties };
}

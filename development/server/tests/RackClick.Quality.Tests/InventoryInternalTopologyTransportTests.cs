using System.Text.Json.Nodes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryInternalTopologyTransportTests
{
    [Fact]
    public void DuplicationRemapsDataAndAcTerminalsAndNodeIdentitiesWithoutChangingSource()
    {
        var terminals = Enumerable.Range(0, 5).Select(_ => Guid.NewGuid()).ToArray();
        var mapping = terminals.ToDictionary(id => id, _ => Guid.NewGuid());
        var dataId = Guid.NewGuid(); var acId = Guid.NewGuid();
        var properties = JsonNode.Parse($$$"""
            {"notes":"Literal <front>","rackclickInternalTopologyV1":{"version":1,"nodes":[
            {"id":"{{{dataId}}}","kind":"data","name":"D","source":"manual","ports":["{{{terminals[0]}}}","{{{terminals[1]}}}"]},
            {"id":"{{{acId}}}","kind":"ac","name":"A","source":"manual","inputs":["{{{terminals[2]}}}"],"outputs":["{{{terminals[3]}}}","{{{terminals[4]}}}"],"selection":"unknown"}]}}
            """)!.AsObject();
        string before = properties.ToJsonString();
        var copy = InventoryStore.RemapInternalTopologyForDuplicate(properties, mapping);
        Assert.Equal(before, properties.ToJsonString());
        Assert.Equal("Literal <front>", copy["notes"]!.GetValue<string>());
        var nodes = copy[InventoryStore.InternalTopologyKey]!["nodes"]!.AsArray();
        Assert.NotEqual(dataId, Guid.Parse(nodes[0]!["id"]!.GetValue<string>()));
        Assert.NotEqual(acId, Guid.Parse(nodes[1]!["id"]!.GetValue<string>()));
        string[] fields = ["ports", "inputs", "outputs"];
        var members = nodes.SelectMany(n => fields.Where(f => n![f] is JsonArray).SelectMany(f => n![f]!.AsArray()))
            .Select(n => Guid.Parse(n!.GetValue<string>())).ToHashSet();
        Assert.True(members.SetEquals(mapping.Values));
        Assert.False(members.Overlaps(terminals));
    }

    [Fact]
    public void MissingTerminalMappingRejectsAndPreservesOriginalInsteadOfCopyingAnAlias()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var properties = JsonNode.Parse($$$"""{"rackclickInternalTopologyV1":{"version":1,"nodes":[{"id":"{{{Guid.NewGuid()}}}","kind":"data","name":"D","source":"manual","ports":["{{{a}}}","{{{b}}}"]}]}}""")!.AsObject();
        string before = properties.ToJsonString();
        var error = Assert.Throws<DomainError>(() => InventoryStore.RemapInternalTopologyForDuplicate(properties, new Dictionary<Guid, Guid> { [a] = Guid.NewGuid() }));
        Assert.Equal("internal_topology_reference_invalid", error.Code);
        Assert.Equal(before, properties.ToJsonString());
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class InventoryToolsOpenApiBoundaryTests
{
    [Theory]
    [InlineData("/api/v1/customers/{id}/imports/preview", "67108864")]
    [InlineData("/api/v1/exports/rc9-connections-csv", "65536")]
    [InlineData("/api/v1/exports/rc9-connections-csv/operations/{requestId}/cancel", "65536")]
    [InlineData("/api/v1/customers/{id}/snapshots", "16384")]
    [InlineData("/api/v1/customers/{id}/imports/{planId}/commit", "16384")]
    public void GeneratedOperationBodyAndIts413MatchTheExactRuntimeBudget(string path,string bytes)
    {
        JsonNode document=JsonSerializer.SerializeToNode(OpenApiDocument.Create())!;
        var operation=document["paths"]![path]!["post"]!;
        Assert.Contains(bytes,operation["requestBody"]!["description"]!.GetValue<string>(),StringComparison.Ordinal);
        Assert.Contains(bytes,operation["responses"]!["413"]!["description"]!.GetValue<string>(),StringComparison.Ordinal);
    }
}

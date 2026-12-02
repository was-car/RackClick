using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class GlobalOpenApiTests
{
    private const string Prefix="/api/v1/admin/inventory-data/replacement";
    private static JsonNode Document()=>JsonSerializer.SerializeToNode(OpenApiDocument.Create())!;
    private static JsonNode Operation(JsonNode document,string path,string method)=>document["paths"]![path]![method]!;

    [Theory]
    [InlineData("/preview","post",null)]
    [InlineData("/plans/{planId}/commit","post","planId")]
    [InlineData("/plans/{planId}/rescue","get","planId")]
    [InlineData("/operations/{requestId}","get","requestId")]
    [InlineData("/operations/{requestId}/cancel","post","requestId")]
    public void CompleteDocumentIncludesAllFiveGlobalRoutesAndTheirExactPathParameters(string suffix,string method,string? pathParameter)
    {
        JsonNode document=Document();var operation=Operation(document,Prefix+suffix,method);
        Assert.NotEmpty(operation["operationId"]!.GetValue<string>());
        var parameters=operation["parameters"]!.AsArray();
        var paths=parameters.Where(p=>p!["in"]!.GetValue<string>()=="path").ToArray();
        if(pathParameter is null)Assert.Empty(paths);
        else
        {
            var path=Assert.Single(paths)!;Assert.Equal(pathParameter,path["name"]!.GetValue<string>());
            Assert.True(path["required"]!.GetValue<bool>());Assert.Equal("uuid",path["schema"]!["format"]!.GetValue<string>());
        }
        Assert.Equal(parameters.Count,parameters.Select(p=>(p!["in"]!.GetValue<string>(),p["name"]!.GetValue<string>())).Distinct().Count());
        if(method=="get")Assert.Single(parameters);
    }

    [Theory]
    [InlineData("/preview","47185920")]
    [InlineData("/plans/{planId}/commit","16384")]
    [InlineData("/operations/{requestId}/cancel","16384")]
    public void GlobalMutationContractsRequireActorCsrfRevisionAndTheirOwnBodyBudget(string suffix,string bytes)
    {
        var operation=Operation(Document(),Prefix+suffix,"post");var parameters=operation["parameters"]!.AsArray();
        foreach(string name in new[]{"Origin","X-RackClick-CSRF","If-Match","Idempotency-Key","X-RackClick-Actor"})
        {
            var header=Assert.Single(parameters,p=>p!["in"]!.GetValue<string>()=="header"&&p["name"]!.GetValue<string>()==name)!;
            Assert.True(header["required"]!.GetValue<bool>());
        }
        Assert.Contains(bytes,operation["requestBody"]!["description"]!.GetValue<string>(),StringComparison.Ordinal);
        Assert.Contains(bytes,operation["responses"]!["413"]!["description"]!.GetValue<string>(),StringComparison.Ordinal);
    }

    [Fact]
    public void AddingGlobalPathParametersLeavesExistingParameterContractsUntouched()
    {
        JsonNode document=Document();Assert.Null(Operation(document,"/api/v1/me","get")["parameters"]);
        var rename=Operation(document,"/api/v1/systemhaus","put")["parameters"]!.AsArray();
        Assert.Equal(new[]{"Origin","X-RackClick-CSRF","If-Match","Idempotency-Key","X-RackClick-Actor"},rename.Select(p=>p!["name"]!.GetValue<string>()));
        Assert.False(rename.Single(p=>p!["name"]!.GetValue<string>()=="X-RackClick-Actor")!["required"]!.GetValue<bool>());
        var oldImport=Operation(document,"/api/v1/customers/{id}/imports/{planId}/commit","post")["parameters"]!.AsArray();
        Assert.Equal(new[]{"id","planId"},oldImport.Where(p=>p!["in"]!.GetValue<string>()=="path").Select(p=>p!["name"]!.GetValue<string>()));
        Assert.True(oldImport.Single(p=>p!["name"]!.GetValue<string>()=="X-RackClick-Actor")!["required"]!.GetValue<bool>());
    }
}

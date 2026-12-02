using System.Net;
using System.Text;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventoryToolsBodyBoundaryTests
{
    [Theory]
    [InlineData(true, 48 * 1024 * 1024, HttpStatusCode.Unauthorized)]
    [InlineData(true, 64 * 1024 * 1024, HttpStatusCode.Unauthorized)]
    [InlineData(true, 64 * 1024 * 1024 + 1, HttpStatusCode.RequestEntityTooLarge)]
    [InlineData(false, 16385, HttpStatusCode.RequestEntityTooLarge)]
    public async Task OnlyTheExactClientPreviewGetsItsDocumentedBodyBudgetBeforeAuthentication(bool clientPreview,long declared,HttpStatusCode expected)
    {
        await using var h=await Harness.Create();
        string path=clientPreview?$"/api/v1/customers/{Guid.NewGuid():D}/imports/preview":"/api/v1/customers";
        using var request=new HttpRequestMessage(HttpMethod.Post,path);
        request.Headers.Add("Origin",Harness.Origin);
        request.Content=new StringContent("{}",Encoding.UTF8,"application/json");
        // Header-only preflight: authentication terminates the allowed request before body
        // deserialization. No giant allocation, uploaded source, actor or mutation is involved.
        request.Content.Headers.ContentLength=declared;
        using var response=await h.Client.SendAsync(request,TestContext.Current.CancellationToken);
        Assert.Equal(expected,response.StatusCode);
    }
}

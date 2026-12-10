using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class DocumentProfileReportTests
{
    private const string Logo = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGMQMgkDAAD4AJ3MaiF4AAAAAElFTkSuQmCC";
    private const string Technician = "=Técnica <Núñez> & 林";
    private const string ProjectTitle = "Proyecto <Luz> & 北";
    private const string CustomerName = "Cliente <Ruiz> & Süd";
    private const string Notes = "Only in the client record";

    [Fact]
    public async Task CustomerRackLabelsSvgAndXlsUseScopedDocumentIdentityAndRecoverExactCommittedBytes()
    {
        await using var h = await Harness.Create();
        Guid customer = Guid.NewGuid(), foreign = Guid.NewGuid(), rack = Guid.NewGuid(), secondRack = Guid.NewGuid();
        await h.Lab.Execute("""
            UPDATE systemhaus SET name='Private Systemhaus name' WHERE id=@house;
            DELETE FROM permission_grant WHERE capability='systemhaus.read';
            INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@house,@name,1),(@foreign,@house,'Other customer',1);
            INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u)
            VALUES(@rack,@house,@c,'Rack A','',12),(@second,@house,@c,'Rack B','',18);
            """, ("house", h.Lab.House), ("c", customer), ("name", CustomerName), ("rack", rack), ("second", secondRack), ("foreign", foreign));
        string path = $"/api/v1/customers/{customer:D}";
        object Print(string kind, params Guid[] ids) => new { reportKind = kind, language = "es", rackIds = ids };
        async Task<JsonObject> Request(string method, string uri, object? body = null, long? rev = null, Guid? key = null)
        {
            using var response = await h.Send(method, uri, body, rev, key);
            Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            return await h.Json(response);
        }
        static string Artifact(JsonObject result)
        {
            var report = result["report"]!;
            var bytes = Convert.FromBase64String(report["contentBase64"]!.GetValue<string>());
            Assert.Equal(report["sha256"]!.GetValue<string>(), Convert.ToHexStringLower(SHA256.HashData(bytes)));
            return Encoding.UTF8.GetString(bytes);
        }
        string printable = path + "/reports/printable";
        Guid historicalKey = Guid.NewGuid();
        var historical = await Request("POST", printable, Print("client"), 1, historicalKey);
        Assert.Equal("rackclick-print-v1", historical["report"]!["templateVersion"]!.GetValue<string>());
        Assert.DoesNotContain("<img ", Artifact(historical));
        var oldXls = WebUtility.HtmlDecode(Artifact(await Request("POST", path + "/reports/xls-html", new { rackId = rack }, 1)));
        Assert.Contains(">Project</td><td x:str=\"" + CustomerName + "\">" + CustomerName + "</td>", oldXls);
        Assert.Contains(">Technician</td><td x:str=\"\"></td>", oldXls);
        await Request("PUT", path + "/document-profile", new { technician = Technician, projectTitle = ProjectTitle, notes = Notes, logoPngBase64 = Logo }, 1);
        await Request("PUT", $"/api/v1/customers/{foreign:D}/document-profile", new { technician = "Foreign technician", projectTitle = "", notes = "", logoPngBase64 = (string?)null }, 1);
        Guid brandedKey = Guid.NewGuid();
        var branded = await Request("POST", printable, Print("client"), 2, brandedKey);
        Assert.Equal("rackclick-print-client-logo-v2", branded["report"]!["templateVersion"]!.GetValue<string>());
        string client = Artifact(branded);
        string rackReport = Artifact(await Request("POST", printable, Print("rack", rack), 2));
        string labels = Artifact(await Request("POST", printable, Print("rackLabels", rack, secondRack), 2));
        string svg = Artifact(await Request("POST", path + "/reports/rack-svg", new { rackId = rack, face = "rear", language = "de" }, 2));
        string front = Artifact(await Request("POST", path + "/reports/rack-svg", new { rackId = rack, face = "front", language = "en" }, 2));
        string xls = Artifact(await Request("POST", path + "/reports/xls-html", new { rackId = rack }, 2));
        foreach (string output in new[] { client, rackReport, labels, svg, front, xls })
        {
            Assert.Contains(Technician, WebUtility.HtmlDecode(output));
            Assert.DoesNotContain("<Núñez>", output);
            Assert.DoesNotContain("Private Systemhaus name", output);
            Assert.DoesNotContain(Notes, output);
            Assert.DoesNotContain("Foreign technician", output);
        }
        Assert.Contains("src=\"data:image/png;base64," + Logo + "\"", client);
        Assert.Contains("img-src data:", client);
        foreach (string output in new[] { rackReport, labels, svg, front, xls }) Assert.DoesNotContain(Logo, output);
        string rackTitle = WebUtility.HtmlDecode(rackReport);
        Assert.Contains(CustomerName + " · Rack A", rackTitle);
        Assert.DoesNotContain("Rack B", rackTitle);
        Assert.Equal(2, WebUtility.HtmlDecode(labels).Split("Técnico: " + Technician).Length - 1);
        Assert.Contains(XDocument.Parse(svg).Descendants(), element => element.Name.LocalName == "text" && element.Value == "Techniker: " + Technician);
        Assert.Contains(XDocument.Parse(front).Descendants(), element => element.Name.LocalName == "text" && element.Value == "Technician: " + Technician);
        Assert.Contains(">Project</td><td x:str=\"" + ProjectTitle + "\">" + ProjectTitle + "</td>", WebUtility.HtmlDecode(xls));
        Assert.Contains(">Technician</td><td x:str=\"" + Technician + "\">" + Technician + "</td>", WebUtility.HtmlDecode(xls));
        await Request("PUT", path + "/document-profile", new { technician = "New technician", projectTitle = "", notes = "", logoPngBase64 = (string?)null }, 2);
        foreach (var (key, rev, original) in new[] { (historicalKey, 1, historical), (brandedKey, 2, branded) })
        {
            var replay = await Request("POST", printable, Print("client"), rev, key);
            var status = await Request("GET", printable + "/operations/" + key);
            Assert.True(JsonNode.DeepEquals(original, replay));
            Assert.True(JsonNode.DeepEquals(original, status["operation"]));
        }
        var current = Artifact(await Request("POST", printable, Print("client"), 3));
        Assert.Contains("New technician", current);
        Assert.DoesNotContain(Logo, current);
        await h.Lab.Execute("DELETE FROM permission_grant WHERE capability='reports.export'");
        using var denied = await h.Send("GET", printable + "/operations/" + brandedKey);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
    }
}

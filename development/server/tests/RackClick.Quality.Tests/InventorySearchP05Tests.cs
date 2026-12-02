using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using Harness = RackClick.Quality.Tests.InventoryDataAdministrationTests.Harness;

namespace RackClick.Quality.Tests;

[Collection("MfaHttp")]
public sealed class InventorySearchP05Tests
{
    private const string LiteralName="Equipo homónimo Ω <img src=x onerror=fixture>";
    private static async Task<(Guid Customer,Guid Rack,Guid Device)> Seed(Harness h,JsonObject properties,int count=1)
    {
        Guid customer=Guid.NewGuid(),rack=Guid.NewGuid(),first=Guid.Empty;
        await h.Lab.Execute("INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@c,@h,'Search scope fixture',1); INSERT INTO inventory_rack(id,systemhaus_id,customer_id,name,location,size_u,properties) VALUES(@r,@h,@c,'Rack homónimo Ω','',64,'{}'::jsonb)",("c",customer),("h",h.Lab.House),("r",rack));
        for(int i=0;i<count;i++)
        {
            Guid device=Guid.NewGuid();if(i==0)first=device;
            await h.Lab.Execute("INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,room_id,name,size_u,sort_order,properties) VALUES(@d,@h,@c,'rackEquipment',@r,NULL,@name,1,@n,CAST(@p AS jsonb))",("d",device),("h",h.Lab.House),("c",customer),("r",rack),("name",LiteralName),("n",i),("p",properties.ToJsonString()));
        }
        return(customer,rack,first);
    }
    private static async Task<JsonObject> Search(Harness h,Guid customer,string query,string kind="device",int offset=0,int limit=25)
    {
        using var response=await h.Send("GET",$"/api/v1/customers/{customer:D}/inventory/search?query={Uri.EscapeDataString(query)}&kind={kind}&offset={offset}&limit={limit}",revision:1);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);return await h.Json(response);
    }

    [Fact]
    public async Task KnownDeviceMetadataMatchesWithoutChangingNamesOrPublishingMetadata()
    {
        await using var h=await Harness.Create();
        var properties=new JsonObject
        {
            ["preset"]="preset-needle",["vendor"]="vendor-needle",
            ["notes"]=new JsonObject{["sn"]="serial-needle",["model"]="Café 型号",["ip"]="192.0.2.123",["firmware"]="firmware-needle",["text"]="note-needle Ω <svg>"},
            ["hardwareIdentity"]=new JsonObject{["manufacturer"]="maker-needle",["family"]="family-needle",["model"]="hardware-model-needle",["sku"]="sku-needle"},
            ["rc9PreservedSourceFields"]=new JsonObject{["globalMetadata"]="global-unknown-sentinel"}
        };
        var fixture=await Seed(h,properties);long operations=await h.Lab.Count("SELECT count(*) FROM operation"),audits=await h.Lab.Count("SELECT count(*) FROM audit_event");
        foreach(string query in new[]{"preset-needle","vendor-needle","serial-needle","CAFE\u0301 型号","192.0.2.123","firmware-needle","note-needle","maker-needle","family-needle","hardware-model-needle","sku-needle"})
        {
            var result=await Search(h,fixture.Customer,query);Assert.Equal(1,result["total"]!.GetValue<int>());
            var item=Assert.Single(result["items"]!.AsArray())!.AsObject();Assert.Equal(fixture.Device.ToString("D"),item["id"]!.GetValue<string>());Assert.Equal(LiteralName,item["name"]!.GetValue<string>());
            Assert.Equal(new[]{"customerId","deviceId","gn","groupId","id","kind","name","path","rackId","roomId","status","type"},item.Select(p=>p.Key).Order(StringComparer.Ordinal).ToArray());
            Assert.DoesNotContain("properties",result.ToJsonString(),StringComparison.Ordinal);Assert.DoesNotContain("global-unknown-sentinel",result.ToJsonString(),StringComparison.Ordinal);
        }
        Assert.Equal(operations,await h.Lab.Count("SELECT count(*) FROM operation"));Assert.Equal(audits,await h.Lab.Count("SELECT count(*) FROM audit_event"));
        Assert.Equal(1,await h.Lab.Count("SELECT count(*) FROM inventory_device WHERE id=@d AND properties=CAST(@p AS jsonb)",("d",fixture.Device),("p",properties.ToJsonString())));
    }

    [Fact]
    public async Task SearchDoesNotMatchUnknownNestedRawFieldsNonStringsOrAnotherCustomer()
    {
        await using var h=await Harness.Create();
        var fixture=await Seed(h,new JsonObject
        {
            ["preset"]=new JsonObject{["text"]="nested-preset-sentinel"},["vendor"]=new JsonArray("array-vendor-sentinel"),
            ["notes"]=new JsonObject{["sn"]=123456,["model"]=true,["privateExtension"]="unknown-notes-sentinel",["text"]=new JsonObject{["text"]="nested-notes-sentinel"}},
            ["hardwareIdentity"]=new JsonObject{["manufacturer"]=new JsonObject{["text"]="nested-maker-sentinel"},["privateExtension"]="unknown-hardware-sentinel"},
            ["globalMetadata"]="global-raw-sentinel",["rc9RackExport"]=new JsonObject{["notes"]=new JsonObject{["text"]="global-customer-root-sentinel"}}
        });
        await Seed(h,new JsonObject{["notes"]=new JsonObject{["sn"]="foreign-customer-sentinel"}});
        foreach(string query in new[]{"nested-preset-sentinel","array-vendor-sentinel","123456","true","unknown-notes-sentinel","nested-notes-sentinel","nested-maker-sentinel","unknown-hardware-sentinel","global-raw-sentinel","global-customer-root-sentinel","foreign-customer-sentinel"})
            Assert.Equal(0,(await Search(h,fixture.Customer,query))["total"]!.GetValue<int>());
    }

    [Fact]
    public async Task MetadataMatchesRetainExplicitPaginationQueryLimitAndRevisionBarrier()
    {
        await using var h=await Harness.Create();var fixture=await Seed(h,new JsonObject{["notes"]=new JsonObject{["text"]="page-metadata-needle"}},27);
        var first=await Search(h,fixture.Customer,"page-metadata-needle");var second=await Search(h,fixture.Customer,"page-metadata-needle",offset:25);
        Assert.Equal(27,first["total"]!.GetValue<int>());Assert.Equal(25,first["items"]!.AsArray().Count);Assert.Equal(25,first["nextOffset"]!.GetValue<int>());
        Assert.Equal(2,second["items"]!.AsArray().Count);Assert.Null(second["nextOffset"]);
        Assert.Equal(27,first["items"]!.AsArray().Concat(second["items"]!.AsArray()).Select(item=>item!["id"]!.GetValue<string>()).Distinct(StringComparer.Ordinal).Count());
        using(var tooLong=await h.Send("GET",$"/api/v1/customers/{fixture.Customer:D}/inventory/search?query={new string('x',201)}",revision:1))Assert.Equal(HttpStatusCode.UnprocessableEntity,tooLong.StatusCode);
        using(var validLimit=await h.Send("GET",$"/api/v1/customers/{fixture.Customer:D}/inventory/search?query={new string('x',200)}",revision:1))Assert.Equal(HttpStatusCode.OK,validLimit.StatusCode);
        await h.Lab.Execute("UPDATE customer SET revision=2 WHERE id=@c",("c",fixture.Customer));
        using var stale=await h.Send("GET",$"/api/v1/customers/{fixture.Customer:D}/inventory/search?query=page-metadata-needle",revision:1);Assert.Equal(HttpStatusCode.PreconditionFailed,stale.StatusCode);
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using RackClick.Domain;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

public sealed class CompensationGroupEvidenceRowsTests
{
    internal static readonly Guid House=Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Customer=Guid.Parse("10000000-0000-0000-0000-000000000002"),
        Local=Guid.Parse("10000000-0000-0000-0000-000000000003"),
        Remote=Guid.Parse("10000000-0000-0000-0000-000000000004"),
        Rack=Guid.Parse("10000000-0000-0000-0000-000000000005");
    public static TheoryData<string> Sections => new()
    {
        "beforeGroups","afterGroups","beforePorts","afterPorts","beforeConnections","afterConnections",
        "beforeConnectionEndpoints","afterConnectionEndpoints","deviceAnchor","externalPortAnchors",
        "externalGroupAnchors","externalDeviceAnchors"
    };
    internal static CompensationEvidenceContext Context(string section) => new(
        Guid.Parse("10000000-0000-0000-0000-000000000006"),House,Customer,
        Guid.Parse("10000000-0000-0000-0000-000000000007"),Guid.Parse("10000000-0000-0000-0000-000000000008"),
        Guid.Parse("10000000-0000-0000-0000-000000000009"),Local,"device.editPortGroups","inventory48",1,2,new string('a',64),section,1);
    internal static JsonObject Row(string section)
    {
        bool external=section.StartsWith("external",StringComparison.Ordinal);
        Guid device=external?Remote:Local;
        var row=new JsonObject { ["systemhaus_id"]=House.ToString(),["customer_id"]=Customer.ToString() };
        if(section.Contains("Endpoint",StringComparison.Ordinal))
        {
            row["connection_id"]=Guid.Parse("20000000-0000-0000-0000-000000000001").ToString();
            row["port_id"]=Guid.Parse("20000000-0000-0000-0000-000000000002").ToString();row["ordinal"]=0;
        }
        else if(section.Contains("Device",StringComparison.Ordinal)||section=="deviceAnchor")
        {
            row["id"]=device.ToString();row["kind"]="rackEquipment";row["rack_id"]=Rack.ToString();row["room_id"]=null;
            row["name"]="  Gerät <img> 東京  ";row["size_u"]=1;row["sort_order"]=0;row["poe_budget"]=null;
            row["properties"]=new JsonObject();row["hardware_profile_key"]=null;row["hardware_profile_revision"]=null;
            row["mount_parent_id"]=null;row["mount_slot_key"]=null;
        }
        else if(section.Contains("Connection",StringComparison.Ordinal))
        {
            row["id"]=Guid.Parse("20000000-0000-0000-0000-000000000001").ToString();row["note"]="  Link <svg> 東京  ";
            row["color"]=null;row["patch"]="tested";row["properties"]=new JsonObject();row["created_at"]="2026-11-18T08:10:11.123456+00:00";
        }
        else
        {
            row["id"]=Guid.Parse("20000000-0000-0000-0000-000000000002").ToString();row["device_id"]=device.ToString();
            if(section.Contains("Group",StringComparison.Ordinal))
            {row["type"]="rj45";row["name"]="  Gruppe Ω  ";row["prefix"]="X ";row["sort_order"]=0;}
            else
            {
                row["group_id"]=Guid.Parse("20000000-0000-0000-0000-000000000010").ToString();
                row["type"]="rj45_poe";row["connector_family"]="rj45";row["gn"]=1;row["sort_order"]=0;
                row["label"]="  Port Ω  ";row["status"]="reserved";row["poe"]=false;row["watts"]=null;
                row["color"]="#AaBbCc";row["face"]="rear";row["power_role"]="unspecified";row["properties"]=new JsonObject();
            }
        }
        return row;
    }
    internal static void Validate(string section,JsonObject row,CompensationEvidenceContext? context=null)
    {using var doc=JsonDocument.Parse(row.ToJsonString());CompensationGroupEvidenceRows.Validate(context??Context(section),doc.RootElement);}
    private static void Reject(string section,JsonObject row,CompensationEvidenceContext? context=null)
    {var error=Assert.Throws<DomainError>(()=>Validate(section,row,context));Assert.Equal(422,error.Status);Assert.Equal("compensation_evidence_row_invalid",error.Code);}

    [Theory,MemberData(nameof(Sections))]
    public void AllTwelveSectionShapesPreserveLiteralRows(string section)
    {var row=Row(section);string before=row.ToJsonString();Validate(section,row);Assert.Equal(before,row.ToJsonString());Assert.Equal(row.Count,CompensationGroupEvidenceRows.Columns(section).Count);}

    [Theory,MemberData(nameof(Sections))]
    public void MissingExtraAndWrongScopeNeverBecomeRows(string section)
    {
        var row=Row(section);row["extra"]=1;Reject(section,row);row.Remove("extra");
        var name=row.First().Key;var value=row[name]?.DeepClone();row.Remove(name);Reject(section,row);row[name]=value;
        row["customer_id"]=Guid.NewGuid().ToString();Reject(section,row);row["customer_id"]=Customer.ToString();
        row["systemhaus_id"]=null;Reject(section,row);
    }
    [Theory]
    [InlineData("beforeGroups","device_id")][InlineData("afterPorts","device_id")]
    [InlineData("deviceAnchor","id")][InlineData("externalGroupAnchors","device_id")]
    [InlineData("externalPortAnchors","device_id")][InlineData("externalDeviceAnchors","id")]
    public void LocalAndExternalIdentityCannotBeInterchanged(string section,string field)
    {var row=Row(section);row[field]=(section.StartsWith("external",StringComparison.Ordinal)?Local:Remote).ToString();Reject(section,row);}

    [Theory]
    [InlineData("profile")][InlineData("command")][InlineData("section")][InlineData("revision")][InlineData("count")]
    public void NoUnknownProfileCommandSectionOrInvalidContext(string mutation)
    {
        var context=Context("beforePorts");context=mutation switch
        {"profile"=>context with{RowSchemaProfile="inventory49"},"command"=>context with{SourceCommand="device.updatePorts"},"section"=>context with{Section="BeforePorts"},"count"=>context with{RowCount=0},_=>context with{AfterRevision=9}};
        Reject("beforePorts",Row("beforePorts"),context);
    }
    [Theory]
    [InlineData("gn")][InlineData("ordinal")][InlineData("bool")][InlineData("family")][InlineData("status")]
    [InlineData("face")][InlineData("role")][InlineData("watts")][InlineData("color")][InlineData("properties")]
    public void TypedPortAndEndpointValuesAreRequired(string mutation)
    {
        string section=mutation=="ordinal"?"beforeConnectionEndpoints":"beforePorts";var row=Row(section);
        switch(mutation)
        {
            case "gn":row["gn"]="1";break;case "ordinal":row["ordinal"]=2;break;case "bool":row["poe"]=1;break;
            case "family":row["connector_family"]="sfp";break;case "status":row["status"]="free ";break;
            case "face":row["face"]="left";break;case "role":row["power_role"]="inlet";break;
            case "watts":row["watts"]=90.1m;break;case "color":row["color"]="red";break;
            default:row["properties"]=new JsonArray();break;
        }
        Reject(section,row);
    }
    [Fact]
    public void NullZeroDecimalAndHistoricalPoeAliasesAreNotNormalized()
    {
        foreach(var type in new[]{"rj45","rj45_poe"})foreach(bool poe in new[]{true,false})
        {
            var row=Row("beforePorts");row["type"]=type;row["poe"]=poe;
            foreach(decimal? watts in new decimal?[]{null,0m,0.3000000000000000000000000001m,90m})
            {row["watts"]=watts;string before=row.ToJsonString();Validate("beforePorts",row);Assert.Equal(before,row.ToJsonString());}
        }
    }
    [Theory]
    [InlineData("90.000000000000000000000000001")]
    [InlineData("0.30000000000000000000000000001")]
    public void ADecimalConversionCannotSilentlyRoundAnEvidenceValue(string number)
    {
        string json=Row("beforePorts").ToJsonString().Replace("\"watts\":null","\"watts\":"+number,StringComparison.Ordinal);
        using var doc=JsonDocument.Parse(json);
        var error=Assert.Throws<DomainError>(()=>CompensationGroupEvidenceRows.Validate(Context("beforePorts"),doc.RootElement));Assert.Equal(422,error.Status);
    }
    [Theory]
    [InlineData("2026-11-18T08:10:11Z")][InlineData("2026-11-18T08:10:11.1+00:00")]
    [InlineData("2026-11-18T08:10:11.123456+00:00")]
    public void UtcTimestampsRetainTheirOriginalText(string value)
    {var row=Row("beforeConnections");row["created_at"]=value;Validate("beforeConnections",row);Assert.Equal(value,row["created_at"]!.GetValue<string>());}
    [Theory]
    [InlineData("2026-11-18T08:10:11+01:00")][InlineData("2026-02-30T08:10:11Z")][InlineData("18/11/2026")]
    public void NonUtcOrMalformedTimestampsAreNotCaptureRows(string value)
    {var row=Row("beforeConnections");row["created_at"]=value;Reject("beforeConnections",row);}
    [Theory]
    [InlineData("duplicate")][InlineData("escapedDuplicate")][InlineData("nestedDuplicate")][InlineData("unicode")]
    public void MalformedNamesValuesOrDuplicateJsonFieldsFailClosed(string mutation)
    {
        string json=Row("beforePorts").ToJsonString();
        json=mutation switch
        {
            "duplicate"=>json[..^1]+",\"gn\":2}",
            "escapedDuplicate"=>json[..^1]+",\"\\u0067n\":2}",
            "nestedDuplicate"=>json.Replace("\"properties\":{}","\"properties\":{\"x\":1,\"x\":2}"),
            _=>json.Replace("\"properties\":{}","\"properties\":{\"x\":\"\\uD800\"}")
        };
        using var doc=JsonDocument.Parse(json);
        var error=Assert.Throws<DomainError>(()=>CompensationGroupEvidenceRows.Validate(Context("beforePorts"),doc.RootElement));Assert.Equal(422,error.Status);
    }
    [Fact]
    public void ColumnsAreClosedAndCannotBeModifiedByACaller()
    {var names=CompensationGroupEvidenceRows.Columns("beforePorts");var list=Assert.IsAssignableFrom<IList<string>>(names);Assert.Throws<NotSupportedException>(()=>list[0]="unsafe");Assert.Throws<DomainError>(()=>CompensationGroupEvidenceRows.Columns("port;DROP TABLE x"));}
    [Fact]
    public void DevicePlacementAndDerivedProfileFieldsMustBeCoherent()
    {
        var row=Row("deviceAnchor");row["room_id"]=Guid.NewGuid().ToString();Reject("deviceAnchor",row);row["room_id"]=null;
        row["hardware_profile_key"]="reference";Reject("deviceAnchor",row);row["hardware_profile_revision"]="v1";
        row["properties"]=new JsonObject{["hardwareProfileVersion"]="v2"};Reject("deviceAnchor",row);
        row["properties"]=new JsonObject{["hardwareProfileVersion"]="v1"};Validate("deviceAnchor",row);
        row["mount_parent_id"]=Local.ToString();row["mount_slot_key"]="main";row["size_u"]=0;Reject("deviceAnchor",row);
        row["mount_parent_id"]=Remote.ToString();Validate("deviceAnchor",row);
    }
    public static TheoryData<string> InvalidDeviceNames => new()
        {"","   ",new string('N',101),string.Concat(Enumerable.Repeat("😀",101))};
    [Theory,MemberData(nameof(InvalidDeviceNames))]
    public void DeviceNamesMustSatisfyTheCapturedTableCheck(string name)
    {var row=Row("deviceAnchor");row["name"]=name;Reject("deviceAnchor",row);}
    [Fact]
    public void TheNameCheckCountsUnicodeScalarsAndPreservesOuterSpaces()
    {
        string name="  "+string.Concat(Enumerable.Repeat("😀",100))+"  ";
        var row=Row("deviceAnchor");row["name"]=name;Validate("deviceAnchor",row);Assert.Equal(name,row["name"]!.GetValue<string>());
    }
}

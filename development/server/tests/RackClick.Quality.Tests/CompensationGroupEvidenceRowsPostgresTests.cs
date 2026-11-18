using System.Text.Json;
using Npgsql;
using RackClick.Server;
using Xunit;

namespace RackClick.Quality.Tests;

// Compatibility probes of the row recognizer, not capture/commands/inverses.
public sealed class CompensationGroupEvidenceRowsPostgresTests
{
    private static CancellationToken Ct=>TestContext.Current.CancellationToken;
    private static async Task<NpgsqlConnection> Open()
    {
        var connection=Environment.GetEnvironmentVariable("RACKCLICK_TEST_COMPENSATION_PG")
            ??throw new InvalidOperationException("Fresh isolated schema48 database required");
        var db=new NpgsqlConnection(connection);await db.OpenAsync(Ct);
        await using var guard=new NpgsqlCommand("""
          SELECT NOT r.rolsuper AND current_user<>pg_get_userbyid(d.datdba)
           AND NOT has_schema_privilege(current_user,'public','CREATE')
          FROM pg_roles r CROSS JOIN pg_database d WHERE r.rolname=current_user AND d.datname=current_database()
          """,db);
        Assert.True((bool)(await guard.ExecuteScalarAsync(Ct))!);return db;
    }
    [Fact]
    public async Task DeviceNameRecognitionMatchesPostgreSqlBtrimAndCharacterCount()
    {
        await using var db=await Open();
        string[] names=["","   ",new string('N',101),string.Concat(Enumerable.Repeat("😀",101)),
            "  "+string.Concat(Enumerable.Repeat("😀",100))+"  ","\t"," Gerät "];
        foreach(string name in names)
        {
            await using var query=new NpgsqlCommand("SELECT char_length(btrim(@name)) BETWEEN 1 AND 100",db);
            query.Parameters.AddWithValue("name",name);bool expected=(bool)(await query.ExecuteScalarAsync(Ct))!;
            var row=CompensationGroupEvidenceRowsTests.Row("deviceAnchor");row["name"]=name;
            if(expected)CompensationGroupEvidenceRowsTests.Validate("deviceAnchor",row);
            else Assert.Throws<RackClick.Domain.DomainError>(()=>CompensationGroupEvidenceRowsTests.Validate("deviceAnchor",row));
        }
    }
    [Fact]
    public async Task ClosedProfilesMatchAllColumnsOfTheFiveRealSchema48Tables()
    {
        await using var db=await Open();
        foreach(var (section,table)in new[]{("beforeGroups","inventory_port_group"),("beforePorts","inventory_port"),
            ("beforeConnections","inventory_connection"),("beforeConnectionEndpoints","inventory_connection_endpoint"),("deviceAnchor","inventory_device")})
        {
            await using var query=new NpgsqlCommand("SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name=@table ORDER BY column_name COLLATE \"C\"",db);
            query.Parameters.AddWithValue("table",table);var actual=new List<string>();
            await using var reader=await query.ExecuteReaderAsync(Ct);while(await reader.ReadAsync(Ct))actual.Add(reader.GetString(0));
            Assert.Equal(actual,CompensationGroupEvidenceRows.Columns(section).Order(StringComparer.Ordinal));
        }
    }
    [Fact]
    public async Task ActualRowsOfAllTwelveSectionsAreAcceptedWithoutChangingTextOrValues()
    {
        await using var db=await Open();await using var tx=await db.BeginTransactionAsync(Ct);
        await using var houseQuery=new NpgsqlCommand("SELECT id FROM systemhaus ORDER BY id LIMIT 1",db,tx);
        Guid house=(Guid)(await houseQuery.ExecuteScalarAsync(Ct))!;
        string[] keys=["customer","site","building","room","rack","local","remote","lg","rg","lp","rp","cable"];
        var ids=keys.ToDictionary(k=>k,_=>Guid.NewGuid());
        await using(var seed=new NpgsqlCommand("""
          SET LOCAL TIME ZONE 'UTC';
          INSERT INTO customer(id,systemhaus_id,name,revision) VALUES(@customer,@house,'Synthetic semantic row fixture',1);
          INSERT INTO inventory_site(id,systemhaus_id,customer_id,name) VALUES(@site,@house,@customer,'Site');
          INSERT INTO inventory_building(id,systemhaus_id,customer_id,site_id,name) VALUES(@building,@house,@customer,@site,'Building');
          INSERT INTO inventory_room(id,systemhaus_id,customer_id,building_id,name) VALUES(@room,@house,@customer,@building,'Room');
          INSERT INTO inventory_rack(id,systemhaus_id,customer_id,room_id,name,size_u) VALUES(@rack,@house,@customer,@room,'Rack',42);
          INSERT INTO inventory_device(id,systemhaus_id,customer_id,kind,rack_id,name,size_u,sort_order,poe_budget)
           VALUES(@local,@house,@customer,'rackEquipment',@rack,'Local',1,0,NULL),(@remote,@house,@customer,'rackEquipment',@rack,'Remote',1,1,0.3);
          INSERT INTO inventory_port_group(id,systemhaus_id,customer_id,device_id,type,name,prefix,sort_order)
           VALUES(@lg,@house,@customer,@local,'rj45',' Group Ω ','A ',0),(@rg,@house,@customer,@remote,'rj45','Remote group','B',0);
          INSERT INTO inventory_port(id,systemhaus_id,customer_id,device_id,group_id,type,gn,sort_order,label,status,poe,watts,color,face,properties)
           VALUES(@lp,@house,@customer,@local,@lg,'rj45_poe',1,0,' <img> 東京 ','reserved',false,0.3000000000000000000000000001,NULL,'rear','{"nested":{"literal":"Ω"}}'),
                 (@rp,@house,@customer,@remote,@rg,'rj45',1,0,'Remote','free',true,NULL,'#AaBbCc','front','{}');
          INSERT INTO inventory_connection(id,systemhaus_id,customer_id,note,color,patch,created_at)
           VALUES(@cable,@house,@customer,' Link Ω ',NULL,'tested','2026-11-18T11:10:11.123456+03:00');
          INSERT INTO inventory_connection_endpoint(systemhaus_id,customer_id,connection_id,ordinal,port_id)
           VALUES(@house,@customer,@cable,0,@lp),(@house,@customer,@cable,1,@rp);
          """,db,tx))
        {
            seed.Parameters.AddWithValue("house",house);foreach(var item in ids)seed.Parameters.AddWithValue(item.Key,item.Value);
            await seed.ExecuteNonQueryAsync(Ct);
        }
        var rows=new[]{("beforeGroups","inventory_port_group","lg"),("afterGroups","inventory_port_group","lg"),
            ("beforePorts","inventory_port","lp"),("afterPorts","inventory_port","lp"),
            ("beforeConnections","inventory_connection","cable"),("afterConnections","inventory_connection","cable"),
            ("beforeConnectionEndpoints","inventory_connection_endpoint","cable"),("afterConnectionEndpoints","inventory_connection_endpoint","cable"),
            ("deviceAnchor","inventory_device","local"),("externalPortAnchors","inventory_port","rp"),
            ("externalGroupAnchors","inventory_port_group","rg"),("externalDeviceAnchors","inventory_device","remote")};
        foreach(var (section,table,key)in rows)
        {
            // Both identifiers come exclusively from the literal closed tuples above.
            string column=table=="inventory_connection_endpoint"?"connection_id":"id";
            await using var query=new NpgsqlCommand($"SELECT to_jsonb(t)::text FROM {table} t WHERE {column}=@id",db,tx);
            query.Parameters.AddWithValue("id",ids[key]);await using var reader=await query.ExecuteReaderAsync(Ct);int observed=0;
            while(await reader.ReadAsync(Ct))
            {
                string raw=reader.GetString(0);using var document=JsonDocument.Parse(raw);
                var context=CompensationGroupEvidenceRowsTests.Context(section)with{SystemhausId=house,CustomerId=ids["customer"],ResourceId=ids["local"]};
                CompensationGroupEvidenceRows.Validate(context,document.RootElement);Assert.Equal(raw,document.RootElement.GetRawText());observed++;
            }
            Assert.Equal(table=="inventory_connection_endpoint"?2:1,observed);
        }
        await tx.RollbackAsync(Ct); // Synthetic fixture only; no original command or inverse executed.
    }
}

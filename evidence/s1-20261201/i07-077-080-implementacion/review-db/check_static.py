"""Independent I07 source consistency checks. No build, SQL execution or product writes."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from datetime import datetime, timezone
from pathlib import Path

p = argparse.ArgumentParser()
p.add_argument('--source', required=True, type=Path)
p.add_argument('--output', required=True, type=Path)
args = p.parse_args()
base = args.source.resolve(strict=True)
paths = [
    'development/server/database/049-inventory-compensation-v2.sql',
    'development/server/database/050-room-hardware-move-journal.sql',
    'development/server/database/051-inventory-internal-topology.sql',
    'development/server/src/RackClick.Server/SchemaMigrations.cs',
    'development/server/src/RackClick.Server/CompensationSchemaAdministration.cs',
    'development/server/src/RackClick.Server/CompensationSchemaCommand.cs',
    'development/server/src/RackClick.Server/InventoryDevices.cs',
    'development/server/src/RackClick.Server/InventoryHardwareMounting.cs',
    'development/server/src/RackClick.Server/InventoryInternalTopology.cs',
    'development/server/src/RackClick.Server/InventoryInternalTopologyTransport.cs',
    'development/server/src/RackClick.Server/InventoryInternalTopologyTrace.cs',
    'development/server/src/RackClick.Server/InventoryDataAdministration.cs',
    'development/server/src/RackClick.Server/InventoryDataAdministrationArchive.cs',
    'development/server/src/RackClick.Server/InventoryJson.cs',
    'development/server/src/RackClick.Server/InventoryDuplicate.cs',
    'development/server/src/RackClick.Server/InventoryImpact.cs',
    'development/server/src/RackClick.Server/InventoryInversePhysicalValidation.cs',
    'development/server/src/RackClick.Server/InventoryStore.cs',
    'development/server/src/RackClick.Server/PrivateDeviceTemplates.cs',
    'development/server/src/RackClick.Server/SharedDeviceTemplates.cs',
]
raw = {s: (base/s).read_bytes() for s in paths}
text = {Path(s).name: b.decode('utf-8-sig') for s, b in raw.items()}
sql = text['051-inventory-internal-topology.sql']
registry = text['SchemaMigrations.cs']
devices = text['InventoryDevices.cs']
restore = text['CompensationSchemaAdministration.cs']
results = []

def check(name, condition, scope='static source consistency'):
    results.append({'name': name, 'pass': bool(condition), 'scope': scope})

check('registry exactly ordered001..051',
      [int(v) for v in re.findall(r'"(\d{3})-[^\"]+\.sql"', registry)] == list(range(1, 52)))
check('LatestVersion51', bool(re.search(r'LatestVersion\s*=\s*51;', registry)))
check('no topology tables or columns introduced',
      not re.search(r'\b(?:CREATE\s+TABLE|ALTER\s+TABLE)\b', sql, re.I))
check('preflight executes under device table lock before new functions',
      sql.index('LOCK TABLE public.inventory_device') < sql.index("properties ? 'rackclickInternalTopologyV1'") < sql.index('CREATE FUNCTION'))
check('legacy collision is error23514',
      "ERRCODE='23514',CONSTRAINT='inventory_internal_topology_legacy_collision'" in sql)
triggers = re.findall(r'CREATE\s+(CONSTRAINT\s+)?TRIGGER\s+(\w+)\s+(BEFORE|AFTER)\s+INSERT OR UPDATE OR DELETE ON public\.(\w+)(.*?);', sql, re.I|re.S)
check('six bilateral IUD triggers', len(triggers) == 6 and {t[3] for t in triggers} == {'inventory_device', 'inventory_port', 'inventory_port_group'})
check('three final constraints initially deferred',
      sum(bool(t[0]) and 'DEFERRABLE INITIALLY DEFERRED' in t[4] for t in triggers) == 3)
check('five functions invoker, no new definer authority',
      sql.count('CREATE FUNCTION') == 5 and sql.count('SECURITY INVOKER') == 5 and 'SECURITY DEFINER' not in sql)
check('native owner lock scoped to old/new owners with stable ordering',
      'owner.systemhaus_id=old_house AND owner.customer_id=old_customer' in sql
      and 'owner.systemhaus_id=new_house AND owner.customer_id=new_customer' in sql
      and 'ORDER BY owner.id FOR UPDATE' in sql)
check('RR mutations explicitly rejected',
      sql.count("current_setting('transaction_isolation')<>'read committed'") == 2 and "ERRCODE='25001'" in sql)
check('native membership validates full-device union and owner',
      'member_id=ANY(port_ids)' in sql and 'p.device_id=device AND p.id=member_id' in sql)
check('AC native selection unknown and input/output role separation',
      "node->'selection' IS DISTINCT FROM '\"unknown\"'::jsonb" in sql
      and "THEN 'inlet' ELSE 'outlet' END" in sql)
check('effect wrapper preserves50 and limits key/notes/color',
      'RENAME TO rc_comp_journal_effect_valid_v50' in sql
      and "old_properties-ARRAY['notes','color','rackclickInternalTopologyV1']" in sql
      and "SELECT count(*) FROM public.inventory_compensation_journal_event WHERE operation_id=operation)<>1" in sql)
check('restore explicitly scans stored topology with final validator',
      "d.properties ? 'rackclickInternalTopologyV1'" in restore
      and 'public.rc_internal_topology_valid(d.systemhaus_id,d.customer_id,d.id' in restore
      and "rc_internal_json_compact_size(d.properties-'rackclickInternalTopologyV1')>8192" in restore)
check('typed property quota is accounted separately',
      "rc_internal_json_compact_size(topology)>65536" in sql
      and "result.Remove(topologyKey)" in text['InventoryJson.cs'])
check('ordinary patch rejects reserved key',
      'incoming.ContainsKey(topologyKey)' in text['InventoryJson.cs']
      and 'internal_topology_command_required' in text['InventoryJson.cs'])
check('legacy archive key rejected without v2 feature',
      '(!topology || collection != "devices")' in text['InventoryDataAdministrationArchive.cs']
      and 'internal_topology_legacy_archive' in text['InventoryDataAdministrationArchive.cs'])
check('transport helper return type coherent with Properties(string)',
      'private static string InventoryDataDeviceProperties' in text['InventoryInternalTopologyTransport.cs'])
check('duplicate rebinds terminals and generates node IDs',
      'portMap.TryGetValue(old, out var replacement)' in text['InventoryInternalTopologyTransport.cs']
      and 'node["id"] = Guid.NewGuid()' in text['InventoryInternalTopologyTransport.cs']
      and 'RemapInternalTopologyForDuplicate(properties, portMap)' in text['InventoryDuplicate.cs'])
check('typed topology guard precedes reorder early return',
      devices.index('type != "device.update" && payload.ContainsKey("internalTopology")') < devices.index('if (type == "device.reorder")'),
      'control-flow observation; no HTTP execution')

hashes = {s: hashlib.sha256(b).hexdigest() for s, b in raw.items()}
stable = all(hashlib.sha256((base/s).read_bytes()).hexdigest() == value for s, value in hashes.items())
check('sources stable for check duration', stable)
result = {'utc': datetime.now(timezone.utc).isoformat(), 'source': str(base),
          'kind': 'static_source_checks_only', 'product_tests_run': 0, 'builds_run': 0,
          'postgres_runs': 0, 'checks': results, 'source_sha256': hashes,
          'passed': sum(item['pass'] for item in results), 'total': len(results)}
args.output.parent.mkdir(parents=True, exist_ok=True)
args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2)+'\n', encoding='utf-8')
print(json.dumps({k: result[k] for k in ('kind', 'passed', 'total', 'product_tests_run', 'builds_run', 'postgres_runs')}, ensure_ascii=True))
for item in results:
    if not item['pass']:
        print('OBSERVATION: '+item['name'])

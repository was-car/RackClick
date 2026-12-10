import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import vm from 'node:vm';
import {classicConnectionsCsv} from '../src/classic-connections-csv.ts';
import {reportColumns,encodeReportValue} from '../src/inventory-reports.ts';

const source=readFileSync(new URL('../rc9-reference/RackClick-v0.9.0-rc9-Adoptada-2026-09-28/evidence/integrated-source.jsx',import.meta.url));
assert.equal(createHash('sha256').update(source).digest('hex'),'dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad');
const offline=source.toString();
function oracle(component,values){
  const start=offline.indexOf('  const exportCSV = () => {',offline.indexOf('function '+component+'(')),end=offline.indexOf('\n  };',start);
  assert.ok(start>0&&end>start);
  const runtime={...values,Blob,URL:{createObjectURL:blob=>{runtime.blob=blob;return 'blob:test';},revokeObjectURL(){}},
    document:{createElement:()=>({click(){}})}};
  const patch=offline.match(/^const PATCH_ST = .*$/m)[0];
  vm.runInNewContext(patch+'\n'+offline.slice(start,end+5)+'\nexportCSV();',runtime);
  return runtime.blob.arrayBuffer().then(b=>new TextDecoder('utf-8',{ignoreBOM:true}).decode(b));
}
const head=reportColumns('connections');
const racks=[{id:'a',name:'Rack A'},{id:'b',name:'Rack B'}];
function edge(id,from,to,patch='planned',note='cable "uno", dos'){
  const c={connection_id:id,from_device_name:'Origen',to_device_name:'Destino',from_rack_id:from,to_rack_id:to,
    from_rack_name:from==='a'?'Rack A':from==='b'?'Rack B':'',to_rack_name:to==='a'?'Rack A':to==='b'?'Rack B':'',
    from_room_id:'r',from_room_name:'Sala grande',from_gn:'2',to_gn:'1',from_type:'rj45',to_type:'sfp',patch,note};
  return head.map(k=>encodeReportValue(c[k]||''));
}
const project={racks,connections:['one','two','three','four'].map(id=>({id,properties:{createdAt:'2026-01-02T03:04:05.000Z'}}))};
const types={rj45:{label:'RJ45'},sfp:{label:'SFP/SFP+'}};
const core=[head,edge('one','a','a'),edge('two','b','a','tested'),edge('three','b','b','done')];
const canonical={fn:'Origen',tn:'Destino',fpn:2,tpn:1,fpt:'RJ45',tpt:'SFP/SFP+',note:'cable "uno", dos',createdAt:'2026-01-02T03:04:05.000Z'};
const rows=[{...canonical,patchStatus:'planned'},{...canonical,patchStatus:'tested',rackFrom:'b',rackTo:'a'},{...canonical,patchStatus:'done'}];
test('classic client and rack match the two pinned original callbacks byte-for-byte on rack data',async()=>{
  const view={name:'Cliente',racks:[{...racks[0],conns:[rows[0]]},{...racks[1],conns:[rows[2]]}]};
  const scope={project:view,xc:[rows[1]],rackLookup:{a:'Rack A',b:'Rack B'}};
  assert.equal(classicConnectionsCsv(core,project,null,'es',types),await oracle('ProjectReportPage',scope));
  assert.equal(classicConnectionsCsv(core.slice(0,3),project,'a','de',types),await oracle('ReportPage',{...scope,conns:[rows[0]],rack:{id:'a'},rackName:'Rack A'}));
});
test('room origin, original order, quoted formulas and missing scope are handled explicitly',()=>{
  const native=[head,edge('four','','a','progress','=1+1')];
  const csv=classicConnectionsCsv(native,project,'a','es',types);
  assert.ok(csv.includes('"→ Sala: Sala grande [r]"')&&csv.includes('"\'=1+1"')&&csv.includes('🔧 In Progress'));
  assert.ok(classicConnectionsCsv(native,project,null,'de',types).includes('"Raum: Sala grande [r] → Rack A"'));
  assert.throws(()=>classicConnectionsCsv(native,project,'b','es',types));
  assert.throws(()=>classicConnectionsCsv([head,edge('absent','a','a')],project,null,'es',types));
});

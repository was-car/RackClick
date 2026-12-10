import test from 'node:test';
import assert from 'node:assert/strict';
import {RackClickApi} from '../src/api.ts';
import {prepareInventoryJsonExport,validateInventoryJsonExport} from '../src/inventory-json-export.ts';
import {confirmedInventoryData,previewInventoryData,readInventoryDataFile} from '../src/admin-inventory-data.ts';
const id=n=>'10000000-0000-4000-8000-'+String(n).padStart(12,'0'),actor=id(1),customer=id(2),house=id(3),operationId=id(4),requestId=id(5);
const api=new RackClickApi();api.actorId=actor;api.csrf='synthetic';
const op=prepareInventoryJsonExport(api,actor,customer,7);
const counts={customers:0,sites:0,buildings:0,rooms:0,racks:0,devices:0,portGroups:0,ports:0,connections:0};
async function exported(version=2,features=['internalTopologyV1']){
 const inventory=Object.fromEntries(['sites','buildings','rooms','racks','devices','portGroups','ports','connections'].map(k=>[k,[]]));
 const document={formatVersion:version,kind:'RackClickInventory',scope:'customer',customerId:customer,revision:7,inventory,...(version===2?{features}:{})};
 const bytes=Buffer.from(JSON.stringify(document));
 return {kind:'inventoryExport',customerId:customer,revision:7,requestId:op.requestId,operationId,archive:{format:'RackClickInventory-v'+version,scope:'customer',filename:`rackclick-inventory-${customer}-r7.json`,contentType:'application/json; charset=utf-8',encoding:'utf-8',rowCount:0,byteLength:bytes.length,sha256:Buffer.from(await crypto.subtle.digest('SHA-256',bytes)).toString('hex'),contentBase64:bytes.toString('base64')}};
}
test('I07 explicit customer export v2 declares the sole supported feature; legacy remains readable',async()=>{
 assert.deepEqual((await validateInventoryJsonExport(await exported(),op)).document.features,['internalTopologyV1']);
 assert.equal((await validateInventoryJsonExport(await exported(1),op)).document.formatVersion,1);
});
test('I07 customer export refuses absent, extra or altered feature declarations and mismatched archive versions',async()=>{
 for(const features of [[],['unknown'],['internalTopologyV1','unknown']])await assert.rejects(validateInventoryJsonExport(await exported(2,features),op));
 const mismatch=await exported();mismatch.archive.format='RackClickInventory-v1';await assert.rejects(validateInventoryJsonExport(mismatch,op));
});
test('I07 global archive v2 is accepted as its own format without changing operation identity',()=>{
 const archive={format:'RackClickInventoryBackup-v2',filename:`rackclick-inventory-backup-${operationId}.json`,contentType:'application/json; charset=utf-8',encoding:'utf-8',byteLength:2,sha256:'0'.repeat(64),contentBase64:'e30='};
 const intent={actorId:actor,houseId:house,origin:'http://127.0.0.1:49500',requestId,action:'backup',revision:7};
 const result={kind:'inventoryData',action:'backup',requestId,operationId,systemhausRevision:7,counts,archive};
 assert.equal(confirmedInventoryData(result,intent).archive.format,'RackClickInventoryBackup-v2');
 const profileArchive={...archive,format:'RackClickInventoryBackup-v3'};
 assert.equal(confirmedInventoryData({...result,archive:profileArchive},intent).archive.format,profileArchive.format);
 assert.throws(()=>confirmedInventoryData({...result,archive:{...archive,format:'RackClickInventoryBackup-v999'}},intent));
});
test('I07 preview admits only the explicit format2/schema51 pair, preserving the legacy48 pair',async()=>{
 const input=await readInventoryDataFile(new Blob(['{}']),33554432),context={actorId:actor,houseId:house,origin:'http://127.0.0.1:49500'};
 const measured={archiveSha256:input.archiveSha256,byteLength:input.byteLength,counts,format:'RackClickInventoryBackup-v2',schemaVersion:51};
 api.request=async()=>({data:measured});assert.equal((await previewInventoryData(api,context,input)).schemaVersion,51);
 for(const invalid of [{...measured,schemaVersion:50},{...measured,format:'RackClickInventoryBackup-v1'}]){api.request=async()=>({data:invalid});await assert.rejects(previewInventoryData(api,context,input));}
});

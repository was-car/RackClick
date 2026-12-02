import test from 'node:test';
import assert from 'node:assert/strict';
import {createHash} from 'node:crypto';
import {prepareInventoryClientSources,prepareInventoryClientIntent,validateInventoryClientResult,cancelInventoryClientImport} from '../src/inventory-client-import.ts';
const id=n=>'10000000-0000-4000-8000-'+String(n).padStart(12,'0'),hash='a'.repeat(64),sha=value=>createHash('sha256').update(value).digest('hex');
const context={origin:'https://rackclick.test',houseId:id(1),actorId:id(2),customerId:id(3)};
const item=n=>({stage:{stageId:id(n),originalSha256:hash,format:'rc9-rack-legacy',byteLength:95,sources:[{sourceKey:'r1'}],blockingCodes:[]},mapping:{customers:[{key:'one',name:'Literal Ω'}],assignments:[{sourceKey:'r1',customerKey:'one',site:'S',building:'B',room:'R',rackName:'Rack'}]}});
// Matches InventoryJson.Canonical(): ordinal object-key sort, original array order.
const canonicalSourceHash=refs=>sha(JSON.stringify(refs.map(s=>({mappingSha256:s.mappingSha256,originalSha256:s.originalSha256,stageId:s.stageId}))));
test('P05 sourcesSha256 uses backend ordinal-key canonical form without reordering sources or canonicalizing raw mappings',async()=>{
 const inputs=[item(5),item(4)],prepared=await prepareInventoryClientSources(inputs,true),expected=canonicalSourceHash(prepared.references);
 assert.equal(expected,'07d585e5ae61bd45aed3a9c062c387ead8625f70dbba2c7c22316ad501638cc8','independent fixed SHA256 for the two ordered ASCII reference objects');
 assert.deepEqual(prepared.references.map(s=>s.stageId),[id(5),id(4)]);assert.equal(prepared.references[0].mappingSha256,sha(JSON.stringify(inputs[0].mapping)));
 assert.notEqual(expected,sha(JSON.stringify(prepared.references)),'canonical source hash differs from insertion-order hash');
 assert.equal(prepared.sourcesSha256,expected,'sourcesSha256 must match InventoryJson.Canonical');
});
test('P05 accepts backend-shaped preview receipt whose canonical hash binds the same raw mapping',async()=>{
 const prepared=await prepareInventoryClientSources([item(5)],true),ref=prepareInventoryClientIntent(context,{step:'preview',mode:'append',revision:7,customerRevision:19,sourcesSha256:prepared.sourcesSha256,sources:prepared.references}),counts={customers:1,sites:1,buildings:1,rooms:1,racks:1,devices:0,portGroups:0,ports:0,connections:0},impact={customers:0,sites:0,buildings:0,rooms:0,racks:0,devices:0,portGroups:0,ports:0,connections:0};
 const receipt={kind:'inventoryClientImportPlan',requestId:ref.requestId,planId:ref.requestId,operationId:id(7),customerId:context.customerId,mode:'append',systemhausRevision:7,customerRevision:19,sourcesSha256:canonicalSourceHash(prepared.references),planSha256:hash,counts,impact,identityPolicy:'fresh',sources:[{...prepared.references[0],format:'rc9-rack-legacy',byteLength:95}],identityMap:[{stageId:id(5),kind:'racks',sourceKey:'r1',sourceId:'legacy-1',targetId:id(8)}],rescue:{available:false,sha256:null,byteLength:0}};
 // Control isolates the mismatch to sourcesSha256; every other predicate passes.
 assert.equal(validateInventoryClientResult({...receipt,sourcesSha256:ref.sourcesSha256},ref).kind,'inventoryClientImportPlan');
 assert.equal(validateInventoryClientResult(receipt,ref).kind,'inventoryClientImportPlan');
});
test('P05 preview cancellation binds the same canonical source hash and UUID key without mapping bytes',async()=>{
 const prepared=await prepareInventoryClientSources([item(5),item(4)],true),ref=prepareInventoryClientIntent(context,{step:'preview',mode:'append',revision:7,customerRevision:19,sourcesSha256:prepared.sourcesSha256,sources:prepared.references});let sent;
 const api={actorId:context.actorId,csrf:'synthetic',sendMutation:async operation=>{sent=operation;return {state:'cancelled',customerId:context.customerId,requestId:ref.requestId,operation:null};}};
 assert.equal((await cancelInventoryClientImport(api,ref)).state,'cancelled');assert.equal(sent.requestId,ref.requestId);assert.equal(sent.etag,'"7"');assert.deepEqual(JSON.parse(sent.body),{step:'preview',mode:'append',customerRevision:19,sourcesSha256:'07d585e5ae61bd45aed3a9c062c387ead8625f70dbba2c7c22316ad501638cc8'});assert.equal(sent.body.includes('mapping'),false);
});

import test from 'node:test';
import assert from 'node:assert/strict';
import {pathToFileURL} from 'node:url';
const path=process.env.RACKCLICK_REVIEW_ADAPTER;
assert.ok(path,'Explicit adapter path required');
const {confirmedInventoryGlobalRestore,validInventoryGlobalRestoreIntent}=await import(pathToFileURL(path));
const id=n=>n.toString(16).padStart(8,'0')+'-1234-1234-1234-123456789abc';
const actor=id(1),house=id(2),request=id(3),operation=id(4),customer=id(5),max=Number.MAX_SAFE_INTEGER;
const sha='a'.repeat(64),planSha='b'.repeat(64),rescueSha='c'.repeat(64);
const counts={customers:1,sites:0,buildings:0,rooms:0,racks:0,devices:0,portGroups:0,ports:0,connections:0};
const meta={format:'RackClickInventoryBackup-v1',filename:`rackclick-inventory-backup-${operation}.json`,contentType:'application/json; charset=utf-8',encoding:'utf-8',byteLength:100,sha256:rescueSha};
const context={origin:'https://rackclick.test',houseId:house,actorId:actor};
const preview={...context,requestId:request,step:'preview',revision:7,archiveSha256:sha,byteLength:100};
const commit={...context,requestId:id(6),step:'commit',revision:7,archiveSha256:sha,planId:request,planSha256:planSha,rescueSha256:rescueSha};
test('review boundary: plan accepts final safe customer revision MAX from valid current MAX-1',()=>{
 const value={kind:'inventoryGlobalRestorePlan',requestId:request,planId:request,operationId:operation,systemhausRevision:7,archiveSha256:sha,planSha256:planSha,incomingCounts:counts,currentCounts:counts,resultCounts:counts,rescue:meta,impact:[{customerId:customer,disposition:'replace',nameBefore:'Before',nameAfter:'After',revisionBefore:max-1,revisionAfter:max,beforeCounts:counts,incomingCounts:counts}]};
 assert.deepEqual(confirmedInventoryGlobalRestore(value,preview),value);
});
test('review boundary: committed receipt accepts customer revision MAX and remains recoverable',()=>{
 const value={kind:'inventoryGlobalRestore',requestId:commit.requestId,planId:request,operationId:id(7),systemhausRevision:8,archiveSha256:sha,planSha256:planSha,rescue:meta,counts,customers:[{customerId:customer,revision:max,disposition:'replace'}]};
 assert.deepEqual(confirmedInventoryGlobalRestore(value,commit),value);
});
test('review control: House may reach MAX but a fresh mutable intention cannot start there',()=>{
 const ref={...commit,revision:max-1};
 const value={kind:'inventoryGlobalRestore',requestId:ref.requestId,planId:request,operationId:id(7),systemhausRevision:max,archiveSha256:sha,planSha256:planSha,rescue:meta,counts,customers:[{customerId:customer,revision:2,disposition:'replace'}]};
 assert.deepEqual(confirmedInventoryGlobalRestore(value,ref),value);
 assert.equal(validInventoryGlobalRestoreIntent({...commit,revision:max}),false);
});

import test from 'node:test';
import assert from 'node:assert/strict';
import {inventoryWriteCapability} from '../src/inventory-operation-permission.ts';
const ui=await import('../src/inventory-compensation-ui.ts').catch(error=>{if(error.code==='ERR_MODULE_NOT_FOUND')return {};throw error;});
const recovery=(type,capability)=>({operation:{body:JSON.stringify({type,payload:{}}),compensationV2:{requiredCapability:capability}}});
test('creation Undo needs delete, deletion Undo needs edit, Redo reverses that choice',()=>{
 assert.equal(typeof ui.compensationRequiredCapability,'function');
 for(const type of ['site.create','device.createHardware','device.createFromPrivateTemplate','rack.duplicate']){
  assert.equal(ui.compensationRequiredCapability(type,false),'inventory.delete');
  assert.equal(ui.compensationRequiredCapability(type,true),'inventory.edit');
 }
 for(const type of ['site.delete','rack.delete','device.delete','devices.delete']){
  assert.equal(ui.compensationRequiredCapability(type,false),'inventory.edit');
  assert.equal(ui.compensationRequiredCapability(type,true),'inventory.delete');
 }
 for(const type of ['connections.disconnect','device.editPortGroups','ports.update','rack.update'])
  for(const redo of [false,true])assert.equal(ui.compensationRequiredCapability(type,redo),'inventory.edit');
 assert.equal(ui.compensationRequiredCapability('device.createInvented',false),null);
});
test('pending inverse recovers with its effect capability instead of requiring edit for every command',()=>{
 assert.equal(inventoryWriteCapability(null,recovery('operations.compensate','inventory.delete')),'inventory.delete');
 assert.equal(inventoryWriteCapability(null,recovery('operations.redo','inventory.edit')),'inventory.edit');
 assert.equal(inventoryWriteCapability(null,recovery('operations.redo','security.manage')),null);
 assert.equal(inventoryWriteCapability(null,recovery('rack.update','inventory.delete')),'inventory.edit');
});
test('all UI languages contain the same nonempty keys and distinct translated headings',()=>{
 assert.ok(ui.compensationUiWords);
 for(const language of ['en','de','es']){
  assert.deepEqual(Object.keys(ui.compensationUiWords[language]).sort(),Object.keys(ui.compensationUiWords.en).sort());
  assert.ok(Object.values(ui.compensationUiWords[language]).every(value=>typeof value==='string'&&value.length>0));
 }
 assert.equal(new Set(Object.values(ui.compensationUiWords).map(words=>words.undo)).size,3);
});

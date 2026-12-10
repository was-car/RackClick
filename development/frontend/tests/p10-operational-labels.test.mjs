import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import vm from 'node:vm';
import {transformSync} from 'esbuild';
import {inventoryReadWords} from '../src/inventory-read-words.ts';
import {inventoryWords} from '../src/inventory-words.ts';
import {words} from '../src/words.ts';

const source = name => readFileSync(new URL('../src/'+name, import.meta.url), 'utf8');
const component = transformSync(source('ConnectionBatchFields.jsx'), {loader:'jsx', format:'cjs'}).code;
const context = {module:{exports:{}}, React:{createElement:(type, props, ...children)=>({type,props,children})},
  require:name=>{
    if (name.endsWith('/rc9.jsx')) return {PT:{rj45:{label:'RJ45'}}};
    if (name.endsWith('/inventory-read-words.ts')) return {inventoryReadWords};
    if (name.endsWith('/inventory-words.ts')) return {inventoryWords};
    throw Error('Unexpected dependency '+name);
  }};
vm.runInNewContext(component, context);
function nodes(tree) {
  if (Array.isArray(tree)) return tree.flatMap(nodes);
  return tree && typeof tree==='object' ? [tree,...nodes(tree.children)] : [];
}
const content = node => Array.isArray(node)?node.map(content).join(''):
  typeof node==='object'&&node ? content(node.children) : (node ?? '');
for (const [lang, port, reserved, server] of [
  ['es','Puerto','Reservado','Servidor'],['de','Port','Reserviert','Server'],['en','Port','Reserved','Server']
]) {
  test('Batch ports have localized roles and states, with literal inventory labels in '+lang,()=>{
    const endpoint={groupId:'g1',groupType:'rj45',portId:'p1'};
    const tree=context.module.exports.ConnectionBatchFields({lang,disabled:false,setForm:()=>{},
      snapshot:{devices:[{id:'d1',name:'Straße / Cámara 北'}],portGroups:[{deviceId:'d1',id:'g1',type:'rj45',name:'Gäste'}],
        ports:[{groupId:'g1',id:'p1',type:'rj45',status:'reserved'}]},
      project:{serverEndpoints:{p1:'Toma Ñ / 北'}},form:{confirmReserved:false,pairs:[{from:endpoint,to:endpoint}]}});
    const labels=nodes(tree).filter(x=>x.type==='label').map(x=>content(x.children.filter(y=>typeof y==='string')));
    assert.ok(labels.includes(({es:'Desde',de:'Von',en:'From'})[lang]+' · '+port));
    const options=nodes(tree).filter(x=>x.type==='option').map(content);
    assert.ok(options.some(x=>x.includes('Toma Ñ / 北 · RJ45 · '+reserved+' · p1')));
    assert.ok(options.some(x=>x.includes('Straße / Cámara 北 · Gäste · RJ45')));
  });
  test('Header identifies the server in '+lang,()=>{
    assert.equal(words[lang].server,server);
    assert.match(source('ServerApp.jsx'), /<small>\{w\.server\} · [^<]+<\/small>/);
  });
}
for (const file of ['InventoryCatalogBrowser.jsx','InventoryPrivateTemplates.jsx']) {
  test(file+' renders recorded template PoE with the selected language',()=>{
    assert.match(source(file),/p\.poe\s*\?\s*w\.yes\s*:\s*w\.no/);
    for (const [language,yes,no] of [['es','Sí','No'],['de','Ja','Nein'],['en','Yes','No']]) {
      assert.equal(inventoryWords[language].yes,yes);
      assert.equal(inventoryWords[language].no,no);
    }
  });
}

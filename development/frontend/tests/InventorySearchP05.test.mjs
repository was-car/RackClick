import test from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {createRequire} from 'node:module';
import vm from 'node:vm';
import {allows,RackClickApi} from '../src/api.ts';
import {loadInventoryRead,readKinds,readFamilies,readStatuses} from '../src/inventory-read-views.ts';
import {inventoryReadWords} from '../src/inventory-read-words.ts';
const {transformSync}=createRequire(import.meta.url)('esbuild');
const id=n=>'73000000-0000-4000-8000-'+String(n).padStart(12,'0');
const actor=id(1),customer=id(2),query='Café Ω <img src=x onerror=fixture>',filters={query,kind:'all',status:'all',family:'all',offset:0,limit:25};
const baseProject={customerId:customer,revision:7,sites:[],buildings:[],rooms:[],racks:[],devices:[],portGroups:[],ports:[],connections:[]};
const session={user:{id:actor,houseId:id(3),userName:'Search fixture'},permissions:{systemhausCapabilities:[],customers:[{customerId:customer,capabilities:['inventory.read']}]}};
const text=node=>Array.isArray(node)?node.map(text).join(''):node&&typeof node==='object'?text(node.children??[]):typeof node==='string'||typeof node==='number'?String(node):'';
const nodes=node=>Array.isArray(node)?node.flatMap(nodes):node&&typeof node==='object'?[node,...nodes(node.children??[])]:[];

function renderRead(lang,{authorized=true}={}){
 const api={actorId:actor},project=structuredClone(baseProject),data={customerId:customer,revision:7,query,kind:'all',status:null,family:null,offset:0,limit:25,total:0,nextOffset:null,items:[]};
 const token=JSON.stringify([actor,actor,customer,7,filters,'search',true,authorized]);
 const values=[true,'search',filters,{token,data},null,false,false,false,''];let state=0;
 const React={Fragment:'fragment',createElement:(type,props,...children)=>({type,props:props??{},children}),useState:initial=>[state<values.length?values[state++]:typeof initial==='function'?initial():initial,()=>{}],useEffect:()=>{},useRef:value=>({current:value})};
 const source=readFileSync(new URL('../src/InventoryReadViews.jsx',import.meta.url),'utf8').replace(/^import[^\n]*\n/gm,'');
 const code=transformSync(source,{loader:'jsx',format:'cjs',target:'es2020'}).code,module={exports:{}};
 vm.runInNewContext(code,{module,exports:module.exports,React,allows,loadInventoryRead,readKinds,readFamilies,readStatuses,inventoryReadWords,physicalConnectorLabel:value=>value,connectorDescriptorLabel:(_,value)=>value,spreadsheetWords:{},InventoryReportExport:()=>null,InventorySpreadsheetExport:()=>null,AbortController});
 return module.exports.InventoryReadViews({api,session,project,lang,onRefresh:()=>{},onNavigate:()=>{},authorityLost:!authorized});
}

for(const lang of ['en','de','es'])test('empty '+lang+' shows the exact literal query as React text without active markup',()=>{
 const tree=renderRead(lang),empty=nodes(tree).find(n=>n.type==='p'&&text(n).includes(inventoryReadWords[lang].empty));
 assert.ok(empty,'empty result message is visible');assert.ok(text(empty).includes(query),'empty result message identifies the literal query');
 assert.equal(nodes(tree).some(n=>['img','script','svg'].includes(n.type)),false);
 assert.equal(nodes(tree).some(n=>Object.hasOwn(n.props??{},'dangerouslySetInnerHTML')),false);
});

for(const lang of ['en','de','es'])test('search scope '+lang+' explains client search versus local rack and cable views',()=>{
 const tree=renderRead(lang),scope=nodes(tree).find(n=>Object.hasOwn(n.props??{},'data-read-scope-help'));
 assert.ok(scope,'scope explanation is visible');
 const value=text(scope);assert.ok(value.includes({en:'client',de:'Kunden',es:'cliente'}[lang]));assert.ok(/rack/i.test(value));assert.ok(value.includes(inventoryReadWords[lang].connections));
});

test('authority loss removes search result and scope content',()=>{
 const tree=renderRead('es',{authorized:false});assert.equal(nodes(tree).some(n=>Object.hasOwn(n.props??{},'data-read-summary')),false);assert.equal(text(tree).includes(query),false);
});

function block(source,marker){
 const start=source.indexOf(marker);assert.ok(start>=0,marker);const bodyStart=start+marker.length;let depth=1,quote=null,escaped=false;
 for(let i=bodyStart;i<source.length;i++){
  const c=source[i];if(quote){if(escaped){escaped=false;continue;}if(c==='\\'){escaped=true;continue;}if(c===quote)quote=null;continue;}
  if(c==='"'||c==="'"||c==='`'){quote=c;continue;}if(c==='{')depth++;if(c==='}'&&--depth===0)return source.slice(bodyStart,i);
 }
 throw Error('Unclosed production callback');
}
const physical=readFileSync(new URL('../generated/rc9.jsx',import.meta.url),'utf8');
const irPortFace=vm.runInNewContext('(d,p)=>{'+block(physical,'function irPortFace(d,p){')+'}');
function navigate(face,type,preset){
 const port={id:id(8),deviceId:id(7),face,type,gn:1},projected={id:id(7),name:'Homónimo',preset,ports:[{...port,rackclickFace:face==='auto'?undefined:face}]};
 let selectedFace=null,focused=null;const body=block(readFileSync(new URL('../src/InventoryPanel.jsx',import.meta.url),'utf8'),'onNavigate={item=>{');
 const fn=vm.runInNewContext('(item)=>{'+body+'}',{snapshot:{ports:[port]},project:{devices:new Map([[projected.id,projected]])},irPortFace,setFace:value=>{selectedFace=value;},setActiveRackId:()=>{},setHierarchyOpen:()=>{},setCollapsed:fn=>fn(new Set([projected.id])),requestAnimationFrame:fn=>fn(),document:{querySelector:selector=>({setAttribute:()=>{},focus:()=>{focused=selector;},scrollIntoView:()=>{}})}});
 fn({id:port.id,kind:'port',rackId:id(9),deviceId:projected.id});return {selectedFace,focused};
}
for(const [face,type,preset,expected]of [['rear','rj45','switch','rear'],['auto','power','switch','rear'],['auto','rj45','nas','rear'],['auto','rj45','switch','front']])test('UUID navigation reveals '+face+'/'+type+'/'+preset+' on the adopted renderer face',()=>{
 const result=navigate(face,type,preset);assert.equal(result.selectedFace,expected);assert.equal(result.focused,'[data-vport="'+id(8)+'"]');
});

test('late actor or changed customer cannot publish a previous client search page',async()=>{
 const api=new RackClickApi();api.actorId=actor;const p=structuredClone(baseProject),f={...filters,query:''};
 const data={customerId:customer,revision:7,query:'',kind:'all',status:null,family:null,offset:0,limit:25,total:0,nextOffset:null,items:[]};
 api.request=async()=>{api.actorId=id(20);return {data,etag:'"7"'};};await assert.rejects(loadInventoryRead(api,actor,p,'search',f),e=>e.code==='actor_changed');
 api.actorId=actor;api.request=async()=>{p.customerId=id(21);return {data,etag:'"7"'};};await assert.rejects(loadInventoryRead(api,actor,p,'search',f),e=>e.code==='response_invalid');
});

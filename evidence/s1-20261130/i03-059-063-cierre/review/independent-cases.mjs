import assert from 'node:assert/strict';
import test from 'node:test';
import {readFileSync} from 'node:fs';
import {pathToFileURL} from 'node:url';

const root = 'C:/RackClick_SVR/.local/github-installable-20261112/worktree';
const load = name => import(pathToFileURL(`${root}/development/frontend/src/${name}`).href);
const matrix = JSON.parse(readFileSync(`${root}/docs/I03-SOPORTE-RECHAZOS-Y-LIMITES.json`, 'utf8'));
const {validConnectorDescriptor, recordedConnectorDescriptor, recordedGroupClassification} = await load('hardware-connector-classification.mjs');
const {validTemplateDefinition} = await load('private-templates.ts');
const {poeEnabled, poeBudget} = await load('poe-budget.ts');
const {batchPortIds, projectToRc9} = await load('inventory-model.ts');

test('all 1219 recorded descriptor classifications match current real predicate', () => {
  for (const row of matrix.descriptorRows) assert.equal(validConnectorDescriptor(row.type,row.value), row.classified, JSON.stringify(row));
});

test('all 207 template surface rows reproduce, including explicit power_dc limitation', () => {
  for (const row of matrix.templateRows) {
    const definition = {kind:'rackEquipment',sizeU:1,poeBudget:null,icon:'x',color:'#123456',visualFamily:'panel',portGroups:[{key:'g1',type:row.type==='rj45_poe'?'rj45':row.type,name:'',prefix:'',sortOrder:0,ports:[{gn:1,sortOrder:0,type:row.type,label:'',poe:row.type==='rj45_poe',color:null,face:row.face,powerRole:row.role}]}]};
    assert.equal(validTemplateDefinition(definition), row.accepted, JSON.stringify(row));
  }
});

test('all 368 PoE eligibility rows reproduce without conflating OFF and status', () => {
  for (const row of matrix.poeEligibilityRows) {
    const p = {type:row.type,status:row.status};
    if(row.poeInput!=='missing')p.poe=JSON.parse(row.poeInput);
    assert.equal(poeEnabled(p),row.eligible,JSON.stringify(row));
  }
});

test('catalogue classification requires profile, revision, group, type, face and recorded value', () => {
  const group={key:'serial',type:'console',face:'rear',physicalConnector:'serial-de9',physicalFace:'bottom',interfaceRole:'serial',signalRole:'bidi'};
  const d={hardwareProfileKey:'fixed-model',properties:{hardwareProfileVersion:'r7'}};
  const p={type:'console',face:'rear',properties:{hardwareGroupKey:'serial',hardwarePhysicalConnector:'serial-de9',hardwarePhysicalFace:'bottom',hardwareInterfaceRole:'serial',hardwareSignalRole:'bidi'}};
  const lookup=(key,revision)=>key==='fixed-model'&&revision==='r7'?{key,groups:[group]}:null;
  assert.equal(recordedConnectorDescriptor(d,p,lookup),'serial-de9');
  assert.equal(recordedGroupClassification(d,p,lookup,'physicalFace'),'bottom');
  for(const [dd,pp] of [[{...d,hardwareProfileKey:null},p],[{...d,properties:{hardwareProfileVersion:'other'}},p],[d,{...p,type:'rj45'}],[d,{...p,face:'front'}],[d,{...p,properties:{...p.properties,hardwareGroupKey:'other'}}],[d,{...p,properties:{...p.properties,hardwarePhysicalConnector:'iec-c13'}}]])assert.equal(recordedConnectorDescriptor(dd,pp,lookup),null);
  assert.equal(recordedGroupClassification(d,{...p,properties:{...p.properties,hardwarePhysicalFace:'top'}},lookup,'physicalFace'),null);
  assert.equal(recordedGroupClassification(d,p,lookup,'notAField'),null);
});

test('explicit group and UUID isolate repeated gn; projection preserves faces and identities', () => {
  const snapshot={devices:[{id:'d',name:'User Nombre',kind:'rackEquipment',rackId:null,roomId:null,sizeU:1,sortOrder:0,poeBudget:null,properties:{}}],portGroups:[{id:'ga',deviceId:'d',type:'rj45',name:'A',prefix:'',sortOrder:0},{id:'gb',deviceId:'d',type:'rj45',name:'B',prefix:'',sortOrder:1}],ports:[{id:'a',deviceId:'d',groupId:'ga',type:'rj45',gn:1,sortOrder:0,label:'User Label',status:'free',poe:false,watts:0,color:null,face:'front',powerRole:'unspecified',properties:{}},{id:'b',deviceId:'d',groupId:'gb',type:'rj45_poe',gn:1,sortOrder:1,label:'User Label B',status:'disabled',poe:false,watts:4.5,color:null,face:'rear',powerRole:'unspecified',properties:{}}],racks:[],rooms:[],sites:[],buildings:[],connections:[]};
  const before=JSON.stringify(snapshot);
  assert.deepEqual(batchPortIds(snapshot,'d','ga',['a']),{deviceId:'d',groupId:'ga',expectedType:'rj45',portIds:['a']});
  for(const ids of [['a','b'],['b'],[1],['a','a'],[]])assert.throws(()=>batchPortIds(snapshot,'d','ga',ids));
  const view=projectToRc9(snapshot,'Client Nombre');
  const ports=view.devices.get('d').ports;
  assert.deepEqual(ports.map(p=>[p.id,p.groupId,p.gn,p.rackclickFace,p.watts,p.label]),[['a','ga',1,'front',0,'User Label'],['b','gb',1,'rear',4.5,'User Label B']]);
  assert.equal(JSON.stringify(snapshot),before);
});

test('decimal equality, unknown count and OFF/AC exclusion remain distinct and nonmutating', () => {
  const ports=[{type:'rj45_poe',watts:.1,status:'disabled'},{type:'rj45_poe',watts:.2,status:'faulty'},{type:'rj45_poe',watts:null},{type:'rj45_poe',watts:50,poe:false},{type:'power',watts:90},{type:'rj45',watts:0,poe:true}];
  const before=JSON.stringify(ports);
  assert.deepEqual(poeBudget({poeBudget:.3},ports),{sum:.3,unknown:1,eligible:4,budget:.3,exceeded:false,incomplete:true});
  assert.equal(poeBudget({poeBudget:0},ports).exceeded,true);
  assert.equal(poeBudget({poeBudget:null},ports).budget,null);
  assert.equal(JSON.stringify(ports),before);
});

import test from 'node:test';
import assert from 'node:assert/strict';
import {RackClickApi} from '../src/api.ts';
import {ChangeInbox,changeActions,readClientChanges} from '../src/client-changes.ts';
const id=n=>n.toString(16).padStart(8,'0')+'-1111-4111-8111-111111111111',actor=id(1),other=id(2),customer=id(3),device=id(4),group=id(5),port=id(6),cable=id(7);
const unavailable=()=>({status:'notAvailable',beforePorts:[],afterPorts:[],beforeConnections:[],afterConnections:[]});
const event=(revision=4)=>({id:id(revision+20),actor:{id:other,userNameCurrent:'Actual <img> Ω 😀'},action:'inventory.device.update',resourceId:device,revisionBefore:revision,revisionAfter:revision+1,occurredAt:'2026-10-17T01:23:45.123456Z',context:unavailable()});
const page=()=>({customerId:customer,currentRevision:5,nextRevision:5,hasMore:false,refreshRequired:false,events:[event()]});
const api=(value,etag)=>{const a=new RackClickApi(async(url,init)=>{assert.equal(url,'/api/v1/customers/'+customer+'/changes?afterRevision=4&limit=50');assert.equal(init.body,undefined);assert.equal(init.method,undefined);assert.equal(init.cache,'no-store');assert.equal(init.credentials,'same-origin');return new Response(JSON.stringify(value),{headers:{ETag:etag??'"'+value.currentRevision+'"'}})});a.actorId=actor;return a};
const read=value=>readClientChanges(api(value),customer,4,actor);
const portRef=()=>({id:port,deviceId:device,groupId:group,type:'rj45_poe',gn:1});
const conn=()=>({id:cable,fromPortId:port,toPortId:id(8)});
test('GET autenticado sin escritura ni CSRF; cursor inicial explícito cubre carrera',async()=>assert.deepEqual(await read(page()),page()));
test('35 acciones finitas y orden por revisión, no por fechas',async()=>{assert.equal(changeActions.size,35);assert.equal(changeActions.has('inventory.device.createFromCatalog'),true);const p=page();p.events=[event(4),event(5)];p.events[0].action='inventory.device.createFromCatalog';assert.deepEqual(p.events[0].context,unavailable());p.events[1].occurredAt='2020-01-01T00:00:00Z';p.currentRevision=p.nextRevision=6;assert.deepEqual(await read(p),p);const captured=structuredClone(p);captured.events[0].context.status='captured';await assert.rejects(()=>read(captured),{code:'response_invalid'})});
test('inicialización sin after ygap/afterfuturo no inventan eventos',async()=>{const p=page();p.events=[];p.refreshRequired=true;assert.deepEqual(await read(p),p);const init={...p,refreshRequired:false};const a=api(init);a.fetcher=async(url)=>{assert.equal(url,'/api/v1/customers/'+customer+'/changes?limit=50');return new Response(JSON.stringify(init),{headers:{ETag:'"5"'}})};assert.deepEqual(await readClientChanges(a,customer,null),init)});
test('puertos por UUID/grupo/tipo ygn repetible enotrogrupo; cambioPoE preservaidentidad',async()=>{const p=page(),e=p.events[0];e.action='inventory.ports.update';e.context={...unavailable(),status:'captured',beforePorts:[portRef()],afterPorts:[{...portRef(),type:'rj45'}]};assert.deepEqual(await read(p),p)});
for(const action of ['create','createBatch','update','disconnect','reconnect'])test('forma conexióntipada '+action,async()=>{const p=page(),e=p.events[0];e.action='inventory.connections.'+action;e.resourceId=cable;e.context={...unavailable(),status:'captured',beforeConnections:['create','createBatch'].includes(action)?[]:[conn()],afterConnections:action==='disconnect'?[]:[{...conn(),...(action==='reconnect'?{toPortId:id(9)}:{})}]};assert.deepEqual(await read(p),p)});
for(const [name,mutate]of Object.entries({
 wrongCustomer:p=>p.customerId=id(99),unknownAction:p=>p.events[0].action='inventory.unknown.update',extraSecret:p=>p.events[0].context.secret='not-published',gapWithoutFlag:p=>p.events[0].revisionBefore=3,duplicateEvent:p=>{p.events.push(p.events[0]);p.currentRevision=p.nextRevision=6},wrongNext:p=>p.nextRevision=4,wrongMore:p=>p.hasMore=true,unsafeRevision:p=>p.currentRevision=Number.MAX_SAFE_INTEGER+1,futureWithoutGap:p=>p.currentRevision=p.nextRevision=3,invalidActor:p=>p.events[0].actor.id='0',invalidDate:p=>p.events[0].occurredAt='yesterday',wrongResource:p=>p.events[0].resourceId='',notAvailableWithRefs:p=>p.events[0].context.beforePorts=[portRef()],capturedUnsupported:p=>p.events[0].context.status='captured',invalidArrayEntry:p=>p.events[0].context.beforePorts=[null],gapWithEvent:p=>p.refreshRequired=true
}))test('rechaza DTO incoherente: '+name,async()=>{const p=page();mutate(p);await assert.rejects(()=>read(p),{code:'response_invalid'})});
test('captured valida IDs/tipo/grupo/orden/límites yno permite nombreshistóricos',async()=>{const source=page(),e=source.events[0];e.action='inventory.ports.update';e.context={...unavailable(),status:'captured',beforePorts:[portRef()],afterPorts:[{...portRef(),type:'rj45'}]};for(const mutate of [p=>p.events[0].context.afterPorts[0].id=id(10),p=>p.events[0].context.afterPorts[0].groupId=id(10),p=>p.events[0].context.afterPorts[0].type='sfp',p=>p.events[0].context.afterPorts[0].gn=0,p=>p.events[0].context.afterPorts[0].gn=2147483648,p=>p.events[0].context.afterPorts[0].name='fake history']){const p=structuredClone(source);mutate(p);await assert.rejects(()=>read(p),{code:'response_invalid'})}});
test('conexiones niegan extremosduplicados yupdate quecambiaextremos',async()=>{const p=page(),e=p.events[0];e.action='inventory.connections.update';e.resourceId=cable;e.context={...unavailable(),status:'captured',beforeConnections:[conn()],afterConnections:[{...conn(),toPortId:id(9)}]};await assert.rejects(()=>read(p),{code:'response_invalid'});e.action='inventory.connections.createBatch';e.context.beforeConnections=[];e.context.afterConnections=[conn(),{...conn(),id:id(10)}];await assert.rejects(()=>read(p),{code:'response_invalid'})});
test('un grupo capturado no mezcla familias de conectores',async()=>{const p=page(),e=p.events[0];e.action='inventory.ports.update';const ports=[portRef(),{...portRef(),id:id(18),gn:2,type:'power'}];e.context={...unavailable(),status:'captured',beforePorts:ports,afterPorts:structuredClone(ports)};await assert.rejects(()=>read(p),{code:'response_invalid'})});
test('ETag, cambioactor, abortsignal ycursor inválido',async()=>{await assert.rejects(()=>readClientChanges(api(page(),'"4"'),customer,4),{code:'response_invalid'});const a=api(page());a.actorId=other;await assert.rejects(()=>readClientChanges(a,customer,4,actor),{code:'actor_changed'});const b=api(page());b.fetcher=async()=>{b.actorId=other;return new Response(JSON.stringify(page()),{headers:{ETag:'"5"'}})};await assert.rejects(()=>readClientChanges(b,customer,4,actor),{code:'actor_changed'});await assert.rejects(()=>readClientChanges(api(page()),customer,0),{code:'changes_cursor_invalid'});const c=api(page()),controller=new AbortController();c.fetcher=async(url,init)=>{assert.equal(init.signal,controller.signal);return new Response(JSON.stringify(page()),{headers:{ETag:'"5"'}})};await readClientChanges(c,customer,4,actor,controller.signal)});
test('inbox deduplica; no adelanta snapshot/applied; retirar sólo trasaplicarrevisión',()=>{const box=new ChangeInbox(4),p=page();assert.equal(box.accept(p,4,actor),true);assert.equal(box.events.length,1);assert.equal(box.cursor,5);assert.equal(box.accept(p,4,actor),false);assert.equal(box.events.length,1);box.apply(4);assert.equal(box.events.length,1);box.apply(5);assert.equal(box.events.length,0)});
test('inbox acota50, cuentaotrosautores yresetea advertencia sóloalcubrircurrent',()=>{const box=new ChangeInbox(4);for(let revision=4;revision<65;revision++){const e=event(revision);if(revision===5)e.actor.id=actor;box.accept({customerId:customer,currentRevision:65,nextRevision:revision+1,hasMore:revision+1<65,refreshRequired:false,events:[e]},revision,actor)}assert.equal(box.events.length,50);assert.equal(box.more,true);box.apply(64);assert.equal(box.events.length,1);assert.equal(box.more,true);box.apply(65);assert.equal(box.more,false);assert.equal(box.events.length,0)});
test('inbox conserva gaps ypermite refresco explícito despuésdecursorfuturo',()=>{const box=new ChangeInbox(10),p={customerId:customer,currentRevision:5,nextRevision:5,hasMore:false,refreshRequired:true,events:[]};box.accept(p,10,actor);assert.equal(box.cursor,5);assert.equal(box.refreshRequired,true);box.apply(5);assert.equal(box.refreshRequired,false);box.clear();assert.equal(box.events.length,0)});

test('lote devices.delete valida UUID batch/event del servidor y contexto no publicado',async()=>{const p=page();p.events[0].action='inventory.devices.delete';p.events[0].resourceId=p.events[0].id;assert.deepEqual(await read(p),p);for(const resource of [null,id(88)]){const wrong=structuredClone(p);wrong.events[0].resourceId=resource;await assert.rejects(()=>read(wrong),{code:'response_invalid'})}p.events[0].context.status='captured';await assert.rejects(()=>read(p),{code:'response_invalid'})});

test('compensation publishes the same bounded port context without historical labels',async()=>{const p=page(),e=p.events[0];e.action='inventory.operations.compensate';e.context={...unavailable(),status:'captured',beforePorts:[portRef()],afterPorts:[portRef()]};assert.deepEqual(await read(p),p);e.context.afterPorts[0].groupId=id(99);await assert.rejects(()=>read(p),{code:'response_invalid'})});


test('private template creation publishes current actor/revision/resource without blueprint and unknown actions remain rejected',async()=>{
 const p=page(),e=p.events[0];e.action='inventory.device.createFromPrivateTemplate';assert.deepEqual(await read(p),p);assert.deepEqual(e.context,unavailable());
 const box=new ChangeInbox(4);assert.equal(box.accept(p,4,actor),true);assert.equal(box.events[0].actor.id,other);assert.equal(box.events[0].resourceId,device);assert.equal(box.events[0].revisionAfter,5);
 for(const mutate of [x=>x.events[0].action='inventory.device.createFromPublicTemplate',x=>x.events[0].actor.id='unknown',x=>x.events[0].revisionAfter=6,x=>x.events[0].context.definition={secret:'unpublished'}]){const bad=structuredClone(p);mutate(bad);await assert.rejects(()=>read(bad),{code:'response_invalid'})}
});

test('CSV import accepts the recorded endpoints of multiple distinct cables', async () => {
  const value = page();
  const entry = value.events[0];
  entry.action = 'inventory.connections.importCsv';
  entry.resourceId = cable;
  entry.context = {...unavailable(), status: 'captured', afterConnections: [
    conn(), {id: id(20), fromPortId: id(21), toPortId: id(22)}
  ]};
  assert.deepEqual(await read(value), value);
  entry.context.afterConnections[1].toPortId = port;
  await assert.rejects(() => read(value), {code: 'response_invalid'});
});

test('customer import commit is visible without inventing cable details', async () => {
  const value = page();
  const entry = value.events[0];
  entry.action = 'inventory.client.import.commit';
  entry.resourceId = customer;
  assert.deepEqual(await read(value), value);
  entry.context = {...unavailable(), status: 'captured', afterConnections: [conn()]};
  await assert.rejects(() => read(value), {code: 'response_invalid'});
  entry.action = 'inventory.client.import.unknown';
  entry.context = unavailable();
  await assert.rejects(() => read(value), {code: 'response_invalid'});
});

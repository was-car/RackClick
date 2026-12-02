import assert from 'node:assert/strict';
import {readFileSync,writeFileSync,mkdirSync,existsSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {resolve,dirname} from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {execFileSync} from 'node:child_process';

// Analiza la definición C#; NO ejecuta C# ni sustituye las pruebas CLR adjuntas.
// Los únicos predicados de producto ejecutados aquí son los imports JS/TS indicados.
const here=dirname(fileURLToPath(import.meta.url)), repo=resolve(here,'../../..');
const root=resolve(repo,'../../..');
const read=p=>readFileSync(resolve(repo,p),'utf8');
const sha=b=>createHash('sha256').update(b).digest('hex');
const pin=p=>({path:p,sha256:sha(readFileSync(resolve(repo,p)))});
const save=(p,v)=>writeFileSync(resolve(repo,p),JSON.stringify(v,null,2)+'\n');
const sourceNames=[
 'development/server/src/RackClick.Domain/InventoryRules.cs',
 'development/server/src/RackClick.Domain/FamilyLRules.cs',
 'development/server/src/RackClick.Domain/PhysicalConnectors.cs',
 'development/server/src/RackClick.Server/InventoryConnections.cs',
 'development/server/src/RackClick.Server/InventoryDevices.cs',
 'development/server/src/RackClick.Server/InventoryStore.cs',
 'development/server/src/RackClick.Server/InventoryInversePhysicalValidation.cs',
 'development/server/src/RackClick.Server/InventoryRc9Catalog.cs',
 'development/server/src/RackClick.Server/InventoryRc9CatalogData.g.cs',
 'development/server/src/RackClick.Server/PrivateDeviceTemplates.cs',
 'development/server/src/RackClick.Server/InventoryDataAdministrationArchive.cs',
 'development/server/tests/RackClick.Quality.Tests/PhysicalMediaRulesTests.cs',
 'development/server/tests/RackClick.Quality.Tests/HardwareFamilyRulesTests.cs',
 'development/server/tests/RackClick.Quality.Tests/FamilyLRulesTests.cs',
 'development/frontend/src/connector-contract7.mjs',
 'development/frontend/src/connector-contract-family.mjs',
 'development/frontend/src/connector-contract-l.mjs',
 'development/frontend/src/hardware-connector-classification.mjs',
 'development/frontend/src/hardware-connector-family-l.mjs',
 'development/frontend/src/inventory-model.ts',
 'development/frontend/src/private-templates.ts',
 'development/frontend/src/private-template-config-editor.ts',
 'development/frontend/src/poe-budget.ts',
 'development/frontend/src/inventory-catalog.ts',
 'development/frontend/build.mjs',
 'development/frontend/tests/connector-contract7.test.mjs',
 'development/frontend/tests/connector-family-reports.test.mjs',
 'docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json'
];
const sourcePins=sourceNames.map(pin), guardPath=resolve(here,'FUENTES-PINADAS.json');
if(existsSync(guardPath))assert.deepEqual(JSON.parse(readFileSync(guardPath)),sourcePins,'Fuente cambió desde el pin');
else writeFileSync(guardPath,JSON.stringify(sourcePins,null,2)+'\n');
const base=JSON.parse(read('docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json'));
assert.equal(pin('docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json').sha256,'fb3441fa81ddb1114596f04411c771f52b64e49f93677a5c1ed4e6c0897e8ba2');
const ir=read(sourceNames[0]),fl=read(sourceNames[1]);
const strings=t=>[...t.matchAll(/"([^"\r\n]+)"/g)].map(m=>m[1]);
const types=strings(ir.match(/PortTypes\s*=\s*\[([^\]]+)\]/)[1]);
const extra=strings(fl.match(/ExtraTypes\s*=\s*\[([^\]]+)\]/)[1]);
const baselineTypes=base.portTypes.map(p=>p.type),later=types.filter(t=>!baselineTypes.includes(t));
assert.equal(types.length,23);assert.equal(new Set(types).size,23);assert.equal(later.length,13);
assert.deepEqual(later.filter(t=>!extra.includes(t)),['sfp56','qsfpdd','idc']);
assert.match(ir,/hardwareBound \|\| FamilyLRules\.ExtraTypes\.Contains/);
assert.match(ir,/first != second/);
assert.match(ir,/PortType\(value\) == "rj45_poe" \? "rj45" : value/);
const family=t=>t==='rj45_poe'?'rj45':t;
const roles=['unspecified','inlet','outlet'],faces=['auto','front','rear'],statuses=['free','reserved','disabled','faulty'];
const systems=['dc','usb-pd','unifi-smartpower'];
const exact=new Set(later);
function connector(a,b,hardware){return !(hardware||exact.has(a)||exact.has(b))||family(a)===family(b);}
function power(a,ar,as,b,br,bs){
 if(a==='power_dc'||b==='power_dc')return a==='power_dc'&&b==='power_dc'&&ar!=='unspecified'&&br!=='unspecified'&&ar!==br&&systems.includes(as)&&systems.includes(bs)&&as===bs;
 return (a==='power')===(b==='power')&&!(a==='power'&&ar!=='unspecified'&&ar===br);
}
const typePairs=[],endpoints=types.flatMap(type=>(['power','power_dc'].includes(type)?roles:['unspecified']).map(role=>({type,role})));
for(const a of types)for(const b of types)typePairs.push({first:a,second:b,genericConnectorAllowed:connector(a,b,false),hardwareConnectorAllowed:connector(a,b,true)});
const endpointPairs=[];
for(const a of endpoints)for(const b of endpoints){
 const pa=power(a.type,a.role,a.type==='power_dc'?'dc':null,b.type,b.role,b.type==='power_dc'?'dc':null);
 endpointPairs.push({first:a,second:b,powerAllowed:pa,genericAllowed:pa&&connector(a.type,b.type,false),hardwareAllowed:pa&&connector(a.type,b.type,true)});
}
const dcSystemPairs=[];
for(const a of [null,...systems,'unknown'])for(const b of [null,...systems,'unknown'])for(const ar of roles)for(const br of roles){
 // Invalid non-null system is a 422 when evaluated; Pair.PowerSystem validates external values before calling PowerPair.
 dcSystemPairs.push({systemA:a,systemB:b,roleA:ar,roleB:br,allowed:power('power_dc',ar,a,'power_dc',br,b),invalidMetadata:a==='unknown'||b==='unknown'});
}
assert.equal(typePairs.length,529);assert.equal(endpoints.length,27);assert.equal(endpointPairs.length,729);
assert.equal(typePairs.filter(p=>p.genericConnectorAllowed).length,113);
assert.equal(typePairs.filter(p=>p.hardwareConnectorAllowed).length,25);
assert.equal(endpointPairs.filter(p=>p.genericAllowed).length,102);
assert.equal(endpointPairs.filter(p=>p.hardwareAllowed).length,32);
// 81 legacy data + 7 AC roles + 12 exact new data + 2 DC opposite roles = 102.
// Hardware: 11 legacy data + 7 AC + 12 new data + 2 DC = 32.
const imod=async p=>import(pathToFileURL(resolve(repo,p)).href);
const [{validTemplateDefinition},{poeEnabled},{validConnectorDescriptor,connectorDescriptors,recordedConnectorDescriptor,recordedGroupClassification},{extendedConnectorDescriptors,extendedConnectorMetadata},{additionalConnectorMetadata},{familyConnectorMetadata}]=await Promise.all([
 imod('development/frontend/src/private-templates.ts'),imod('development/frontend/src/poe-budget.ts'),
 imod('development/frontend/src/hardware-connector-classification.mjs'),imod('development/frontend/src/hardware-connector-family-l.mjs'),
 imod('development/frontend/src/connector-contract7.mjs'),imod('development/frontend/src/connector-contract-family.mjs')
]);
const combined={...Object.fromEntries(base.portTypes.map(p=>[p.type,Object.fromEntries(Object.entries(p).filter(([k])=>k!=='type'))])),...additionalConnectorMetadata,...familyConnectorMetadata,...extendedConnectorMetadata};
assert.deepEqual(new Set(Object.keys(combined)),new Set(types));
for(const p of base.portTypes)for(const key of ['label','shape','color'])assert.equal(combined[p.type][key],p[key]);
const descriptors={};for(const [type,values]of Object.entries(connectorDescriptors))descriptors[type]=[...values];
for(const [type,values]of Object.entries(extendedConnectorDescriptors))descriptors[type]=[...(descriptors[type]||[]),...values];
const descriptorValues=Object.values(descriptors).flat();assert.equal(descriptorValues.length,52);assert.equal(new Set(descriptorValues).size,52);
const descriptorRows=[];
for(const type of types)for(const value of [null,...descriptorValues]){
 const actual=validConnectorDescriptor(type,value),expected=value!==null&&!!descriptors[type]?.includes(value);
 assert.equal(actual,expected);descriptorRows.push({type,value,classified:actual});
}
const templateRows=[];
for(const type of types)for(const face of faces)for(const role of roles){
 const definition={kind:'rackEquipment',sizeU:1,poeBudget:null,icon:'x',color:'#123456',visualFamily:'panel',portGroups:[{key:'g1',type:family(type),name:'',prefix:'',sortOrder:0,ports:[{gn:1,sortOrder:0,type,label:'',poe:type==='rj45_poe',color:null,face,powerRole:role}]}]};
 const accepted=validTemplateDefinition(definition);assert.equal(accepted,type==='power'||role==='unspecified');
 templateRows.push({type,face,role,accepted});
}
const poeRows=[];for(const type of types)for(const status of statuses)for(const v of ['missing','false','true','null']){
 const p={type,status};if(v!=='missing')p.poe=JSON.parse(v);
 const eligible=poeEnabled(p);assert.equal(eligible,(type==='rj45'&&v==='true')||(type==='rj45_poe'&&v!=='false'));
 poeRows.push({type,status,poeInput:v,eligible});
}
for(const expected of base.poeEligibility)assert.deepEqual(poeRows.find(p=>p.type===expected.type&&p.status===expected.status&&p.poeInput===expected.poeInput),expected);
const trustChecks=[];
const g={key:'g',type:'console',face:'front',physicalConnector:'serial-de9',physicalFace:'top',interfaceRole:'serial',signalRole:'bidi'};
const profile={key:'model',groups:[g]},d={hardwareProfileKey:'model',properties:{hardwareProfileVersion:'v1'}},p={type:'console',face:'front',properties:{hardwareGroupKey:'g',hardwarePhysicalConnector:'serial-de9',hardwarePhysicalFace:'top',hardwareInterfaceRole:'serial',hardwareSignalRole:'bidi'}};
const find=(key,revision)=>key==='model'&&revision==='v1'?profile:null;
assert.equal(recordedConnectorDescriptor(d,p,find),'serial-de9');
assert.equal(recordedGroupClassification(d,p,find,'physicalFace'),'top');
trustChecks.push('descriptor and physicalFace bound positive');
for(const [name,dd,pp]of [['no profile',{properties:d.properties},p],['wrong version',{...d,properties:{hardwareProfileVersion:'latest'}},p],['wrong group',d,{...p,properties:{...p.properties,hardwareGroupKey:'other'}}],['wrong raw type',d,{...p,type:'rj45'}],['wrong face',d,{...p,face:'rear'}],['forged descriptor',d,{...p,properties:{...p.properties,hardwarePhysicalConnector:'iec-c13'}}]]){
 assert.equal(recordedConnectorDescriptor(dd,pp,find),null);trustChecks.push(name+' rejected');
}
const baselineManifest=read('evidence/s1-20261119/i03-01-rc9/SHA256SUMS').trim().split(/\r?\n/).map(line=>{
 const m=/^([a-f0-9]{64})\s+(.+)$/.exec(line);assert.ok(m);const path='evidence/s1-20261119/i03-01-rc9/'+m[2];const actual=pin(path).sha256;assert.equal(actual,m[1]);return{path,sha256:actual};
});
const priorContexts=JSON.parse(read('evidence/s1-20261119/i03-01-rc9/FUENTES-CONTEXTO.json')).contextFiles.filter(f=>f.path.startsWith('evidence/')).map(f=>{
 assert.equal(pin(f.path).sha256,f.sha256);return{...f,attribution:'historical bounded context, not reexecuted'};
});
const historicalFamilyReceipts=[
 ['evidence/s1-20261102/integracion506l/RESULTADOS.json','f4f2a5a40860cd669e998f1f9cdb50280d67f5492975df7225f46a22d7ab248e'],
 ['evidence/s1-20261102/integracion506l/GUARDAS-SQL-VERDE.json','05b90e218dc7f6739e5e8236571ea240b1149d26f799c6543702db37f960e629'],
 ['evidence/s1-20261101/integracion506/GREEN-FIXED-ROLE.json','25121685de6f6448b0f50c4ecf0ee8f99d9ff8f9d9e9e10499e501eb93d52912'],
 ['evidence/s1-20261101/integracion506l/review/ADENDA-FRESH06-20261102.json','3e6cba60f5c92d05348854ac749849a3640145056486181b1714c241e87b86b9']
].map(([path,expected])=>{const actual=sha(readFileSync(resolve(root,path)));assert.equal(actual,expected);return{tree:'ROOT',path,sha256:actual,attribution:'historical receipt only; current FamilyLRules differs from original build'};});
const historicSources=JSON.parse(readFileSync(resolve(root,'evidence/s1-20261102/integracion506l/FUENTES-Y-HASHES.json'),'utf8')).buildSourceSha256;
const boundedSourceComparison=['development/server/src/RackClick.Server/InventoryConnections.cs','development/server/src/RackClick.Server/InventoryDevices.cs','development/server/src/RackClick.Server/InventoryFamilyLMounting.cs','development/server/src/RackClick.Domain/FamilyLRules.cs','development/server/tests/RackClick.Quality.Tests/FamilyLRulesTests.cs'].map(path=>({path,currentSha256:pin(path).sha256,historicalSha256:historicSources[path]??null,equal:pin(path).sha256===historicSources[path]}));
const head=execFileSync('git',['rev-parse','HEAD'],{cwd:repo,encoding:'utf8'}).trim();
const counts={types:types.length,rc9Types:baselineTypes.length,extensions:later.length,presets:base.presets.length,groups:base.counts.groups,presetPorts:base.counts.presetPorts,typePairRows:typePairs.length,genericConnectorAllowed:113,hardwareConnectorAllowed:25,endpointStates:27,endpointPairRows:729,genericComposedAllowed:102,hardwareComposedAllowed:32,dcSystemRoleRows:dcSystemPairs.length,descriptorValues:52,descriptorRows:descriptorRows.length,templateRows:templateRows.length,templateAccepted:templateRows.filter(p=>p.accepted).length,poeEligibilityRows:poeRows.length,metadataTrustControls:trustChecks.length,baselineManifestEntries:baselineManifest.length};
const matrix={schemaVersion:1,date:'2026-11-30',checkpoint:'I-03.02',step:59,status:'prepared_for_independent_review',tree:{root:repo,head,dirty:true},
 definitionAuthority:'Current pinned local product source; no physical compatibility standard inferred',
 evidenceKinds:{typeAndEndpointPairs:'definition analysis in JS of pinned C# rules; not CLR enumeration',frontendControls:'actual JS/TS product predicates executed in Node',clr:'21 existing xUnit cases on pinned prebuilt DLL; see CLR-PINS.json/TRX; not all pair rows',historical:'verified file hashes, no historical runtime replay'},counts,
 baseline:{path:'docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json',sha256:pin('docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json').sha256,immutable:true,reference:base.reference},
 portTypes:types.map(type=>({type,family:family(type),origin:baselineTypes.includes(type)?'RC9':'later_extension',genericLegacyBroad:baselineTypes.includes(type),genericRoles:['power','power_dc'].includes(type)?roles:['unspecified'],privateTemplateRoles:type==='power'?roles:['unspecified'],genericFaces:faces,hardwareFaces:'fixed by published model group; changes rejected',poeAllowed:family(type)==='rj45',physicalDescriptorValues:descriptors[type]||[],metadata:combined[type]})),
 typePairScope:'529 directed raw type pairs, connector policy only. hardwareBound=true if EITHER owning device has a profile key; rj45_poe family normalizes to rj45.',typePairs,
 endpointPairScope:'729 directed states: non-power unspecified only; AC/DC all3 declared roles. DC declared system=dc on both. All other endpoint predicates assumed satisfied. false means connection_incompatible; true is policy permission, never physical certification.',endpointPairs,
 dcSystemPairScope:'225 declared-system/role observations; unknown is metadata-invalid in Pair.PowerSystem(422), null defaults to dc there. Direct FamilyL.PowerPair(null) rejects409; these rows describe the direct definition, not the preceding metadata reader.',dcSystemPairs,
 templateRows,descriptorRows,poeEligibilityRows:poeRows,metadataTrustControls:trustChecks,
 presets:base.presets.map(preset=>({...preset,support:'generic RC9 preset creation definition',hardwareProfile:false,sourceStep:58,persistenceThisStep:false})),
 enumRejections:{portTypes:'Case-sensitive exact23; aliases qsfp-dd/qsfp_dd/qsfp56/sfp56-dd/osfp/idc110/IDC rejected422 port_type_invalid',statuses:'Anything outside free/reserved/disabled/faulty:422 port_status_invalid',faces:'Anything outside auto/front/rear:422 port_face_invalid',roles:'Anything outside unspecified/inlet/outlet:422 power_role_invalid',watts:'null or decimal0..90 inclusive; outside422 watts_invalid'},
 stateRules:statuses.map(status=>({status,documentable:true,newConnection:status==='disabled'||status==='faulty'?'409 port_blocked':status==='reserved'?'exact reserved ID set confirmation required409':'allowed subject to all other predicates',poeAutomaticallyDisabled:false,existingCableAutoDeleted:false})),
 otherRejections:[
 ['Pair','same UUID','422 same_port'],['Pair/Row','wrong systemhaus/customer or missing endpoint','404 not_found'],['Pair','either endpoint occupied outside excluded reconnect cable','409 port_occupied'],['ConfirmReserved','confirmation set missing, extra or non-exact','409 reserved_confirmation_required'],['connections.createBatch','duplicate endpoint IDs','422 duplicate_ids'],['connections.reconnect','keepPortId no longer belongs to cable','409 connection_endpoint_changed'],['UpdatePorts','device/group/type/IDs mismatch','422 port_scope_invalid'],['UpdatePorts','PoE request on non-RJ45 family','422 poe_not_supported'],['UpdatePorts','inlet/outlet on non-power type','422 power_role_invalid'],['UpdatePorts','change fixed hardware face/role or protected metadata','422 hardware_metadata_immutable'],['AddGroup/Device','manual request claims fixed hardware metadata','422 hardware_metadata_immutable / hardware_command_required']
 ].map(([symbol,condition,result])=>({symbol,condition,result,observation:'source inspection, not new HTTP execution'})),
 findings:[
 {id:'L59-01',severity:'limitation',title:'Legacy generic data remains broad',detail:'9 non-power RC9 raw types give81 directed data pairs through power+connector policy; hardwareBound restricts to matching normalized family. No new compatibility rule is proposed.'},
 {id:'L59-02',severity:'medium_limitation',title:'Private DC templates cannot store direction',detail:'Both frontend validTemplateDefinition and backend ValidateDefinition allow inlet/outlet only for raw power. power_dc unspecified is admitted as a template, then connection rejects until valid roles are assigned through ports.update. New Node observations207 expose the existing behavior; no repair or claim of adoption.'},
 {id:'L59-03',severity:'limitation',title:'Classification does not certify cable or supply',detail:'52 descriptors are presentation/classification; connector policy uses normalized type and power-system/roles, not voltage/current, AC circuit, pinout, wavelength/transceiver, speed or endpoint cord suitability. Same-family DC/signal descriptors alone do not add physical restrictions.'},
 {id:'L59-04',severity:'informative',title:'Exact validator symbol',detail:'No InventoryPhysicalValidation symbol found. Actual source is InventoryInversePhysicalValidation.cs: ValidateInversePhysicalAsync/ValidateGroupInversePhysicalAsync/ValidateInversePhysicalCore; Pair validates forward creation/reconnect.'}
 ],
 nextGaps:[
 {step:60,checkpoint:'I-03.03',required:'Persist and reload explicit UUID/device/group/family/gn; mixed-state PoE toggle keeps watts/cable; generic roles/faces vs fixed hardware rejections; exact negative scope and transaction rollback. Include DC template limitation without changing source.'},
 {step:61,checkpoint:'I-03.04',required:'Budget known/unknown/null/zero/decimal/exceeded; OFF, AC and DC exclusion; disabled/faulty eligible when ON; budgets advisory and multi-device summaries without supply certification.'},
 {step:62,checkpoint:'I-03.05',required:'Integrated front/rear from coherent49 snapshot: explicit/auto face, tooltip endpoint UUID and group when gn repeats, power roles and bound hardware fixed face, Click-Click/routing projection. No internal optical/passive/circuit inference.'},
 {step:63,checkpoint:'I-03.06',required:'Consolidated actual support/rejection table, evidence pins, independent review and acceptance limits; no metric/QA credit by author of59.'}
 ],
 limits:['No new build, PostgreSQL, HTTP, browser, service, installer, VM or D access by this task.','No product, SQL, dependency, adopted reference, ledger or shared document edited.','No exhaustive CLR pair enumeration: finite pair tables are definition analysis corroborated by21 existing CLR tests.','No physical medium/transceiver/continuity/routing/circuit/supply certification.','Catalogue fixed hardware has separate exact per-model binding, not a generic preset inferred to be real hardware.','No new acceptance by Wascar; no progress credit assigned here.']};
save('docs/I03-SOPORTE-RECHAZOS-Y-LIMITES.json',matrix);
save('evidence/s1-20261130/i03-02-soporte/CONTROLES-NODE.json',{date:'2026-11-30',nodeVersion:process.version,result:'PASS',counts,observations:{finiteCSharpDefinitionAnalysis:true,clrExecutedByThisScript:false,descriptorRuntimeRows:descriptorRows.length,templateRuntimeRows:templateRows.length,poeRuntimeRows:poeRows.length,trustControls:trustChecks,rc9ManifestEntriesVerified:baselineManifest.length},matrixSha256:pin('docs/I03-SOPORTE-RECHAZOS-Y-LIMITES.json').sha256,sourcePinsUnchanged:sourceNames.every((p,i)=>pin(p).sha256===sourcePins[i].sha256)});
save('evidence/s1-20261130/i03-02-soporte/REUTILIZACION.json',{date:'2026-11-30',baselineMatrix:pin('docs/MATRIZ-RC9-CONECTORES-CARAS-ROLES-I03.json'),step58Manifest:baselineManifest,historicalContexts:priorContexts,historicalFamilyReceipts,boundedSourceComparison,allListedEvidenceHashesMatched:true,noHistoricalRuntimeReexecuted:true});
console.log(JSON.stringify({result:'PASS',counts},null,2));

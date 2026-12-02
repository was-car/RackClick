// Isolated evidence probe for I-03.04; no application, browser, network or database.
import assert from 'node:assert/strict';
import {readFileSync,writeFileSync,existsSync} from 'node:fs';
import {createHash} from 'node:crypto';
import vm from 'node:vm';
import path from 'node:path';
import {pathToFileURL} from 'node:url';

const root=path.resolve(process.argv[2]),reference=path.resolve(process.argv[3]),output=path.resolve(process.argv[4]);
assert.ok(!existsSync(output),'new output required');
const sha=bytes=>createHash('sha256').update(bytes).digest('hex');
const sourcePins={
 'development/frontend/src/poe-budget.ts':'c077b04283b3d96213d3488eea4e55aa2e31d6b46b0868257db68fa84e4efa94',
 'development/frontend/tests/poe-budget.test.mjs':'9aa996f3c84d8ff6bf6f66f992e0dee70394a98b4381ad6a6719c18406f079a0',
 'development/frontend/src/PoeBudgetSummary.jsx':'a78b93082666ca533d517c6ee9778c8c9250eab501f1b6b88b61156b393fdc47',
 'development/catalog/rc9-catalog.json':'764aa2d016057bc8232f86d4b82a5ef7c156667e906460d1b6bdef51ffcfcd92'
};
for(const [file,pin] of Object.entries(sourcePins))assert.equal(sha(readFileSync(path.join(root,file))),pin,file);
const {poeBudget,poeEnabled}=await import(pathToFileURL(path.join(root,'development/frontend/src/poe-budget.ts')));
const referencePins={
 'adopted-source.jsx':'dda18f60915b0058a8d65329e04464599bb3b3d6e48532dc48efc213328fa7ad',
 'adopted.html':'63a60c4b52360211e1ae90b2e38541dc76bf372007219868e7c203af9223ea96'
};
const refs=[],ranges=[];
for(const [file,pin] of Object.entries(referencePins)){
 const bytes=readFileSync(path.join(reference,file));assert.equal(sha(bytes),pin,file);
 const text=bytes.toString('utf8'),start=text.indexOf('function irPoeEnabled('),end=text.indexOf('const IR_HOVER_WORDS',start);
 assert.ok(start>=0&&end>start);assert.equal(text.indexOf('function irPoeEnabled(',start+1),-1);
 const section=text.slice(start,end);
 ranges.push({file,startLine:text.slice(0,start).split('\n').length,endLine:text.slice(0,end).split('\n').length-1,sha256:sha(section)});
 refs.push(vm.runInNewContext(section+'\n;({irPoeEnabled,irPoeStats,irPoeSummary})',{}, {timeout:1000}));
}
const clean=value=>JSON.parse(JSON.stringify(value));
const p=(watts,extra={})=>({type:'rj45',poe:true,watts,...extra});
const s=(sum,unknown,eligible,budget,exceeded,incomplete)=>({sum,unknown,eligible,budget,exceeded,incomplete});
const cases=[
 ['empty-null',{},[],s(0,0,0,null,false,true)],
 ['empty-zero',{poeBudget:0},[],s(0,0,0,0,false,false)],
 ['known-zero',{poeBudget:0},[p(0)],s(0,0,1,0,false,false)],
 ['heterogeneous-at-limit',{poeBudget:90},[p(0),p(1.25),p(2.5),p(86.25)],s(90,0,4,90,false,false)],
 ['heterogeneous-excess',{poeBudget:7},[p(5),p(2.5)],s(7.5,0,2,7,true,false)],
 ['unknown-is-not-zero',{poeBudget:0},[p(null),p(0)],s(0,1,2,0,false,true)],
 ['known-positive-zero-budget',{poeBudget:0},[p(5)],s(5,0,1,0,true,false)],
 ['null-budget',{poeBudget:null},[p(5)],s(5,0,1,null,false,true)],
 ['mixed-poe-off-ac-disabled-faulty',{poeBudget:7.5},[p(null),p(0),p(9.5,{poe:false}),p(90,{type:'power'}),p(5,{status:'disabled'}),p(2.5,{status:'faulty'})],s(7.5,1,4,7.5,false,true)],
 ['legacy-defaults',{poeBudget:10},[{type:'rj45_poe',watts:2.5},{type:'rj45_poe',poe:null,watts:2.5},{type:'rj45',watts:90},{type:'rj45',poe:null,watts:90},{type:'rj45_poe',poe:false,watts:90}],s(5,0,2,10,false,false)],
 ['decimal-equality',{poeBudget:0.3},[p(0.1),p(0.2)],s(0.3,0,2,0.3,false,false)],
 ['represented-decimal-excess',{poeBudget:0.3},[p(0.1),p(0.20000000000000004)],s(0.30000000000000004,0,2,0.3,true,false)],
 ['watts-upper-input-boundary',{poeBudget:90},[p(90)],s(90,0,1,90,false,false)],
 ['budget-upper-server-boundary',{poeBudget:999999},[p(90)],s(90,0,1,999999,false,false)],
 ['above-watts-input-range-summary-is-not-validator',{poeBudget:90},[p(90.1)],s(90.1,0,1,90,true,false)],
 ['above-budget-input-range-summary-is-not-validator',{poeBudget:1000000},[p(90)],s(90,0,1,1000000,false,false)],
 ['scientific-equality',{poeBudget:3e-7},[p(1e-7),p(2e-7)],s(3e-7,0,2,3e-7,false,false)],
 ['rounded-display-still-exact-comparison-outside-input-range',{poeBudget:1e308},[p(1e308),p(5e-324)],s(1e308,0,2,1e308,true,false)],
 ['smallest-subnormal-equality',{poeBudget:1e-323},[p(5e-324),p(5e-324)],s(1e-323,0,2,1e-323,false,false)]
];
const rows=[];
for(const [id,device,ports,expected] of cases){
 const before=structuredClone({device,ports}),actual=poeBudget(device,ports);
 assert.deepEqual(actual,expected,id);assert.deepEqual({device,ports},before,id+' immutability');
 const legacy=refs.map(ref=>clean(ref.irPoeStats({ports})));assert.deepEqual(legacy[0],legacy[1],id+' JSX/HTML');
 assert.equal(actual.eligible,legacy[0].eligible,id+' eligibility');assert.equal(actual.unknown,legacy[0].unknown,id+' unknown');
 rows.push({id,device,ports,expected,actual,referenceStats:legacy[0],sameSumAsReference:actual.sum===legacy[0].sum,inputsUnchanged:true});
}
const rc9Types=['rj45','rj45_poe','sfp','sfp28','qsfp','mgmt','console','power','usb_a','usb_c'];
const currentTypes=[...rc9Types,'sfp56','qsfpdd','idc','ipc','fiber','sfpdd','cfp2','sas','dsl','telephony','isdn','expansion','power_dc'];
const eligibility=[];
for(const type of currentTypes)for(const status of ['free','reserved','disabled','faulty'])for(const mode of ['missing','null','false','true']){
 const port={type,status,watts:9.5};if(mode!=='missing')port.poe=mode==='null'?null:mode==='true';
 const expected=(type==='rj45'||type==='rj45_poe')&&(mode==='true'||type==='rj45_poe'&&mode!=='false');
 const before=structuredClone(port);assert.equal(poeEnabled(port),expected);
 for(const ref of refs)assert.equal(ref.irPoeEnabled(port),expected);
 assert.deepEqual(port,before);eligibility.push({type,status,poe:mode,expected,actual:poeEnabled(port),definedInRc9:rc9Types.includes(type)});
}
const invalid=[];
for(const [label,value] of [['missing',undefined],['null',null],['NaN',NaN],['Infinity',Infinity],['negative',-1],['numeric-string','0']]){
 const watts=poeBudget({poeBudget:90},[p(value)]);assert.deepEqual(watts,s(0,1,1,90,false,true));
 const budget=poeBudget({poeBudget:value},[p(0)]);assert.deepEqual(budget,s(0,0,1,null,false,true));
 invalid.push({input:label,wattsResult:watts,budgetResult:budget});
}
const catalog=JSON.parse(readFileSync(path.join(root,'development/catalog/rc9-catalog.json'),'utf8'));
const presetRows=[];
for(const lang of ['en','de','es']){
 assert.equal(catalog.languages[lang].presets.length,33,lang+' preset count');
 assert.equal(catalog.languages[lang].presets.flatMap(preset=>preset.portGroups.flatMap(g=>g.ports)).length,452,lang+' port count');
 for(const preset of catalog.languages[lang].presets){
  const ports=preset.portGroups.flatMap(g=>g.ports);assert.ok(ports.every(port=>port.watts===null));
  presetRows.push({language:lang,key:preset.key,ports:ports.length,knownWatts:0,allWattsNull:true});
 }
}
assert.equal(presetRows.length,99);assert.equal(presetRows.reduce((total,row)=>total+row.ports,0),1356);
const precision={jsonLiteral:'0.123456789012345678901',parsedNumber:JSON.parse('0.123456789012345678901'),limit:'Digits lost when JSON becomes Number cannot be reconstructed by decimal summation.'};
for(const [file,pin] of Object.entries(sourcePins))assert.equal(sha(readFileSync(path.join(root,file))),pin,file+' final');
for(const [file,pin] of Object.entries(referencePins))assert.equal(sha(readFileSync(path.join(reference,file))),pin,file+' final');
writeFileSync(output,JSON.stringify({deliveryDate:'2026-11-30',actualMeasuredUtc:new Date().toISOString(),nodeVersion:process.version,result:'PASS',sourcePins,referencePins,ranges,
 claims:{pureNodeOnly:true,browserExecuted:false,postgresqlExecuted:false,buildExecuted:false,installationExecuted:false,productModified:false,newDevelopmentTestFile:false},
 counts:{boundaryScenarios:rows.length,eligibility:eligibility.length,rc9Eligibility:eligibility.filter(row=>row.definedInRc9).length,modernAdditionalEligibility:eligibility.filter(row=>!row.definedInRc9).length,invalidScalars:invalid.length,presetRows:presetRows.length},rows,eligibility,invalid,presetRows,precision,inputsUnchanged:true},null,2)+'\n');
console.log(JSON.stringify({result:'PASS',boundaryScenarios:rows.length,eligibility:eligibility.length,invalidScalars:invalid.length,presetRows:presetRows.length,inputsUnchanged:true}));

import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';

// Read the actual exported data literal, without rewriting the translations or
// mounting React. Browser coverage has a separate Kestrel/PG fixture.
const sources=[
 ['words.ts','words'],['inventory-words.ts','inventoryWords'],
 ['mfa-words.ts','mfaWords'],['mfa-recovery-words.ts','mfaRecoveryWords'],
 ['mfa-account-words.ts','mfaAccountWords'],['AdminUsers.jsx','adminWords'],
 ['AdminUserPassword.jsx','passwordWords'],['AdminUserState.jsx','stateWords'],
 ['AdminUserSessions.jsx','sessionWords'],['catalog-favorites-words.ts','favoriteWords'],
 ['private-template-words.ts','privateTemplateWords'],['private-template-config-words.ts','configurationWords'],
 ['shared-template-words.ts','sharedTemplateWords'],['user-preferences-words.ts','userPreferenceWords'],
 ['user-port-colors-words.ts','userPortColorsWords'],['user-category-colors-words.ts','userCategoryColorsWords'],
];
export async function dictionary(file,name){
 if(file.endsWith('.ts'))return (await import(new URL('../src/'+file,import.meta.url)))[name];
 const text=await readFile(new URL('../src/'+file,import.meta.url),'utf8');
 const at=text.indexOf('export const '+name);assert.ok(at>=0);
 const start=text.indexOf('{',at);let depth=0,quote='';
 for(let i=start;i<text.length;i++){
  const c=text[i];if(quote){if(c==='\\')i++;else if(c===quote)quote='';continue;}
  if(c==='\''||c==='"'||c==='`'){quote=c;continue;}
  if(c==='{')depth++;else if(c==='}'&&--depth===0)return new Function('return ('+text.slice(start,i+1)+')')();
 }
 assert.fail('Missing closed dictionary '+name);
}
const loaded={};
const leaves=(value,prefix='')=>Object.fromEntries(Object.entries(value).flatMap(([key,v])=>v&&typeof v==='object'?Object.entries(leaves(v,prefix+key+'.')):[[prefix+key,v]]));
for(const [file,name] of sources){
 const value=await dictionary(file,name);loaded[name]=value;
 test(`${name}: matching nonempty EN/DE/ES messages and interpolation keys`,()=>{
  const english=leaves(value.en),keys=Object.keys(english).sort();assert.ok(keys.length>4);
  for(const lang of ['en','de','es']){
   const translations=leaves(value[lang]);assert.deepEqual(Object.keys(translations).sort(),keys);
   for(const key of keys){
    assert.equal(typeof translations[key],'string',lang+':'+key);assert.ok(translations[key].trim(),lang+':'+key);
    assert.equal(translations[key].includes('\uFFFD'),false,lang+':'+key);
    const slots=s=>[...s.matchAll(/\{([A-Za-z][A-Za-z0-9]*)\}/g)].map(x=>x[1]).sort();
    assert.deepEqual(slots(translations[key]),slots(english[key]),lang+':'+key);
   }
  }
 });
}
test('MFA setup, verification and recovery have distinct usable controls in all three languages',()=>{
 for(const lang of ['en','de','es']){
  const m=loaded.mfaWords[lang],r=loaded.mfaRecoveryWords[lang];
  for(const key of ['enrollTitle','verifyTitle','start','confirm','verify','code','qr','cancel','expired','uncertain'])assert.ok(m[key].trim());
  for(const key of ['recover','back','code','submit','format'])assert.ok(r[key].trim());
  assert.notEqual(m.confirm,m.verify);assert.notEqual(r.code,m.code);assert.notEqual(r.submit,m.verify);
 }
});
test('local recovery messages remain specific to each operation rather than substituting a generic success',()=>{
 for(const name of ['adminWords','passwordWords','stateWords','sessionWords','favoriteWords','privateTemplateWords','sharedTemplateWords','userPreferenceWords','userPortColorsWords','userCategoryColorsWords']){
  for(const lang of ['en','de','es']){
   const w=loaded[name][lang];assert.ok(w.pending, name+':pending');
   assert.ok(w.password||w.loginPassword,name+':password');
  }
 }
 for(const lang of ['en','de','es'])assert.ok(loaded.inventoryWords[lang].expired);
});
test('the thirteen-entry operator catalog pins current labels and keeps unavailable installations explicit',async()=>{
 const data=JSON.parse(await readFile(new URL('../../../docs/QA-F11-REAUTENTICACION-EN-DE-ES.json',import.meta.url),'utf8'));
 assert.equal(data.availability,'planned');assert.equal(data.installedCandidate,null);
 assert.deepEqual(data.entries.map(e=>e.id),['base','inventory','users','password','state','sessions','favorites','private','configuration','shared','preferences','port-colors','category-colors']);
 for(const entry of data.entries){
  assert.equal(entry.availability,'planned');assert.ok(entry.routeEs.trim());
  for(const lang of ['en','de','es']){
   const w=loaded[entry.messageCatalog][lang],auth=loaded[entry.authenticationMessageCatalog][lang],labels=entry.locales[lang];assert.equal(labels.password,auth[entry.passwordKey]);
   assert.equal(labels.signIn,auth[entry.signInKey]);
   for(const [key,label] of Object.entries(labels.actions))assert.equal(label,w[key]);
  }
 }
 const create=data.entries.find(e=>e.id==='users');assert.equal(create.authenticationMessageCatalog,'words');
 for(const lang of ['en','de','es']){assert.equal(create.locales[lang].password,loaded.words[lang].password);assert.notEqual(create.locales[lang].password,loaded.adminWords[lang].password);}
 const guide=await readFile(new URL('../../../docs/QA-F11-REAUTENTICACION-EN-DE-ES.md',import.meta.url),'utf8');
 assert.ok(guide.includes('Consultar o cancelar la original'));assert.ok(guide.includes('Reintentar queda deshabilitado'));
 assert.ok(data.entries.find(e=>e.id==='configuration').routeEs.includes('encima del editor'));
});

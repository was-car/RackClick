import test from 'node:test';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';

// Execute the actual parent cancellation callback with explicit React/ref seams.
// Native close delivery is covered separately by the Edge/PG scenario.
const source=await readFile(new URL('../src/ServerApp.jsx',import.meta.url),'utf8');
const start=source.indexOf(' function cancelMfa('),end=source.indexOf('\n }',start)+3;
assert.ok(start>=0&&end>start);const body=source.slice(start,end);
function harness(current){
 const calls=[],mfaPendingRef={current},returnToPassword={current:false};
 const env={mfaPendingRef,returnToPassword,setMfaPending:value=>calls.push(['visible',value]),api:{cancelAuthentication:()=>calls.push(['cancel'])},forget:()=>calls.push(['forget']),setError:value=>calls.push(['error',value]),ApiError:class extends Error{constructor(status,code){super(code);this.code=code;}}};
 const fn=new Function('env','const {'+Object.keys(env).join(',')+'}=env;'+body+';return cancelMfa;')(env);
 return{invoke:fn,calls,mfaPendingRef,returnToPassword};
}
test('a late native close from an older dialog cannot cancel a newer challenge',()=>{
 const old={reject(){assert.fail('Old challenge already handled');}},next={reject(){assert.fail('New challenge must remain');}};
 const h=harness(next);h.invoke(old);assert.equal(h.mfaPendingRef.current,next);assert.equal(h.returnToPassword.current,false);assert.deepEqual(h.calls,[]);
});
test('a close delivered after successful completion cannot clear the authenticated application',()=>{
 const h=harness(null);h.invoke({reject(){assert.fail('Completed challenge must not be rejected');}});assert.deepEqual(h.calls,[]);
});
test('cancelling the current dialog rejects only its challenge and returns to an unauthenticated view',()=>{
 let rejected;const current={reject:error=>{rejected=error;}};const h=harness(current);h.invoke(current);
 assert.equal(h.mfaPendingRef.current,null);assert.equal(h.returnToPassword.current,true);assert.equal(rejected.code,'mfa_cancelled');assert.ok(h.calls.some(x=>x[0]==='cancel'));assert.ok(h.calls.some(x=>x[0]==='forget'));
});

function nameEffect(opener){
 const at=source.indexOf('useEffect(() => { scope.live=true;'),end=source.indexOf('}, [scope]);',at);assert.ok(at>=0&&end>at);
 const effect=source.slice(at+'useEffect(() => {'.length,end),calls=[];
 const element={showModal(){},close(){calls.push('old-close');}},dialog={current:element};
 const env={scope:{live:false},draft:{},dialog,input:{current:{focus(){}}}};
 for(const name of effect.match(/\bset[A-Z]\w*/g)||[])env[name]=()=>{};
 const previous=globalThis.document;globalThis.document={activeElement:opener};
 let cleanup;try{cleanup=new Function('env','const {'+Object.keys(env).join(',')+'}=env;return(()=>{'+effect+'})();')(env);}finally{globalThis.document=previous;}
 return{calls,dialog,cleanup};
}
test('name-dialog cleanup closes its captured element after React detaches the ref and restores the connected opener',()=>{
 let focused=0;const h=nameEffect({isConnected:true,focus(){focused++;}});h.dialog.current=null;h.cleanup();assert.deepEqual(h.calls,['old-close']);assert.equal(focused,1);
});
test('name-dialog cleanup cannot close a replacement element through the reused ref',()=>{
 const h=nameEffect(null);h.dialog.current={close(){assert.fail('Replacement dialog must remain open');}};h.cleanup();assert.deepEqual(h.calls,['old-close']);
});
test('a removed name-dialog opener is not focused after leaving its view',()=>{
 const h=nameEffect({isConnected:false,focus(){assert.fail('Detached opener');}});h.dialog.current=null;h.cleanup();assert.deepEqual(h.calls,['old-close']);
});

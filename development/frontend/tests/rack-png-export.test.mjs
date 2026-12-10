import test from 'node:test';
import assert from 'node:assert/strict';
import { rackPngDimensions, captureReceiptFlow } from '../src/RackPngExport.ts';

test('three official modes use fixed scale, retain the whole rectangle and bound both axes and area', () => {
  for (const [mode,scale] of [['standard',3],['hd',4],['transparent',4]]) {
    assert.deepEqual(rackPngDimensions(640.5,120.1,mode),{width:641*scale,height:121*scale,scale,transparent:mode==='transparent'});
  }
  for (const args of [[0,100,'standard'],[500,Infinity,'hd'],[700,500,'external'],[200,50000,'hd'],[6000,6000,'standard']]) {
    assert.throws(()=>rackPngDimensions(...args));
  }
});

function calls(options={}) {
  const trace=[], blob=new Blob(['synthetic'],{type:'image/png'});
  const earlier={result:{operationId:'id',report:{sha256:'sha'}}}, api={
    check:()=>{if(options.staleAfterRaster&&trace.includes('render')) throw Error('different context')},
    send:async()=>{trace.push('send');return earlier},
    recover:async()=>{
      trace.push('recover');
      if(options.denied)throw Error('forbidden');
      if(options.finalMissing&&trace.includes('render')||options.missing&&!trace.includes('render'))return null;
      if(options.changed&&trace.includes('render'))return {result:{operationId:'id',report:{sha256:'another receipt'}}};
      return earlier;
    },
    revision:async()=>{trace.push('revision');return options.revision??10},
    render:async()=>{trace.push('render');return {blob,width:20,height:30}},
  };
  return {trace,go:()=>captureReceiptFlow(api,10,options.retry===true)};
}

test('release requires a confirmed initial receipt, live revision and a fresh authorised status after rendering',async()=>{
  const c=calls();assert.equal((await c.go()).blob.type,'image/png');
  assert.deepEqual(c.trace,['send','render','revision','recover']);
});
test('an uncertain retry asks for its own receipt before repeating the original request',async()=>{
  for(const missing of [true,false]){
    const c=calls({retry:true,missing});await c.go();
    assert.deepEqual(c.trace,missing?['recover','send','render','revision','recover']:['recover','render','revision','recover']);
  }
});
test('navigation, a newer revision or revoked access cannot release pixels',async()=>{
  for(const opt of [{staleAfterRaster:true},{revision:11},{denied:true},{finalMissing:true},{changed:true}]){
    const c=calls(opt);await assert.rejects(c.go());
  }
});

import test from 'node:test';
import assert from 'node:assert/strict';
import {graphicSummary} from '../src/graphic-report.ts';

test('a rack counts each cable once, both endpoint directions and only the documented PoE power',()=>{
  const devices=[{id:'one',rackId:'r1'},{id:'two',rackId:'r2'},{id:'room',rackId:null}];
  const ports=[
    {id:'a',deviceId:'one',status:'free',poe:true,watts:null},
    {id:'b',deviceId:'one',status:'reserved',poe:true,watts:3.75},
    {id:'e',deviceId:'one',status:'free',poe:false,watts:null},
    {id:'f',deviceId:'one',status:'free',poe:false,watts:null},
    {id:'c',deviceId:'two',status:'faulty',poe:false,watts:null},
    {id:'c2',deviceId:'two',status:'free',poe:false,watts:null},
    {id:'d',deviceId:'room',status:'free',poe:true,watts:8},
    {id:'d2',deviceId:'room',status:'free',poe:false,watts:null}
  ];
  const cable=(fromPortId,toPortId,color,patch)=>({fromPortId,toPortId,color,patch});
  const connections=[cable('a','b','#15aa77','tested'),cable('c','e','#15aa77','tested'),cable('f','d',null,'planned'),cable('c2','d2',null,'none')];
  const snapshot={devices,ports,connections},rack=graphicSummary(snapshot,'r1'),client=graphicSummary(snapshot,null);
  assert.equal(rack.cables.length,3);assert.equal(rack.devices.length,1);assert.deepEqual([...rack.states],[['free',3],['reserved',1]]);
  assert.deepEqual(rack.legend,[{color:'#15aa77',patch:'tested',count:2},{color:'',patch:'planned',count:1}]);
  assert.equal(rack.poe,2);assert.equal(rack.watts,3.75);assert.equal(rack.unknownWatts,1);
  assert.equal(client.cables.length,4);assert.equal(client.poe,3);assert.equal(client.watts,11.75);
});

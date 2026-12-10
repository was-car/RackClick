import {qrcodegen} from './vendor/qrcodegen.mjs';

const uuid = '[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}';
const route = new RegExp('^#rack/('+uuid+')/('+uuid+')$','i');
const emptyId = '00000000-0000-0000-0000-000000000000';

export function readRackLink(hash: string) {
  const match=route.exec(hash);
  if (!match || match[1]===emptyId || match[2]===emptyId) return null;
  return {customerId:match[1].toLowerCase(),rackId:match[2].toLowerCase()};
}

export function makeRackAddress(origin:string,customerId:string,rackId:string) {
  const base=new URL(origin);
  const loopback=['localhost','127.0.0.1','[::1]'].includes(base.hostname);
  const target=readRackLink('#rack/'+customerId+'/'+rackId);
  if (!target || base.origin!==origin || !(base.protocol==='https:' || base.protocol==='http:' && loopback))
    throw new Error('rack_link_invalid');
  base.hash='rack/'+target.customerId+'/'+target.rackId;
  return base.href;
}

export function rackQrModules(origin:string,customerId:string,rackId:string):boolean[][] {
  const qr=qrcodegen.QrCode.encodeText(makeRackAddress(origin,customerId,rackId),qrcodegen.QrCode.Ecc.MEDIUM);
  return Array.from({length:qr.size},(_,y)=>Array.from({length:qr.size},(_,x)=>qr.getModule(x,y)));
}

export function rackQrPng(origin:string,customerId:string,rackId:string):Promise<Blob> {
  const modules=rackQrModules(origin,customerId,rackId);
  const margin=4,scale=10;
  const canvas=document.createElement('canvas');
  canvas.width=canvas.height=(modules.length+2*margin)*scale;
  const context=canvas.getContext('2d');
  if (!context) throw new Error('rack_qr_unavailable');
  context.fillStyle='#fff'; context.fillRect(0,0,canvas.width,canvas.height);
  context.fillStyle='#000';
  modules.forEach((row,y)=>row.forEach((dark,x)=>{
    if (dark) context.fillRect((x+margin)*scale,(y+margin)*scale,scale,scale);
  }));
  return new Promise((resolve,reject)=>canvas.toBlob(blob=>blob ? resolve(blob) : reject(new Error('rack_qr_unavailable')),'image/png'));
}

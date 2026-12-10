import {ApiError, type RackClickApi} from './api.ts';
import {loadDocumentProfile} from './customer-document-profile.ts';
import {recoverPrintable,sendPrintable,type PrintableRequest} from './inventory-print-reports.ts';

export type RackPngMode = 'standard'|'hd'|'transparent';
type Pixels = {blob:Blob;width:number;height:number};
type Receipt = {result:{operationId:string;report:{sha256:string}}};
type Capture = {
  api:RackClickApi; operation:PrintableRequest; surface:HTMLElement; variant:RackPngMode;
  assertCurrent:()=>void; signal?:AbortSignal; retry?:boolean;
};

export function rackPngDimensions(cssWidth:number,cssHeight:number,mode:RackPngMode) {
  if (!['standard','hd','transparent'].includes(mode)) throw new ApiError(422,'png_mode_invalid');
  const scale=mode==='standard'?3:4;
  const width=Math.ceil(cssWidth)*scale, height=Math.ceil(cssHeight)*scale;
  if (![width,height].every(x=>Number.isSafeInteger(x)&&x>0&&x<=16384) || width*height>32_000_000)
    throw new ApiError(422,'png_too_large');
  return {width,height,scale,transparent:mode==='transparent'};
}

export async function captureRackPng(surface:HTMLElement,variant:RackPngMode,assertCurrent:()=>void):Promise<Pixels> {
  assertCurrent();
  if (!surface?.isConnected) throw new ApiError(409,'png_view_changed');
  const {default:html2canvas}=await import('../rc9-reference/RackClick-v0.9.0-rc9-Adoptada-2026-09-28/vendor/html2canvas.min.js');
  await document.fonts.ready;
  assertCurrent();
  const rect=surface.getBoundingClientRect();
  const cssWidth=Math.ceil(Math.max(rect.width,surface.scrollWidth)), cssHeight=Math.ceil(Math.max(rect.height,surface.scrollHeight));
  const {width,height,scale,transparent}=rackPngDimensions(cssWidth,cssHeight,variant);
  let background='#ffffff';
  for(let parent:HTMLElement|null=surface;parent;parent=parent.parentElement) {
    const color=getComputedStyle(parent).backgroundColor;
    if(color!=='transparent' && color!=='rgba(0, 0, 0, 0)'){background=color;break;}
  }
  const canvas=await html2canvas(surface,{scale,width:cssWidth,height:cssHeight,logging:false,allowTaint:false,useCORS:false,
    backgroundColor:transparent?null:background,
    onclone:(_doc:Document,clone:HTMLElement)=>{
      // The clone's viewport may omit the scrollbar. Preserve the measured layout,
      // including its right edge, even when the real rack is wider than its scroller.
      clone.style.setProperty('box-sizing','border-box','important');
      clone.style.setProperty('width',rect.width+'px','important');
      const scroller=clone.closest<HTMLElement>('.ir-rack-scroll');
      if(scroller){scroller.style.setProperty('overflow','visible','important');scroller.scrollLeft=0;}
      if(transparent) clone.style.setProperty('background','transparent','important');
    }});
  try {
    assertCurrent();
    if(!surface.isConnected || canvas.width!==width || canvas.height!==height)
      throw new ApiError(409,'png_view_changed');
    const blob=await new Promise<Blob>((resolve,reject)=>canvas.toBlob((value:Blob|null)=>{
      if(value?.type==='image/png'&&value.size)resolve(value);else reject(new ApiError(422,'png_unavailable'));
    },'image/png'));
    assertCurrent();
    return {blob,width,height};
  } finally { canvas.width=0; canvas.height=0; }
}

export async function captureReceiptFlow(actions:{
  check:()=>void; send:()=>Promise<Receipt>; recover:()=>Promise<Receipt|null>;
  revision:()=>Promise<number>; render:()=>Promise<Pixels>
},expectedRevision:number,retry:boolean) {
  actions.check();
  let first=retry?await actions.recover():null;
  actions.check();
  if(!first) first=await actions.send();
  actions.check();
  const pixels=await actions.render();
  actions.check();
  if(await actions.revision()!==expectedRevision)throw new ApiError(412,'revision_conflict');
  actions.check();
  const current=await actions.recover();
  actions.check();
  if(!current || current.result.operationId!==first.result.operationId || current.result.report.sha256!==first.result.report.sha256)
    throw new ApiError(409,'png_receipt_changed');
  return pixels;
}

// The server attests the source rack and revision via its printable receipt.
// The PNG itself is rasterised locally and has no server receipt for its bytes.
export function captureAuthorizedRackPng({api,operation,surface,variant,assertCurrent,signal,retry=false}:Capture) {
  return captureReceiptFlow({
    check:assertCurrent,
    send:()=>sendPrintable(api,operation,signal),
    recover:()=>recoverPrintable(api,operation,signal),
    revision:async()=>(await loadDocumentProfile(api,operation.customerId,signal)).revision,
    render:()=>captureRackPng(surface,variant,assertCurrent)
  },operation.revision,retry);
}

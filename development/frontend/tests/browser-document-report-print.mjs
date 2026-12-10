import assert from 'node:assert/strict';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {writeFile} from 'node:fs/promises';
import {runScenario} from './browser-quince-support.mjs';

await runScenario(async ({first, fixture, out, shot, checks}) => {
  for (const kind of ['client','rack','rackLabels']) {
    const report = path.resolve(out, kind + '.html');
    await first.send('Page.navigate', {url:pathToFileURL(report).href});
    await first.wait('document.readyState==="complete" && document.body.dataset.reportKind===' + JSON.stringify(kind), kind);
    await first.send('Emulation.setEmulatedMedia',{media:'print'});
    const printed = await first.evaluate(`(async () => {
      const imgs = [...document.images];
      await Promise.all(imgs.map(img => img.decode()));
      return {text:document.body.innerText, imgs:imgs.map(i => [i.naturalWidth,i.naturalHeight]),
        lang:document.documentElement.lang};
    })()`);
    assert.ok(printed.text.includes(fixture.technician),kind+' technician');
    assert.deepEqual(printed.imgs,kind==='client'?[[64,32]]:[],kind+' logo');
    assert.equal(printed.lang,'es');
    await shot(first, kind+'-print.png');
    const {data} = await first.send('Page.printToPDF',{printBackground:true,preferCSSPageSize:true});
    const pdf = Buffer.from(data,'base64');
    assert.equal(pdf.subarray(0,5).toString(),'%PDF-');
    await writeFile(path.join(out,kind+'.pdf'),pdf);
    checks.push(kind+' real generated HTML in print media, document technician, expected images and browser PDF');
  }
});

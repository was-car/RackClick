import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {infrastructure, runScenario, snapshot, submit} from './browser-quince-support.mjs';

await runScenario(async ({first: tab, fixture, out, info, shot, checks}) => {
  const rack = '[data-rack-id="' + fixture.rackA + '"]';
  const card = rack + ' .rc-rack-open';
  const edit = rack + ' .rc-inline-buttons button';
  const settings = '.rc-settings select';
  const widths = [1440, 390];
  const geometry = () => tab.evaluate(`(() => {
    const root = document.documentElement;
    return {viewport:innerWidth, page:root.scrollWidth, client:root.clientWidth,
      background:getComputedStyle(document.body).backgroundColor};
  })()`);
  const checkWidth = (page, surface) => {
    assert.ok(page.page <= page.client + 1, surface + ' overflows: ' + JSON.stringify(page));
    assert.ok(page.client >= page.viewport - 20);
  };
  const home = () => tab.wait('document.querySelectorAll("[data-customer-id]").length === 3 && document.querySelector(".rc-settings select")?.disabled === false','home/preferences');
  const reload = async () => {
    await tab.send('Page.reload', {ignoreCache:true});
    await home();
  };
  await home();
  await infrastructure(tab);
  await tab.click(edit);
  await tab.wait('!!document.querySelector("dialog[open] [name=name]")','rack name field');
  await tab.field('dialog[open] [name=name]',fixture.rackName);
  await submit(tab);
  await tab.wait('!document.querySelector("dialog[open]") && document.querySelector('+
    JSON.stringify(card + ' h2')+')?.textContent === '+JSON.stringify(fixture.rackName),'committed literal rack name');
  assert.equal((await snapshot(tab)).racks.find(row=>row.id === fixture.rackA).name, fixture.rackName);
  await reload();
  const matrix = [];
  for (const language of ['es','de','en']) {
    for (const theme of ['dark','light']) {
      if (await tab.evaluate('document.documentElement.lang') !== language) {
        await tab.field(settings,language);
        await tab.wait('document.documentElement.lang === '+JSON.stringify(language)+' && document.querySelector(".rc-settings select")?.disabled === false','saved language');
      }
      if (await tab.evaluate('document.documentElement.dataset.rcTheme') !== theme) {
        await tab.click('.rc-settings button');
        await tab.wait('document.documentElement.dataset.rcTheme === '+JSON.stringify(theme)+' && document.querySelector(".rc-settings select")?.disabled === false','saved theme');
      }
      for (const width of widths) {
        await tab.send('Emulation.setDeviceMetricsOverride',{width,height:width===390?844:920,deviceScaleFactor:1,mobile:false});
        await home();
        await tab.wait('document.documentElement.lang === '+JSON.stringify(language)+' && document.documentElement.dataset.rcTheme === '+JSON.stringify(theme),'persisted settings after reload');
        const cards = await tab.evaluate('[...document.querySelectorAll("[data-customer-id]")].map(e=>({id:e.dataset.customerId,name:e.querySelector("h2").textContent}))');
        assert.deepEqual(cards, fixture.expectedOrder);
        const sizes = {home: await geometry()};
        checkWidth(sizes.home,'home '+language+' '+width);
        const heading = await tab.evaluate('document.querySelector(".ir-clients-home h1").textContent.trim()');
        assert.equal(heading, {es:'Clientes',de:'Kunden',en:'Clients'}[language]);
        await infrastructure(tab);
        await tab.wait('!!document.querySelector('+JSON.stringify(card)+')','rack card');
        assert.equal(await tab.evaluate('document.querySelector('+JSON.stringify(card+' h2')+').textContent'),fixture.rackName);
        sizes.racks = await geometry();
        checkWidth(sizes.racks,'rack list '+language+' '+width);
        await tab.evaluate('document.querySelector('+JSON.stringify(card)+').scrollIntoView({block:"center"})');
        const title = await tab.evaluate(`(() => {const e=document.querySelector(${JSON.stringify(card+' h2')}), r=e.getBoundingClientRect();
          return {width:e.clientWidth,scroll:e.scrollWidth,left:r.left,right:r.right};})()`);
        assert.ok(title.width > 0 && title.scroll <= title.width+1 && title.left>=-1 && title.right<=width, 'Literal rack title overflows '+JSON.stringify(title));
        if (width===390 && theme==='light' && language==='de') await shot(tab,'racks-de-390-light.png');
        await tab.click(card);
        await tab.wait('document.querySelectorAll("#rack-detail-export [data-devid]").length === 2','devices in rack');
        const deviceIds = await tab.evaluate('[...document.querySelectorAll("#rack-detail-export [data-devid]")].map(e=>e.dataset.devid)');
        assert.deepEqual(deviceIds, [fixture.a, fixture.b]);
        sizes.rack = await geometry();
        checkWidth(sizes.rack,'rack view '+language+' '+width);
        if (width === 390) await tab.click('.ir-mobile-nav');
        const nav = await tab.evaluate(`(() => {const nav=document.querySelector('.ir-nav'), item=nav.querySelector('.ir-racks button.active');
          return {width:nav.clientWidth,scroll:nav.scrollWidth,active:item?.textContent.trim()};})()`);
        assert.equal(nav.active, fixture.rackName);
        assert.ok(nav.width > 0 && nav.scroll <= nav.width + 1, 'Rack navigation overflows '+JSON.stringify(nav));
        if (width === 390) await tab.click('.ir-mobile-nav');
        if (width===1440 && theme==='dark' && language==='es') {
          await tab.evaluate('document.querySelector("#rack-detail-export").scrollIntoView({block:"center"})');
          await shot(tab,'rack-es-desktop-dark.png');
        }
        matrix.push({language,theme,width,heading,sizes,title,navWidth:nav.width,navScroll:nav.scroll,customerOrderMatchesDatabase:true,
          rackNameExactAfterReload:true,physicalDeviceOrderBySortOrder:true});
        await writeFile(path.join(out,'partial.private.json'),JSON.stringify(matrix,null,2));
        await reload();
      }
    }
  }
  assert.equal(new Set(matrix.map(row=>row.language+' '+row.theme+' '+row.width)).size,12);
  const backgrounds = new Map(matrix.map(row=>[row.theme,row.sizes.home.background]));
  assert.notEqual(backgrounds.get('light'), backgrounds.get('dark'));
  for (const row of matrix) for (const size of Object.values(row.sizes))
    assert.equal(size.background, backgrounds.get(row.theme));
  await writeFile(path.join(out,'layout.json'),JSON.stringify({browser:info.Browser,matrix},null,2)+'\n');
  checks.push('12 combinations, home / rack list / physical rack; persisted name, customer ordering and device order');
});

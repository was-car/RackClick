import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {infrastructure, runScenario} from './browser-quince-support.mjs';

const translations = {
  es: ['Editar grupos de puertos', 'Buscar', 'Sí', 'No'],
  de: ['Portgruppen bearbeiten', 'Suchen', 'Ja', 'Nein'],
  en: ['Edit port groups', 'Search', 'Yes', 'No']
};
await runScenario(async ({first, fixture, out, checks, shot}) => {
  const rows = [];
  for (const [lang, [editGroups, search, yes, no]] of Object.entries(translations)) {
    await first.wait("document.querySelector('.rc-settings select')?.disabled === false", 'language ready');
    await first.field('.rc-settings select', lang);
    await first.wait(`document.documentElement.lang === "${lang}" && !document.querySelector('.rc-settings select').disabled`, 'language saved');
    await infrastructure(first);
    await first.click(`[data-rack-id="${fixture.rackA}"] .rc-rack-open`);
    const button = `[data-edit-groups="${fixture.a}"]`;
    const port = `[data-vport="${fixture.pa}"]`;
    await first.wait(`!!document.querySelector('${button}') && !!document.querySelector('${port}')`, 'rack controls');
    const actual = await first.evaluate(`(() => {
      const field = document.querySelector('.rc-inventory-toolbar input');
      return {groups: document.querySelector('${button}').textContent.trim(), name:field.getAttribute('aria-label'), hint:field.placeholder};
    })()`);
    await first.evaluate(`document.querySelector('${port}').dispatchEvent(new MouseEvent('contextmenu', {bubbles:true, cancelable:true}))`);
    await first.wait("!!document.querySelector('dialog[open] option[value=poe]')", 'port editor');
    const field = 'dialog[open] select:has(option[value=poe])';
    await first.field(field, 'poe');
    actual.poe = await first.evaluate("Array.from(document.querySelector('dialog[open] select:has(option[value=true])').options, o => [o.value, o.textContent])");
    const wanted = {groups:editGroups + ' · ' + fixture.literalName, name:search, hint:search, poe:[['true',yes],['false',no]]};
    rows.push({lang, actual, wanted});
    if(lang === 'es') await shot(first, 'puerto-es.png');
    await first.evaluate("document.querySelector('dialog[open] button[type=button]:last-of-type')?.blur()");
    await first.send('Input.dispatchKeyEvent', {type:'keyDown', key:'Escape', code:'Escape', windowsVirtualKeyCode:27});
    await first.send('Input.dispatchKeyEvent', {type:'keyUp', key:'Escape', code:'Escape', windowsVirtualKeyCode:27});
    await first.wait("!document.querySelector('dialog[open]')", 'port editor dismissed');
    await first.click('.ir-all-clients');
  }
  await writeFile(path.join(out,'rotulos.json'), JSON.stringify(rows,null,2)+'\n');
  for(const row of rows) assert.deepEqual(row.actual,row.wanted,row.lang);
  checks.push('Group name, search label and hint, PoE machine values and display labels in ES/DE/EN');
});

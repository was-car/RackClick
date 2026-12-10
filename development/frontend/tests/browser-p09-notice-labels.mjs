import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {infrastructure, runScenario} from './browser-quince-support.mjs';

const expected = {
  es: ['Conexiones · Importar cables desde CSV', 'Cliente · Importar inventario del cliente', 'Inventario · Compensar cambio de inventario'],
  de: ['Verbindungen · Kabel aus CSV importieren', 'Kunde · Kundeninventar importieren', 'Inventar · Bestandsänderung ausgleichen'],
  en: ['Connections · Import cables from CSV', 'Customer · Import customer inventory', 'Inventory · Compensate inventory change']
};

await runScenario(async ({first, out, checks, shot}) => {
  for (const [language, labels] of Object.entries(expected)) {
    await first.wait("document.querySelector('.rc-settings select')?.disabled === false", 'language ready');
    await first.field('.rc-settings select', language);
    await first.wait(`document.documentElement.lang === "${language}" && !document.querySelector('.rc-settings select').disabled`, 'language saved');
    await infrastructure(first);
    await first.wait("!!document.querySelector('[data-client-change-channel]')", 'customer notice channel');
    // Let the test parent append three historical fixtures after this view has a cursor.
    await writeFile(path.join(out, 'ready-' + language), '');
    await first.wait("document.querySelectorAll('[data-client-change]').length === 3", 'three new notices');
    const headings = await first.evaluate("[...document.querySelectorAll('[data-client-change] > p:first-child')].map(e => e.textContent.trim())");
    assert.deepEqual(headings, labels.map(label => 'move-second · ' + label));
    if (language === 'es') {
      await first.evaluate("document.querySelector('[data-client-change-notice]').scrollIntoView({block:'center'})");
      await shot(first, 'avisos-es.png');
    }
    checks.push(language + ': ' + labels.join(' / '));
    await first.click('.ir-all-clients');
  }
});

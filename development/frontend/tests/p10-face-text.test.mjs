import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import test from 'node:test';

for (const [component, marking] of [
  ['Aruba1930Face', 'Instant On · 1930 · JL682A'],
  ['HardwareShellFace', 'CAT 6 · UTP']
]) {
  test(component + ' preserves the visible UTF-8 product marking', async () => {
    const jsx = await readFile(new URL('../src/' + component + '.jsx', import.meta.url), 'utf8');
    const labels = Array.from(jsx.matchAll(/<text\b[^>]*>([^<>{}]+)<\/text>/g), match => match[1]);
    assert.ok(labels.includes(marking), 'Missing exact marking: ' + marking);
  });
}

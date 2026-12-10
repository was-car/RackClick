import assert from 'node:assert/strict';
import {runScenario, snapshot, submit} from './browser-quince-support.mjs';

await runScenario(async ({first, session, checks, fixture, shot}) => {
  const {customer, rackA, roomA} = fixture;
  async function openRack(tab) {
    await tab.click('[data-customer-id="'+customer+'"]');
    const open = '[data-rack-id="'+rackA+'"] .rc-rack-open';
    await tab.wait('!!document.querySelector('+JSON.stringify(open)+')','rack in authorised customer');
    await tab.click(open);
    await tab.wait("!!document.querySelector('#rack-detail-export')",'rack loaded');
  }
  await openRack(first);
  const initial = await snapshot(first);
  async function createPreset(preset, name) {
    await first.button('Añadir equipo');
    await first.wait("document.querySelector('[name=catalogKey]')?.options.length===34",'33 presets plus prompt');
    assert.equal(await first.evaluate("document.querySelector('[name=catalogCategory]').options.length"),8);
    await first.field('[name=catalogKey]',preset);
    await first.wait('!!document.querySelector(\'[data-catalog-preview="'+preset+'"]\')','preview');
    await first.field('[name=name]',name);
    if (preset === 'ap') {
      assert.equal(await first.evaluate("document.querySelector('[name=catalogKind]').value"),'endDevice');
      assert.equal(await first.evaluate("document.querySelector('[name=catalogKind]').disabled"),true);
      await first.field('[name=roomId]',roomA);
    } else {
      await first.field('[name=rackId]',rackA);
    }
    if (preset === 'pdu') await shot(first,'base-pdu.png');
    await submit(first);
    await first.wait("!document.querySelector('dialog[open]')",'committed device');
    const project = await snapshot(first);
    const device = project.devices.find(item => item.name === name);
    assert.ok(device);
    assert.equal(device.properties.catalog.presetKey, preset);
    return {device, ports: project.ports.filter(port => port.deviceId === device.id)};
  }

  const pdu = await createPreset('pdu', 'P08 PDU');
  const second = await createPreset('pdu', 'P08 PDU 2');
  for (const {ports} of [pdu, second]) {
    assert.equal(ports.length, 9);
    assert.equal(ports.filter(port => port.powerRole === 'inlet').length, 1);
    assert.equal(ports.filter(port => port.powerRole === 'outlet').length, 8);
  }
  assert.notEqual(pdu.device.id, second.device.id);
  for (const port of pdu.ports) {
    assert.ok(!second.ports.some(other => other.id === port.id || other.groupId === port.groupId));
  }
  const ups = await createPreset('ups', 'P08 UPS');
  assert.equal(ups.ports.length, 7);
  assert.equal(ups.ports.filter(port => port.type === 'power').length, 5);
  const ap = await createPreset('ap', 'P08 AP sala');
  assert.equal(ap.device.roomId, roomA);
  assert.equal(ap.device.rackId, null);
  assert.equal(ap.device.sizeU, null);
  assert.equal(ap.device.kind, 'endDevice');

  const last = await snapshot(first);
  assert.equal(last.revision, initial.revision + 4);
  assert.deepEqual(last.connections, initial.connections);
  checks.push('BASE offered 33 presets in 7 categories. Two PDUs have distinct device, group and port identities and the expected AC roles; UPS has 7 ports; the AP occupies a room and no rack units.');
  const reader = await session('move-reader');
  await openRack(reader);
  assert.equal(await reader.evaluate("[...document.querySelectorAll('button')].some(b=>b.textContent.trim()==='Añadir equipo'&&!b.disabled)"),false);
  const visible = await snapshot(reader);
  assert.deepEqual(visible.devices.map(d => d.id).sort(), last.devices.map(d => d.id).sort());
  await first.send('Page.reload');
  await first.wait('!!document.querySelector(\'[data-customer-id="'+customer+'"]\')','authenticated after reload');
  await openRack(first);
  assert.equal((await snapshot(first)).revision,last.revision);
  checks.push('The scoped reader saw all four committed devices and could not add a device. Reload kept the revision and the original cable.');
});

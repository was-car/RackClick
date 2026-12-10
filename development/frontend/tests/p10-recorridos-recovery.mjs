import assert from 'node:assert/strict';
import {writeFile} from 'node:fs/promises';
import path from 'node:path';
import {mfaRecoveryWords} from '../src/mfa-recovery-words.ts';
import {mfaWords} from '../src/mfa-words.ts';

const language = process.env.RACKCLICK_TEST_P10_LANGUAGE;
const expected = mfaRecoveryWords[language];
if (!expected) throw Error('A supported test language is required');
const recoveryHeadings = {
  es:['Recuperar el acceso a tu cuenta','Usa un código de recuperación guardado para empezar a configurar un autenticador nuevo.'],
  de:['Kontozugriff wiederherstellen','Verwenden Sie einen gespeicherten Wiederherstellungscode, um einen neuen Authenticator einzurichten.'],
  en:['Recover your account','Use a saved recovery code to start setting up a new authenticator.'],
};

export async function anonymous(tab) {
  await tab.field('select', language);
  await tab.wait('document.documentElement.lang === ' + JSON.stringify(language), 'login language');
}

export async function ownLanguage(tab) {
  await tab.wait("document.querySelector('.rc-settings select')?.disabled === false", 'settings available');
  await tab.field('.rc-settings select', language);
  await tab.wait("document.documentElement.lang === " + JSON.stringify(language) +
    " && !document.querySelector('.rc-settings select').disabled", 'stored language');
}

export async function recoveryPanel(tab) {
  const fields = await tab.evaluate(`(() => {
    const panel = document.querySelector('[data-mfa-recovery-panel]');
    return [panel.querySelector('summary').textContent, panel.querySelector('p').textContent,
      panel.querySelector('[data-mfa-recovery-password]').labels[0].textContent,
      panel.querySelector('[data-mfa-recovery-ack]').labels[0].textContent,
      panel.querySelector('[data-mfa-recovery-generate]').textContent];
  })()`);
  assert.deepEqual(fields, [expected.title, expected.help, expected.password, expected.ack, expected.generate]);
}

export async function emptyRecoveryForm(tab, output) {
  async function heading() {
    return tab.evaluate(`(() => {
      const section=document.querySelector('[data-mfa-challenge]');
      return [document.getElementById(section.getAttribute('aria-labelledby')).textContent,
        section.querySelector('h2 + p').textContent];
    })()`);
  }
  const recovery = await heading();
  await tab.click('[data-mfa-use-recovery]');
  await tab.wait("document.querySelector('[data-mfa-code]')?.autocomplete === 'one-time-code'", 'TOTP mode');
  const authenticator = await heading();
  const totpInput = await tab.evaluate("document.querySelector('[data-mfa-code]').labels[0].textContent");
  await tab.click('[data-mfa-use-recovery]');
  await tab.wait("!!document.querySelector('[data-mfa-recovery-code]')", 'recovery mode restored');
  const recoveryAgain = await heading();
  // Only public instructions from the form are recorded, before entering any credential.
  await writeFile(path.join(output,'recovery-headings.json'),JSON.stringify({
    language,recovery,authenticator,totpInput,recoveryAgain,expectedRecovery:recoveryHeadings[language],
  },null,2)+'\n');
  assert.deepEqual(recovery,recoveryHeadings[language]);
  assert.deepEqual(authenticator,[mfaWords[language].verifyTitle,mfaWords[language].verifyHelp]);
  assert.equal(totpInput,mfaWords[language].code);
  assert.deepEqual(recoveryAgain,recoveryHeadings[language]);
  const form = await tab.evaluate(`(() => {
    const input = document.querySelector('[data-mfa-recovery-code]');
    return [input.labels[0].textContent,document.getElementById(input.getAttribute('aria-describedby')).textContent,
      document.querySelector('[data-mfa-submit]').textContent,document.querySelector('[data-mfa-use-recovery]').textContent];
  })()`);
  assert.deepEqual(form, [expected.code, expected.codeHelp, expected.submit, expected.back]);
  // Limit the capture to the challenge, before the operator types. The account field behind it is unrelated.
  assert.equal(await tab.evaluate(`[...document.querySelectorAll('[data-mfa-challenge] input')].every(e=>e.value === '') &&
    !document.querySelector('[data-mfa-secret],[data-mfa-qr],[data-mfa-recovery-values]')`), true);
  await tab.send('Emulation.setDeviceMetricsOverride', {width:1024,height:820,deviceScaleFactor:1,mobile:false});
  const clip = await tab.evaluate(`(() => {const {x,y,width,height}=document.querySelector('[data-mfa-challenge]').getBoundingClientRect();
    return {x:x+window.scrollX,y:y+window.scrollY,width,height,scale:1}})()`);
  const capture = await tab.send('Page.captureScreenshot', {format:'png',clip});
  await writeFile(path.join(output, 'recuperacion-' + language + '.png'), Buffer.from(capture.data,'base64'));
}

export async function wrongCode(tab, oldSession, issued) {
  const unused = Array.from({length:11}, (_,i)=>i.toString(16).padStart(32,'0').toUpperCase().match(/.{4}/g).join('-'))
    .find(candidate=>!issued.includes(candidate));
  assert.ok(unused);
  await tab.field('[data-mfa-code]',unused);
  await tab.click('[data-mfa-submit]');
  await tab.wait("document.querySelector('[data-mfa-error]')?.textContent === "+JSON.stringify(expected.codeInvalid),
    'translated rejection from the server');
  assert.equal(await tab.evaluate("fetch('/api/v1/me').then(r=>r.status)"),401);
  assert.equal(await oldSession.evaluate("fetch('/api/v1/me').then(r=>r.status)"),200);
}

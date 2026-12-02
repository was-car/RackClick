"""Render independent A02 manual QA; never starts a lab or reads personal results."""
import argparse
import html
import json
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
LANGUAGES = ('en', 'de', 'es')
CASE_IDS = tuple(f'A02-{number}' for number in range(86, 91))

LABELS = {
    'en': {
        'language': 'Guide language', 'who': 'Your name / reviewer', 'input': 'Input: mouse and keyboard · voice N/A for this run',
        'results': 'Your manual results', 'result': 'Your result', 'notes': 'Observations (no passwords or tokens)',
        'save': 'Save this case', 'export': 'Export my results (JSON)', 'import': 'Import a JSON copy', 'print': 'Print',
        'pending': 'Not tested / pending', 'pass': 'Pass', 'fail': 'Fail', 'blocked': 'Blocked',
        'accept': 'I am Wascar and explicitly accept this visual route after independent review.',
        'initial': 'Select a result and press Save this case. Nothing is marked Pass automatically. Export a copy after each session.',
        'saved': 'Saved in this browser. Export a JSON copy before closing.', 'dirty': 'Unsaved changes. Press Save this case to keep them.',
        'invalid': 'Could not save. Enter your name; case90 Pass also requires explicit Wascar acceptance and decision/review notes.',
        'unready': 'This instance is not ready. Saving/import/export are disabled until its identity and GUI availability are verified.',
        'storage': 'Browser storage failed. Existing records were preserved; keep this page open and export the saved records if available.',
        'concurrent': 'Another page changed this instance’s saved results. Nothing was overwritten. Export this page’s saved copy, preserve any drafts and reconcile the copies before reloading.',
        'corrupt': 'This instance has unreadable saved data. It has not been overwritten. Import/export/save are locked; preserve the browser data for recovery.',
        'imported': 'Copy validated and merged. Existing results were preserved.',
        'draftImport': 'Import rejected while case fields have unsaved changes. Save each changed case first; no result or draft was replaced.',
        'rejected': 'Import rejected: wrong scope/build/instance, malformed data or conflicting saved result. No results changed.',
        'exported': 'JSON copy prepared from explicitly saved results. Unsaved fields are not included.',
        'identity': 'Instance / origin', 'expected': 'Expected', 'open': 'Open this QA interface', 'notSaved': 'No saved result.',
        'safety': 'Own new loopback A02 lab; previous QA, D and VMs are preserved. Reopening retains lab data. Use isolated browser profiles for simultaneous accounts; normal tabs share login. Credentials stay in the entry’s local ACCESO-PRIVADO.txt. This is a manual guide, not installed adoption. MFA is disabled only for this lab process.',
        'pins': 'Frozen candidate · schema51 · manifest / DLL / frontend SHA256',
        'fixture': 'Synthetic fixture · match full UUIDs before changing assignments',
    },
    'de': {
        'language': 'Sprache der Anleitung', 'who': 'Ihr Name / Prüfer', 'input': 'Eingabe: Maus und Tastatur · Stimme N/A für diesen Lauf',
        'results': 'Ihre manuellen Ergebnisse', 'result': 'Ihr Ergebnis', 'notes': 'Beobachtungen (keine Kennwörter oder Token)',
        'save': 'Diesen Fall speichern', 'export': 'Meine Ergebnisse exportieren (JSON)', 'import': 'JSON-Kopie importieren', 'print': 'Drucken',
        'pending': 'Nicht geprüft / ausstehend', 'pass': 'Pass', 'fail': 'Fehlgeschlagen', 'blocked': 'Blockiert',
        'accept': 'Ich bin Wascar und nehme diesen sichtbaren Weg nach unabhängiger Prüfung ausdrücklich an.',
        'initial': 'Ergebnis wählen und Diesen Fall speichern drücken. Kein automatisches Pass. Nach jeder Sitzung eine Kopie exportieren.',
        'saved': 'In diesem Browser gespeichert. Vor dem Schließen JSON-Kopie exportieren.', 'dirty': 'Ungespeicherte Änderungen. Zum Behalten Diesen Fall speichern drücken.',
        'invalid': 'Nicht gespeichert. Namen angeben; Pass in Fall90 erfordert ausdrückliche Wascar-Annahme und Notiz zu Entscheidung/Prüfung.',
        'unready': 'Instanz noch nicht bereit. Speichern/Import/Export bis zur bestätigten Identität und GUI-Verfügbarkeit gesperrt.',
        'storage': 'Browserspeicherung fehlgeschlagen. Bestehende Ergebnisse bleiben erhalten; Seite offen lassen und gespeicherte Ergebnisse wenn möglich exportieren.',
        'concurrent': 'Eine andere Seite hat die gespeicherten Ergebnisse dieser Instanz geändert. Nichts wurde überschrieben. Gespeicherte Kopie dieser Seite exportieren, Entwürfe erhalten und Kopien vor dem Neuladen abgleichen.',
        'corrupt': 'Gespeicherte Daten dieser Instanz sind unlesbar. Nichts wurde überschrieben. Import/Export/Speichern gesperrt; Browserdaten zur Wiederherstellung erhalten.',
        'imported': 'Kopie geprüft und zusammengeführt. Vorhandene Ergebnisse bleiben erhalten.',
        'draftImport': 'Import wegen ungespeicherter Falländerungen abgelehnt. Geänderte Fälle zuerst speichern; Ergebnisse und Entwürfe bleiben erhalten.',
        'rejected': 'Import abgelehnt: falscher Bereich/Build/Instanz, ungültige Daten oder Ergebnis-Konflikt. Keine Ergebnisse geändert.',
        'exported': 'JSON-Kopie aus ausdrücklich gespeicherten Ergebnissen erstellt. Ungespeicherte Felder sind nicht enthalten.',
        'identity': 'Instanz / Adresse', 'expected': 'Erwartet', 'open': 'Diese QA-Oberfläche öffnen', 'notSaved': 'Kein gespeichertes Ergebnis.',
        'safety': 'Eigenes neues A02-Loopbacklabor; frühere QA, D und VMs bleiben erhalten. Wiederöffnen erhält Labordaten. Für gleichzeitige Konten getrennte Browserprofile verwenden; normale Tabs teilen die Anmeldung. Zugangsdaten bleiben lokal in ACCESO-PRIVADO.txt des Starters. Manuelle Anleitung, keine installierte Übernahme. MFA ist nur in diesem Laborprozess deaktiviert.',
        'pins': 'Eingefrorene Kandidatin · Schema51 · Manifest / DLL / Frontend SHA256',
        'fixture': 'Synthetische Testdaten · vor Zuordnungsänderungen vollständige UUIDs abgleichen',
    },
    'es': {
        'language': 'Idioma de la guía', 'who': 'Tu nombre / revisor', 'input': 'Entrada: ratón y teclado · voz N/A en este ensayo',
        'results': 'Tus resultados manuales', 'result': 'Tu resultado', 'notes': 'Observaciones (sin contraseñas ni tokens)',
        'save': 'Guardar este caso', 'export': 'Exportar mis resultados (JSON)', 'import': 'Importar copia JSON', 'print': 'Imprimir',
        'pending': 'Sin probar / pendiente', 'pass': 'Pass', 'fail': 'No pasa', 'blocked': 'Bloqueado',
        'accept': 'Soy Wascar y acepto expresamente este recorrido visual tras la revisión independiente.',
        'initial': 'Elige resultado y pulsa Guardar este caso. Ningún Pass se marca automáticamente. Exporta una copia al terminar cada sesión.',
        'saved': 'Guardado en este navegador. Exporta una copia JSON antes de cerrar.', 'dirty': 'Cambios sin guardar. Pulsa Guardar este caso para conservarlos.',
        'invalid': 'No se pudo guardar. Escribe tu nombre; Pass del caso90 requiere además aceptación expresa de Wascar y notas de decisión/revisión.',
        'unready': 'Instancia sin preparar. Guardado/importación/exportación desactivados hasta verificar identidad y disponibilidad real de la GUI.',
        'storage': 'Falló el guardado del navegador. Se conservaron los resultados existentes; deja abierta la página y exporta los registros guardados si es posible.',
        'concurrent': 'Otra página cambió los resultados guardados de esta instancia. No se sobrescribió nada. Exporta la copia guardada de esta página, conserva los borradores y concilia las copias antes de recargar.',
        'corrupt': 'Los datos guardados de esta instancia no se pueden leer. No se sobrescribieron. Importar/exportar/guardar quedan bloqueados; conserva los datos del navegador para recuperarlos.',
        'imported': 'Copia validada y fusionada. Los resultados existentes se conservaron.',
        'draftImport': 'Importación rechazada porque hay casos con cambios sin guardar. Guarda cada caso modificado primero; no se sustituyeron resultados ni borradores.',
        'rejected': 'Importación rechazada: ámbito/build/instancia distintos, datos inválidos o resultado en conflicto. No cambió ningún resultado.',
        'exported': 'Copia JSON preparada con resultados guardados expresamente. No incluye campos sin guardar.',
        'identity': 'Instancia / origen', 'expected': 'Esperado', 'open': 'Abrir esta interfaz de QA', 'notSaved': 'Sin resultado guardado.',
        'safety': 'Laboratorio A02 nuevo propio de loopback; se conservan QA previa, D y VM. Reabrir conserva datos. Usa perfiles de navegador aislados para cuentas simultáneas; las pestañas normales comparten login. Las claves quedan en ACCESO-PRIVADO.txt local de la entrada. Es una guía manual, sin adopción instalada. MFA se desactiva sólo en el proceso de este laboratorio.',
        'pins': 'Candidata congelada · esquema51 · SHA256 manifiesto / DLL / frontend',
        'fixture': 'Datos sintéticos · contrasta UUID completos antes de cambiar asignaciones',
    },
}

MODEL_SCRIPT = r'''
function a02CreateModel(guide) {
 'use strict';
 const MAX=2000000, ids=guide.caseIds;
 const fields=['status','notes','reviewer','browser','updatedAt','inputMethod','human','wascarAcceptance'];
 const object=x=>!!x&&typeof x==='object'&&!Array.isArray(x);
 const shape=(x,keys)=>object(x)&&Object.keys(x).length===keys.length&&keys.every(k=>Object.hasOwn(x,k));
 const text=(x,max,required=false)=>typeof x==='string'&&x.length<=max&&(!required||x.trim().length>0);
 const stamp=x=>typeof x==='string'&&/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$/.test(x)&&Number.isFinite(Date.parse(x))&&new Date(x).toISOString()===x;
 const same=(a,b,keys)=>shape(a,keys)&&shape(b,keys)&&keys.every(k=>a[k]===b[k]);
 const ready=guide.ready&&text(guide.instance.id,120,true)&&text(guide.instance.origin,200,true);
 function checkRecord(id,r) {
  if(!ids.includes(id)||!shape(r,fields)||!['pending','pass','fail','blocked'].includes(r.status)||!text(r.notes,50000)||!text(r.reviewer,200,true)||!text(r.browser,1000,true)||!stamp(r.updatedAt)||r.inputMethod!=='mouse_keyboard'||r.human!==true||typeof r.wascarAcceptance!=='boolean')throw Error('invalid record');
  if(r.wascarAcceptance&&(id!=='A02-90'||r.status!=='pass'))throw Error('invalid acceptance');
  if(id==='A02-90'&&r.status==='pass'&&(!r.wascarAcceptance||!r.notes.trim()))throw Error('manual acceptance required');
 }
 function checkRecords(records) {
  if(!object(records)||Object.keys(records).length>5)throw Error('invalid records');
  for(const [id,r] of Object.entries(records))checkRecord(id,r);
 }
 function validate(x) {
  if(!ready||!shape(x,['format','scope','build','instance','reviewer','browser','timestamp','inputMethod','records'])||x.format!=='RackClick-QA-A02-v1'||x.scope!==guide.scope||!same(x.build,guide.build,['candidate','schema','manifestSha256','dllSha256','frontendSha256'])||!same(x.instance,guide.instance,['id','origin'])||!text(x.reviewer,200,true)||!text(x.browser,1000,true)||!stamp(x.timestamp)||x.inputMethod!=='mouse_keyboard')throw Error('invalid envelope');
  checkRecords(x.records);return x;
 }
 function envelope(records,reviewer,browser,timestamp) {
  return validate({format:'RackClick-QA-A02-v1',scope:guide.scope,build:{...guide.build},instance:{...guide.instance},reviewer,browser,timestamp,inputMethod:'mouse_keyboard',records:JSON.parse(JSON.stringify(records))});
 }
 function record(id,status,notes,reviewer,browser,updatedAt,acceptance) {
  if(!ready)throw Error('instance not ready');
  const r={status,notes,reviewer,browser,updatedAt,inputMethod:'mouse_keyboard',human:true,wascarAcceptance:acceptance};checkRecord(id,r);return r;
 }
 function parse(value) {
  if(typeof value!=='string'||value.length>MAX)throw Error('size');
  return validate(JSON.parse(value));
 }
 function merge(existing,incoming) {
  checkRecords(existing);validate(incoming);
  for(const [id,r] of Object.entries(incoming.records))if(Object.hasOwn(existing,id)&&!fields.every(k=>existing[id][k]===r[k]))throw Error('conflict');
  return {...existing,...JSON.parse(JSON.stringify(incoming.records))};
 }
 return {ready,storageKey:'RackClick.QA.manual.v1:'+guide.scope+':'+guide.build.manifestSha256+':'+guide.instance.id,record,envelope,parse,merge};
}
'''

UI_SCRIPT = r'''
(() => {
 'use strict';
 const guide=JSON.parse(document.getElementById('a02-context').textContent), words=guide.labels;
 const model=a02CreateModel(guide), notice=document.getElementById('notice'), reviewer=document.getElementById('reviewer');
 const browser=navigator.userAgent||'Unknown browser', rows=[...document.querySelectorAll('[data-case]')];
 let language='es',records={},savedSnapshot=null,locked=!model.ready,noticeKey=model.ready?'initial':'unready';
 const dirty=new Set();
 document.getElementById('browser').textContent=browser;
 function inform(key){noticeKey=key;notice.textContent=words[language][key];}
 function translate(){
  document.documentElement.lang=language;
  for(const node of document.querySelectorAll('[data-i18n]'))node.textContent=words[language][node.dataset.i18n];
  for(const node of document.querySelectorAll('[data-guide-language]'))node.hidden=node.dataset.guideLanguage!==language;
  for(const row of rows)if(!records[row.dataset.case])row.querySelector('[data-stamp]').textContent=words[language].notSaved;
  inform(noticeKey);
 }
 function paint(){
  for(const row of rows){const r=records[row.dataset.case];row.querySelector('[data-result]').value=r?.status||'pending';row.querySelector('[data-notes]').value=r?.notes||'';const ack=row.querySelector('[data-accept]');if(ack)ack.checked=r?.wascarAcceptance||false;row.querySelector('[data-stamp]').textContent=r?r.reviewer+' · '+r.updatedAt+' · '+r.status:words[language].notSaved;}
 }
 if(model.ready){
  try {const saved=localStorage.getItem(model.storageKey);if(saved!==null){const value=model.parse(saved);records=value.records;reviewer.value=value.reviewer;}savedSnapshot=saved;}
  catch {locked=true;noticeKey='corrupt';}
 }
 for(const button of document.querySelectorAll('[data-requires-ready]'))button.disabled=locked;
 function commit(next){
  if(locked)throw Error('locked');
  const value=model.envelope(next,reviewer.value.trim(),browser,new Date().toISOString());
  try{if(localStorage.getItem(model.storageKey)!==savedSnapshot){inform('concurrent');return false;}const serialized=JSON.stringify(value);localStorage.setItem(model.storageKey,serialized);savedSnapshot=serialized;}catch{inform('storage');return false;}
  records=next;return true;
 }
 for(const row of rows){
  for(const input of row.querySelectorAll('select,textarea,input'))input.addEventListener('input',()=>{dirty.add(row.dataset.case);inform('dirty');});
  row.querySelector('[data-save]').addEventListener('click',()=>{
   try{const id=row.dataset.case, next=model.record(id,row.querySelector('[data-result]').value,row.querySelector('[data-notes]').value,reviewer.value.trim(),browser,new Date().toISOString(),row.querySelector('[data-accept]')?.checked||false);
    if(commit({...records,[id]:next})){dirty.delete(id);row.querySelector('[data-stamp]').textContent=next.reviewer+' · '+next.updatedAt+' · '+next.status;inform(dirty.size?'dirty':'saved');}}
   catch{inform('invalid');}
  });
 }
 document.getElementById('language').addEventListener('change',event=>{if(!Object.hasOwn(words,event.target.value))return;language=event.target.value;translate();});
 document.getElementById('print').addEventListener('click',()=>window.print());
 document.getElementById('export').addEventListener('click',()=>{
  try{if(locked)throw Error();const value=model.envelope(records,reviewer.value.trim(),browser,new Date().toISOString()),blob=new Blob([JSON.stringify(value,null,2)],{type:'application/json'}),url=URL.createObjectURL(blob),a=document.createElement('a');a.href=url;a.download='RackClick-QA-A02-'+guide.instance.id+'-'+new Date().toISOString().replaceAll(':','-')+'.json';document.body.appendChild(a);a.click();a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);inform('exported');}
  catch{inform('invalid');}
 });
 document.getElementById('import').addEventListener('change',async event=>{
  try{if(locked||dirty.size)throw Error();const file=event.target.files[0];if(!file)return;if(file.size>2000000)throw Error('size');const text=await file.text();if(locked||dirty.size)throw Error();const incoming=model.parse(text),next=model.merge(records,incoming);
   if(!reviewer.value.trim())reviewer.value=incoming.reviewer;
   if(commit(next)){paint();inform('imported');}}
  catch{inform(dirty.size?'draftImport':'rejected');}
  finally{event.target.value='';}
 });
 window.addEventListener('beforeunload',event=>{if(dirty.size){event.preventDefault();event.returnValue='';}});
 translate();paint();
})();
'''


def validate(data):
    if data['scope'] != 'A02-86-90' or data['candidateSchema'] != 51 or data['candidate'] != '51-A01-01':
        raise ValueError('Wrong A02 scope/candidate')
    for key in ('candidateManifestSha256', 'candidateDllSha256', 'candidateFrontendSha256'):
        if not isinstance(data[key], str) or not re.fullmatch('[a-f0-9]{64}', data[key]):
            raise ValueError('Invalid candidate pin')
    if data['languages'] != list(LANGUAGES) or data['inputMethod'] != 'mouse_keyboard' or data['voice'] != 'not_applicable_for_this_run' or data['manualWascarAcceptance'] is not False:
        raise ValueError('Invalid manual guide contract')
    if type(data['availability']['ready']) is not bool:
        raise ValueError('Invalid availability')
    instance = data['instance']
    if set(instance) != {'id', 'origin'}:
        raise ValueError('Invalid instance shape')
    if instance != {'id': None, 'origin': None}:
        if not isinstance(instance['id'], str) or not re.fullmatch('[A-Za-z0-9._-]{1,120}', instance['id']) or not isinstance(instance['origin'], str) or not re.fullmatch(r'http://127\.0\.0\.1:[0-9]{1,5}', instance['origin']) or not 1 <= int(instance['origin'].rsplit(':', 1)[1]) <= 65535:
            raise ValueError('Expected own loopback instance')
    elif data['availability']['ready']:
        raise ValueError('Ready guide needs an instance')
    if tuple(case['id'] for case in data['cases']) != CASE_IDS:
        raise ValueError('Exactly five ordered A02 cases are required')
    for translations in [data['availability']['status']] + [case[key] for case in data['cases'] for key in ('title', 'steps', 'expected')]:
        if set(translations) != set(LANGUAGES):
            raise ValueError('Missing A02 language')
        for value in translations.values():
            items = value if isinstance(value, list) else [value]
            if not items or not all(isinstance(item, str) and item.strip() for item in items):
                raise ValueError('Incomplete A02 text')


def render(data):
    validate(data)
    esc = html.escape
    labels = LABELS['es']
    def label(key):
        return '<span data-i18n="' + key + '">' + esc(labels[key]) + '</span>'
    def multilingual(key, source, tag='p'):
        return ''.join('<' + tag + ' data-guide-language="' + lang + '" lang="' + lang + '"' + (' hidden' if lang != 'es' else '') + '>' + esc(source[key][lang]) + '</' + tag + '>' for lang in LANGUAGES)
    context = {
        'scope': data['scope'], 'ready': data['availability']['ready'], 'instance': data['instance'], 'caseIds': CASE_IDS,
        'build': {'candidate': data['candidate'], 'schema': data['candidateSchema'], 'manifestSha256': data['candidateManifestSha256'], 'dllSha256': data['candidateDllSha256'], 'frontendSha256': data['candidateFrontendSha256']},
        'labels': LABELS,
    }
    payload = json.dumps(context, ensure_ascii=False, separators=(',', ':')).replace('&', '\\u0026').replace('<', '\\u003c').replace('>', '\\u003e').replace('\u2028', '\\u2028').replace('\u2029', '\\u2029')
    style = '''body{font:16px/1.6 system-ui,sans-serif;background:#111b26;color:#e5edf5;max-width:1100px;margin:auto;padding:24px;overflow-wrap:anywhere}a{color:#74e9df}article{border:1px solid #71869a;border-radius:12px;padding:22px;margin:22px 0;background:#192633}li{margin:12px 0}h1,h2{line-height:1.3}label{display:block;margin:12px 0}button,input,textarea,select{font:inherit;background:#10202c;color:#fff;border:1px solid #8da4ba;border-radius:6px;padding:9px;max-width:100%;box-sizing:border-box}textarea,select{width:100%}button{cursor:pointer;margin:8px 8px 8px 0}button:disabled,input:disabled{opacity:.6;cursor:default}:focus-visible{outline:3px solid #ffdc72;outline-offset:3px}.toolbar{border:1px solid #71869a;padding:16px}.note,.expected{border-left:4px solid #e8bb67;padding:12px;background:#24313e}.columns{display:grid;grid-template-columns:2fr 1fr;gap:22px}#notice{color:#ffdc72;min-height:2em}code{font-size:.85em}pre{white-space:pre-wrap;overflow-wrap:anywhere}small{display:block}input[type=checkbox]{width:22px;height:22px;vertical-align:middle}[hidden]{display:none!important}@media(max-width:800px){.columns{display:block}body{padding:12px}}@media print{body,article,.note{background:#fff;color:#000}.toolbar,nav,button{display:none}article{break-inside:avoid}}'''
    parts = ['<!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>RackClick · QA A02 · 86–90</title><style>' + style + '</style></head><body>',
             '<header><h1>RackClick · QA A02 · 86–90</h1><p>' + esc(data['date'] + ' · ' + data['candidate']) + '</p><p class="note">' + label('safety') + '</p>',
             multilingual('status', data['availability']), '<p>' + label('input') + '</p><details><summary>' + label('pins') + '</summary><code>' + '<br>'.join(esc(data[key]) for key in ('candidateManifestSha256', 'candidateDllSha256', 'candidateFrontendSha256')) + '</code></details>',
             '<p>' + label('identity') + ': <code>' + esc(str(data['instance']['id'] or '—')) + ' · ' + esc(str(data['instance']['origin'] or '—')) + '</code></p><p>Browser: <code id="browser"></code></p>',
             '<label for="language">' + label('language') + '</label><select id="language"><option value="en">English</option><option value="de">Deutsch</option><option value="es" selected>Español</option></select>',
             '<nav aria-label="QA A02"><a href="' + esc(data['entry'], quote=True) + '">' + esc(data['entry']) + '</a> · <a href="' + esc(data['stop'], quote=True) + '">' + esc(data['stop']) + '</a> · <a href="docs/QA-A02-LOCAL.json">JSON</a></nav>']
    if data['instance']['origin'] and data['availability']['ready']:
        parts.append('<p><a target="_blank" rel="noopener" href="' + esc(data['instance']['origin'], quote=True) + '">' + label('open') + '</a></p>')
    if data.get('fixture'):
        parts.append('<details><summary>' + label('fixture') + '</summary><pre>' + esc(json.dumps(data['fixture'], ensure_ascii=False, sort_keys=True, indent=2)) + '</pre></details>')
    parts.extend(['</header><main><section class="toolbar" aria-labelledby="results-title"><h2 id="results-title">' + label('results') + '</h2>',
                  '<label for="reviewer">' + label('who') + '</label><input id="reviewer" maxlength="200" autocomplete="name">',
                  '<div><button type="button" id="export" data-requires-ready>' + label('export') + '</button><button type="button" id="print">' + label('print') + '</button></div><label for="import">' + label('import') + '</label><input id="import" type="file" accept=".json,application/json" data-requires-ready>',
                  '<p id="notice" role="status" aria-live="polite" aria-atomic="true">' + esc(labels['initial']) + '</p></section>'])
    for case in data['cases']:
        cid = case['id']
        parts.append('<article data-case="' + cid + '" aria-label="' + cid + '"><div class="columns"><div>')
        for lang in LANGUAGES:
            parts.append('<section data-guide-language="' + lang + '" lang="' + lang + '"' + (' hidden' if lang != 'es' else '') + '><h2>' + cid + ' · ' + esc(case['title'][lang]) + '</h2><ol>' + ''.join('<li>' + esc(step) + '</li>' for step in case['steps'][lang]) + '</ol><p class="expected"><strong>' + esc(LABELS[lang]['expected']) + ': </strong>' + esc(case['expected'][lang]) + '</p></section>')
        parts.append('</div><div><label for="result-' + cid + '">' + label('result') + '</label><select id="result-' + cid + '" data-result>' + ''.join('<option value="' + status + '" data-i18n="' + status + '">' + esc(labels[status]) + '</option>' for status in ('pending', 'pass', 'fail', 'blocked')) + '</select><label for="notes-' + cid + '">' + label('notes') + '</label><textarea id="notes-' + cid + '" data-notes rows="7" maxlength="50000"></textarea>')
        if cid == 'A02-90':
            parts.append('<label for="accept-' + cid + '"><input type="checkbox" id="accept-' + cid + '" data-accept> ' + label('accept') + '</label>')
        parts.append('<button type="button" data-save data-requires-ready>' + label('save') + '</button><small data-stamp>' + esc(labels['notSaved']) + '</small></div></div></article>')
    parts.extend(['</main><script id="a02-context" type="application/json">' + payload + '</script>', '<script id="a02-results-model">' + MODEL_SCRIPT + '</script>', '<script>' + UI_SCRIPT + '</script></body></html>'])
    return '\n'.join(parts) + '\n'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group(required=True)
    group.add_argument('--write', action='store_true')
    group.add_argument('--check', action='store_true')
    args = parser.parse_args()
    data = json.loads((ROOT / 'docs/QA-A02-LOCAL.json').read_text('utf-8'))
    result = render(data)
    target = ROOT / 'GUIA-QA-A02.html'
    if args.write:
        target.write_text(result, 'utf-8')
    elif not target.exists() or target.read_text('utf-8') != result:
        raise ValueError('A02 guide is stale; run --write')
    print(json.dumps({'valid': True, 'cases': len(CASE_IDS), 'languages': len(LANGUAGES), 'ready': data['availability']['ready'], 'instanceId': data['instance']['id'], 'writesDbOrPersonalResults': False}))


if __name__ == '__main__':
    main()

"""Render own I07 multilingual manual cases; no DB, personal result or prior QA writes."""
import argparse,html,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]

def render(data):
    languages=['en','de','es'];cases=data['cases']
    if data['candidateSchema']!=51 or len(cases)!=5 or len({c['id']for c in cases})!=5:raise ValueError('I07 guide contract invalid')
    for c in cases:
        if any(set(c[key])!=set(languages) for key in ('title','steps','expected')):raise ValueError('Missing I07 language')
        for lang in languages:
            if not c['title'][lang] or not c['expected'][lang] or not c['steps'][lang] or not all(isinstance(s,str)and s for s in c['steps'][lang]):raise ValueError('Incomplete I07 case')
    esc=html.escape
    style='body{font:16px/1.6 system-ui;background:#111b26;color:#e5edf5;max-width:980px;margin:auto;padding:28px}a{color:#69dfd1}article{border:1px solid #43576b;border-radius:12px;padding:22px;margin:22px 0}li{margin:12px 0}.note{border-left:4px solid #dcb05e;padding:15px;background:#24313e}h1,h2{line-height:1.3}select{font:inherit;padding:.4rem}nav{overflow-wrap:anywhere}[hidden]{display:none}'
    parts=['<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>RackClick QA I07</title><style>'+style+'</style><body><h1>RackClick · QA I07</h1><p>01.12.2026 · Schema51 · EN / DE / ES</p><p class="note">'+esc(data['availability'])+' · '+esc(str(data.get('candidateManifestSha256')or'No candidate pin yet / Kandidatin noch nicht festgelegt / Candidata todavía sin fijar'))+'</p><label>Language / Sprache / Idioma <select id="language"><option value="en">English</option><option value="de">Deutsch</option><option value="es" selected>Español</option></select></label><nav><a href="ABRIR-QA-I07.cmd">ABRIR-QA-I07.cmd</a> · <a href="DETENER-QA-I07.cmd">DETENER-QA-I07.cmd</a> · <a href="docs/QA-I07-LOCAL.json">JSON</a></nav>']
    notes={'en':'Independent new loopback I07 lab only. D, VMs, previous QA and personal results are preserved. MFA is explicitly disabled only in this lab process. This is not an installed update or manual adoption. Credentials remain private locally.','de':'Nur eigenes neues I07-Loopbacklabor. D, VMs, frühere QA und persönliche Ergebnisse bleiben erhalten. MFA ist nur in diesem Laborprozess ausdrücklich deaktiviert. Keine installierte Aktualisierung oder manuelle Übernahme. Zugangsdaten bleiben lokal privat.','es':'Sólo laboratorio I07 nuevo de loopback. Se conservan D, las VM, QA anterior y resultados personales. MFA se desactiva expresamente sólo en este proceso de laboratorio. No es actualización instalada ni aceptación manual. Las claves quedan privadas locales.'}
    labels={'en':'Expected','de':'Erwartet','es':'Esperado'}
    for lang in languages:
        parts.append('<section data-guide-language="'+lang+'" lang="'+lang+'"'+(' hidden'if lang!='es'else'')+'><p class="note">'+esc(notes[lang])+'</p>')
        for c in cases:
            parts.append('<article id="'+esc(c['id']+'-'+lang,quote=True)+'"><h2>'+esc(c['id']+' · '+c['title'][lang])+'</h2><ol>'+''.join('<li>'+esc(step)+'</li>'for step in c['steps'][lang])+'</ol><p><strong>'+labels[lang]+': </strong>'+esc(c['expected'][lang])+'</p></article>')
        parts.append('</section>')
    parts.append('<script>document.getElementById("language").addEventListener("change",function(){const language=this.value;if(!["en","de","es"].includes(language))return;document.documentElement.lang=language;for(const section of document.querySelectorAll("[data-guide-language]"))section.hidden=section.dataset.guideLanguage!==language;});</script></body></html>')
    return '\n'.join(parts)+'\n'

def main():
    parser=argparse.ArgumentParser();g=parser.add_mutually_exclusive_group(required=True);g.add_argument('--write',action='store_true');g.add_argument('--check',action='store_true');args=parser.parse_args()
    value=render(json.loads((ROOT/'docs/QA-I07-LOCAL.json').read_text('utf-8')));target=ROOT/'GUIA-QA-I07.html'
    if args.write:target.write_text(value,'utf-8')
    if args.check and target.read_text('utf-8')!=value:raise ValueError('I07 guide stale')
    print(json.dumps({'valid':True,'localCases':5,'languages':3,'writesDbOrUserResults':False,'availability':json.loads((ROOT/'docs/QA-I07-LOCAL.json').read_text('utf-8'))['availability']}))

if __name__=='__main__':main()

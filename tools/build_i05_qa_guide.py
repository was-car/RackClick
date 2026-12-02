"""Render I05 manual cases without writing DB, QA states or personal results."""
import argparse,html,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def render(data):
 cases=data['cases'];assert len(cases)==5 and len({c['id']for c in cases})==5
 style='body{font:16px/1.6 system-ui;background:#111b26;color:#e5edf5;max-width:980px;margin:auto;padding:28px}a{color:#69dfd1}article{border:1px solid #43576b;border-radius:12px;padding:22px;margin:22px 0}li{margin:12px 0}.note{border-left:4px solid #dcb05e;padding:15px;background:#24313e}h1,h2{line-height:1.3}'
 parts=['<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>RackClick QA I05</title><style>'+style+'</style><body><h1>RackClick · QA I05 conexiones</h1><p>1 de diciembre de 2026 · Candidata49 de laboratorio</p><p class="note">Reutiliza el laboratorio I04 ya probado y sus datos. D, las VM, QA anteriores y resultados personales se conservan. HTTP loopback con MFA desactivado sólo en ese proceso. No es actualización instalada ni aceptación manual.</p><p><a href="ABRIR-QA-I04.cmd">ABRIR-QA-I04.cmd</a> · <a href="DETENER-QA-I04.cmd">DETENER-QA-I04.cmd</a> · <a href="GUIA-QA-I04.html">Guía anterior</a></p>']
 for c in cases:parts.append('<article id="'+html.escape(c['id'],quote=True)+'"><h2>'+html.escape(c['id']+' · '+c['title'])+'</h2><ol>'+''.join('<li>'+html.escape(s)+'</li>'for s in c['steps'])+'</ol><p><strong>Esperado: </strong>'+html.escape(c['expected'])+'</p></article>')
 parts.append('<p>Roles: move-admin completo; move-second editor; move-reader sólo lectura; move-technician lectura/borrado sin edición. Exportación: move-admin. Claves sólo privadas locales. Esta guía no almacena ni modifica resultados.</p><p><a href="docs/PASOS-066-071-CIERRE-CONEXIONES.md">Informe técnico y límites</a> · <a href="docs/QA-I05-LOCAL.json">Guion estructurado</a></p></body></html>')
 return '\n'.join(parts)+'\n'
def main():
 p=argparse.ArgumentParser();g=p.add_mutually_exclusive_group(required=True);g.add_argument('--write',action='store_true');g.add_argument('--check',action='store_true');a=p.parse_args()
 value=render(json.loads((ROOT/'docs/QA-I05-LOCAL.json').read_text('utf-8')));target=ROOT/'GUIA-QA-I05.html'
 if a.write:target.write_text(value,'utf-8')
 if a.check:assert target.read_text('utf-8')==value,'Guide stale'
 print(json.dumps(dict(valid=True,localCases=5,writesDbOrUserResults=False)))
if __name__=='__main__':main()

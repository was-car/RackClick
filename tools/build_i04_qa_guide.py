"""Render the dedicated source49 I04 guide; no DB, personal results or global QA writes."""
import argparse,html,json
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]

def render(data):
 esc=html.escape;style='body{font:16px/1.6 system-ui,sans-serif;background:#101820;color:#e5edf5;max-width:980px;margin:auto;padding:30px}a{color:#65dfce}article{border:1px solid #405163;border-radius:12px;padding:20px;margin:22px 0;background:#192530}h1,h2{line-height:1.3}li{margin:12px 0}.note{border-left:4px solid #e8b45d;padding:12px;background:#28303a}table{border-collapse:collapse;width:100%}td,th{border:1px solid #465563;padding:10px;text-align:left}code{color:#9ff4de}nav a{display:block;margin:7px 0}footer{margin-top:30px}'
 cases=data['cases'];assert len(cases)==8 and len({c['id']for c in cases})==8
 status='Disponible en el laboratorio I04 separado y reanudable, probado mediante su entrada.' if data['availability']=='prepared_reopenable_verified' else 'Preparado; la apertura de su entrada todavía no está verificada.'
 parts=['<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>RackClick · QA I04</title><style>'+style+'</style><body><h1>RackClick · QA local I04</h1><p>1 de diciembre de 2026 · Candidata de laboratorio 49 · Guía para Wascar</p><p class="note">'+esc(status)+r' D y las instalaciones anteriores se conservan. No es una actualización instalada ni aceptación manual.</p><p><strong>Inicio:</strong> en el Explorador abre <code>C:\RackClick_SVR</code> y haz doble clic en <code>ABRIR-QA-I04.cmd</code>. Para detenerlo usa <code>DETENER-QA-I04.cmd</code>. Los datos se conservan. El acceso privado sólo se muestra en el archivo local indicado por la entrada.</p><nav aria-label="Casos">']
 parts.extend(f'<a href="#{c["id"]}">{esc(c["id"]+" · "+c["title"])}</a>'for c in cases);parts.append('</nav><h2>Controles ES / EN / DE</h2><table><tr><th>ES</th><th>EN</th><th>DE</th></tr>')
 for row in [('Todos los clientes','All clients','Alle Kunden'),('Renombrar cliente','Rename client','Kunden umbenennen'),('Gestionar infraestructura','Manage infrastructure','Infrastruktur verwalten'),('Editar','Edit','Bearbeiten'),('Cancelar','Cancel','Abbrechen')]:parts.append('<tr>'+''.join('<td>'+esc(s)+'</td>'for s in row)+'</tr>')
 parts.append('</table>')
 for c in cases:parts.append(f'<article id="{c["id"]}"><h2>{esc(c["id"]+" · "+c["title"])}</h2><ol>'+''.join('<li>'+esc(s)+'</li>'for s in c['steps'])+'</ol><p><strong>Esperado:</strong> '+esc(c['expected'])+'</p><p class="note">'+esc(c['limits'])+'</p></article>')
 parts.append('<footer>Fuente: <a href="docs/QA-I04-LOCAL.json">guion estructurado</a>. <a href="docs/PASOS-064-065-CIERRE-VARIANTES-INVENTARIO.md">Resultado técnico y límites</a>. No contiene contraseñas ni ejecuta cambios al abrirse.</footer></body></html>')
 return '\n'.join(parts)+'\n'

def main():
 p=argparse.ArgumentParser();g=p.add_mutually_exclusive_group(required=True);g.add_argument('--write',action='store_true');g.add_argument('--check',action='store_true');a=p.parse_args()
 result=render(json.loads((ROOT/'docs/QA-I04-LOCAL.json').read_text('utf-8')));target=ROOT/'GUIA-QA-I04.html'
 if a.write:target.write_text(result,'utf-8')
 if a.check:assert target.read_text('utf-8')==result,'Guide stale'
 print(json.dumps(dict(valid=True,localCases=8,writesDatabaseOrPersonalResults=False)))
if __name__=='__main__':main()

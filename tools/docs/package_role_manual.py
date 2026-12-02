"""Package the local HTML manual and exactly its reviewed images, not application binaries."""
from pathlib import Path,PurePosixPath
import argparse,hashlib,json,re,zipfile,html
ROOT=Path(__file__).resolve().parents[2];DOC=ROOT/'docs/manual'
digest=lambda b:hashlib.sha256(b).hexdigest()
def files(edition):
 coverage=json.loads((DOC/'COVERAGE.json').read_text('utf-8'));members={}
 for name in ['index.html','COVERAGE.json','README.md']:
  p=DOC/name;members['docs/manual/'+name]=p.read_bytes()
 for item in coverage['images']:
  p=(DOC/item['path']).resolve();assert p.is_relative_to(ROOT)
  data=p.read_bytes();assert digest(data)==item['sha256'];members[p.relative_to(ROOT).as_posix()]=data
 # Edition02 adds a bounded reference tree. Never include old ZIPs, tool caches,
 # symlinks or arbitrary files by recursively packaging the documentation folder.
 reference=DOC/'reference'
 if reference.is_dir():
  expected=['index.html','README.md','COVERAGE-TOTAL.json','analysis-tool.json','surface.json','admin-contracts.json','inventory-contracts.json','shared-contracts.json','windows-surface.json','source/rc9.generated.reference.txt']
  if int(edition)>=3:expected+=['windows-operation-results.json','native20-comparison.json']
  for name in expected:
   p=reference/name;assert p.is_file() and not p.is_symlink(),'reference_missing_or_link'
   assert p.resolve().is_relative_to(ROOT),'reference_outside_root'
   members[p.relative_to(ROOT).as_posix()]=p.read_bytes()
 starter='<!doctype html><html lang="es"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>RackClick · Manual</title><body><main><h1>RackClick · Manual HTML</h1><p>Abre el manual / Open the manual / Handbuch öffnen:</p><ul><li><a href="docs/manual/index.html?lang=es">Español</a></li><li><a href="docs/manual/index.html?lang=en">English</a></li><li><a href="docs/manual/index.html?lang=de">Deutsch</a></li></ul><p>Primero extrae toda la carpeta. Extract the whole folder first. Zuerst den gesamten Ordner entpacken.</p><p>Es documentación; no instala ni inicia RackClick. Documentation only; does not install or start RackClick. Nur Dokumentation; installiert oder startet RackClick nicht.</p></main></body></html>\n'
 members['ABRIR-MANUAL.html']=starter.encode()
 members['LEEME.txt']='RackClick manual HTML EN / DE / ES\n\n1. Extrae todo el ZIP / Extract the whole ZIP / ZIP vollständig entpacken.\n2. Abre ABRIR-MANUAL.html y elige idioma / Open it and choose language / Öffnen und Sprache wählen.\n3. Navega por perfil y usa búsqueda / Choose profile and search / Profil und Suche verwenden.\n\nNo requiere PowerShell para leer. No PowerShell is required to read. Zum Lesen ist kein PowerShell nötig.\nLas imágenes son locales; las referencias técnicas a GitHub requieren Internet. Local images; GitHub source references require Internet. Lokale Bilder; GitHub-Quellen benötigen Internet.\nNo es un instalador ni una actualización. Not an installer or update. Kein Installations- oder Updatepaket.\n'.encode()
 return members
def build(edition,output):
 assert re.fullmatch(r'\d{2}',edition),'edition_invalid';assert not output.exists(),'output_exists'
 members=files(edition);manifest=dict(edition=edition,type='RackClickHtmlManual',applicationInstaller=False,files=[dict(path=p,sha256=digest(data),bytes=len(data)) for p,data in sorted(members.items())])
 members['MANIFEST.json']=(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n').encode()
 output.parent.mkdir(parents=True,exist_ok=True)
 with zipfile.ZipFile(output,'x',compression=zipfile.ZIP_DEFLATED,compresslevel=9) as z:
  for path,data in sorted(members.items()):
   info=zipfile.ZipInfo('RackClick-Manual/'+path,date_time=(2026,12,2,0,0,0));info.compress_type=zipfile.ZIP_DEFLATED;info.external_attr=0o100644<<16;z.writestr(info,data)
 return verify(output)
def verify(archive):
 with zipfile.ZipFile(archive) as z:
  names=z.namelist();assert len(names)==len(set(names));assert not z.testzip()
  for n in names:assert n.startswith('RackClick-Manual/') and '..' not in PurePosixPath(n).parts and '\\' not in n
  m=json.loads(z.read('RackClick-Manual/MANIFEST.json'));assert m['type']=='RackClickHtmlManual' and not m['applicationInstaller']
  expected={'RackClick-Manual/'+x['path'] for x in m['files']}|{'RackClick-Manual/MANIFEST.json'};assert set(names)==expected
  for x in m['files']:
   data=z.read('RackClick-Manual/'+x['path']);assert len(data)==x['bytes'] and digest(data)==x['sha256']
 return dict(valid=True,edition=m['edition'],files=len(names),bytes=archive.stat().st_size,sha256=digest(archive.read_bytes()),applicationInstaller=False)
def main():
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('mode',choices=['build','verify']);p.add_argument('--edition');p.add_argument('--output',type=Path,required=True);a=p.parse_args();r=build(a.edition,a.output) if a.mode=='build' else verify(a.output);print(json.dumps(r));return 0
if __name__=='__main__':raise SystemExit(main())

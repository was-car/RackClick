"""Compare a caller-supplied pinned Online20 ZIP without extracting or running it."""
from pathlib import Path,PurePosixPath
import argparse,hashlib,io,json,zipfile
ROOT=Path(__file__).resolve().parents[2]
TARGET=ROOT/'docs/manual/reference/native20-comparison.json'
digest=lambda b:hashlib.sha256(b).hexdigest()
PIN='2644dc115ed03086a5a1d60b5e6418989350ebaf08942e8c07d81a5bdda813fb'
def checked_members(z,count):
 names=z.namelist()
 if len(names)!=count or len(set(names))!=count or any('..'in PurePosixPath(n).parts or '\\'in n or n.startswith('/')for n in names):raise ValueError('archive_layout_invalid')
 return names
def compare(path):
 raw=path.read_bytes()
 if digest(raw)!=PIN:raise ValueError('online20_pin_invalid')
 with zipfile.ZipFile(io.BytesIO(raw))as outer:
  checked_members(outer,63);launcher=outer.read('RackClick-Windows-Online-20/Install-RackClickOnline.ps1');core=outer.read('RackClick-Windows-Online-20/RackClick-Core20.zip')
  with zipfile.ZipFile(io.BytesIO(core))as z:
   names=checked_members(z,201);source={n.removeprefix('source/'):z.read(n)for n in names if n.startswith('source/')}
 source['tools/windows/online-install20/Install-RackClickOnline.ps1']=launcher
 ref=json.loads((ROOT/'docs/manual/reference/windows-surface.json').read_text('utf-8'));rows=[]
 substitutions={b'@@CORE_SHA@@':b'b514876ed664a6a3ae7b733993e2522a70dc752651865cb7564c0a04cc5f1577',b'@@NATIVE_SHA@@':b'532e966250a0a54e07aac8f3b2812813c7782c9e5872d6f0630b7eae66f53043',b'@@PY_SHA@@':b'38b265fc0612027a126ae54d2485101f041b61893e41ef4f421dee6ac618a99e',b'@@PY_BYTES@@':b'11055461',b'@@RECIPE_SHA@@':b'7b47bf9d6bda91bbbfb6ec1aa177a2c8f2cae14b0db86374fb4008d0c1ea226e'}
 for pin in ref['sourcePins']:
  name=pin['path'];data=(ROOT/name).read_bytes()
  if digest(data)!=pin['sha256']:raise ValueError('current_source_changed:'+name)
  previous=source.get(name);status='source_not_shipped'if previous is None else 'identical'if previous==data else 'different'
  if name=='tools/windows/online-install20/Install-RackClickOnline.ps1':
   instantiated=data
   for token,value in substitutions.items():
    if instantiated.count(token)!=1:raise ValueError('template_token_contract_changed')
    instantiated=instantiated.replace(token,value)
   if instantiated!=launcher:raise ValueError('native_launcher_differs_beyond_pinned_substitutions')
   if digest(core)!=substitutions[b'@@CORE_SHA@@'].decode():raise ValueError('core_pin_invalid')
   status='identical_after_closed_template_substitutions'
  rows.append(dict(path=name,currentSha256=digest(data),nativeSha256=digest(previous)if previous is not None else None,status=status))
 return dict(schemaVersion=1,date='2026-12-02',archive=dict(url=ref['releaseReference']['url'],sha256=PIN,bytes=len(raw),entries=63),coreArchive=dict(sha256=digest(core),bytes=len(core),entries=201),sourceRevision='48a7b97eff4ec817f930d4498312899e739bdd63',comparisons=rows,counts={k:sum(r['status']==k for r in rows)for k in ['identical','identical_after_closed_template_substitutions','different','source_not_shipped']},templateSubstitutions=[dict(token=k.decode(),value=v.decode())for k,v in substitutions.items()],archiveExtractedToDisk=False,productExecuted=False,compiledSourceIdentityClaimed=False,limits=dict(es='Identidad de miembros explícitos, no prueba de ejecución. Las fuentes C# no incluidas pueden corresponder a DLL compiladas; no se demuestra su equivalencia. La identidad de operadores no añade funciones51 al producto48 ni aprueba herramientas internas.',en='Identity of explicit members, not execution evidence. Unshipped C# source may correspond to compiled DLLs; equivalence is not proved. Operator identity does not add source51 features to product48 or approve internal tools.',de='Identität ausdrücklicher Mitglieder, kein Ausführungsbeleg. Nicht enthaltene C#-Quellen können kompilierten DLLs entsprechen; Gleichheit ist nicht belegt. Operatoridentität ergänzt Produkt48 nicht um Funktionen51 und gibt interne Werkzeuge nicht frei.'))
def main():
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--archive',type=Path,required=True);g=p.add_mutually_exclusive_group(required=True);g.add_argument('--write',action='store_true');g.add_argument('--check',action='store_true');a=p.parse_args();d=compare(a.archive);raw=(json.dumps(d,ensure_ascii=False,indent=2)+'\n').encode()
 if a.write:TARGET.write_bytes(raw)
 elif not TARGET.is_file()or TARGET.read_bytes()!=raw:raise ValueError('native20_comparison_stale')
 print(json.dumps(dict(result='PASS',counts=d['counts'],productExecuted=False,archiveExtractedToDisk=False)))
if __name__=='__main__':main()

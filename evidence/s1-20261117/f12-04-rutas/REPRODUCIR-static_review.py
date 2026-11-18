from pathlib import Path
import json,hashlib,shutil,subprocess,os
T=Path(r'C:\RackClick_SVR\.local\f1204-20261117');ROOT=T.parents[1];R=ROOT/'.local/github-installable-20261112/worktree';C=ROOT/'.local/f1201-20261116/candidate';E=R/'evidence/s1-20261117/f12-04-rutas'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def write(p,v):p.write_text(json.dumps(v,ensure_ascii=False,indent=2)+'\n','utf-8')
inv=json.loads((T/'sql-interpolation-inventory.json').read_text());groups={}
for x in inv:groups.setdefault(x['file'],[]).append(x['line'])
classifications={
'AdminAudit.cs':'Filtros/seek literales; GUID/actor/límite parametrizados; RequireSecurity antes de resolver cursor.',
'AdminAuditAdministrativeDetail.cs':'eligible es const action-list/shape; id/house parámetros; JSON privado proyectado y validado.',
'AdminAuditDetail.cs':'eligible const y proyección acotada; evento por id/house parámetros y RequireSecurity.',
'AdminGroupWrites.cs':'table por bool interno customerGroup: customer_group/user_group; nombre/id/house parámetros.',
'InventoryChangeDetails.cs':'Entity y Shape reciben nombres literales; kind restringido a site/building/room/rack; valores de usuario nunca son expresiones SQL.',
'InventoryChanges.cs':'ChangeText/ChangeData con wrapper y campos literales internos, límites constantes; revisión/cursor/tenant parámetros.',
'InventoryDataAdministration.cs':'arrays tables y mapping(Collection,Table,Fields) literales; rows como parámetro jsonb; no SQL/identificador desde archivo.',
'InventoryImpact.cs':'tuplas literales de cuatro tablas; GUID arrays y ámbito parámetros.',
'InventoryStore.cs':'Collection con tablas/columnas/order literales; Hierarchy sólo alcanzada por Apply switch cerrado; parentColumn por switch; nombres/properties/ids parámetros.',
'MfaGraceEnforcement.cs':'fragmentos const de política/sesión; usuario/house/caducidad parametrizados.',
'PostgresStore.cs':'MfaSessionAllowedSql const; las interpolaciones de advisory lock son valores key parametrizados, no SQL.',
'PrivateDeviceTemplates.cs':'Row llamado con tablas literales; Capture cerrado; advisory keys parametrizados; dueño y cliente revalidados.',
'RecoveryAdministrator.cs':'CLI privilegiada fuera de HTTP; ParseDatabase rc_db_ +32hex validado; owner/UUID/marker ligados; interpolación de marker/owner no es SQL externo.',
'SharedDeviceTemplates.cs':'coincidencias de advisory keys parametrizados, no identificadores SQL; ámbito/actor comprobados.',
'UserCatalogFavorites.cs':'advisory keys parametrizados; presetKeys DTO cerrado contra catálogo.',
'UserCategoryColors.cs':'advisory keys parametrizados; valores pasan como parámetros.',
'UserPortColors.cs':'advisory keys parametrizados; valores pasan como parámetros.',
'UserPreferences.cs':'column sólo language/theme tras contrato cerrado; value/owner/house/revision parámetros; lockkeys no son SQL.'}
assert len(groups)==len(classifications)==18
write(E/'SQL-INVENTARIO.json',dict(schemaVersion=1,method='Búsqueda heurística de interpolaciones con vocabulario SQL; inventario de sitios para revisión manual, no análisis completo de taint.',matches=len(inv),files=[dict(path=k,sha256=sha(R/k),lines=v,disposition=classifications[Path(k).name])for k,v in sorted(groups.items())],limitation='No encuentra por sí solo todas las concatenaciones; revisión por ruta y contratos + negativos ejecutados complementan. No se afirma SAST exhaustivo.'))
scan=T/'source-scan';scan.mkdir();paths=[]
for directory in ['development/server/src/RackClick.Server','development/server/src/RackClick.Domain','development/server/database','development/frontend/src']:
 for p in sorted((R/directory).rglob('*')):
  if not p.is_file()or any(x in ['bin','obj','node_modules']for x in p.relative_to(R/directory).parts):continue
  if p.suffix.lower()not in ['.cs','.sql','.json','.js','.jsx','.mjs','.css','.svg','.csproj']:continue
  paths.append((p,p.relative_to(R).as_posix()))
for p in sorted((C/'application/frontend').rglob('*')):
 if p.is_file()and p.suffix in ['.js','.css','.html','.json','.svg','.txt']:paths.append((p,'candidate/frontend/'+p.relative_to(C/'application/frontend').as_posix()))
for p,n in paths:q=scan/n;q.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(p,q)
env=os.environ.copy()
for k in list(env):
 if k.startswith('GITLEAKS_CONFIG'):env.pop(k,None)
report=T/'source-secrets.private.json'
with (T/'source-scan.private.log').open('wb')as log:rc=subprocess.run([str(ROOT/'.local/security-tools/gitleaks/8.30.1/gitleaks.exe'),'dir',str(scan),'--no-banner','--redact','--report-format','json','--report-path',str(report),'--exit-code','10'],env=env,stdout=log,stderr=subprocess.STDOUT,creationflags=subprocess.CREATE_NO_WINDOW).returncode
assert rc in [0,10],('incomplete_scan',rc)
findings=json.loads(report.read_text());safe=[dict(rule=x['RuleID'],file=str(Path(x['File']).relative_to(scan)),line=x['StartLine'])for x in findings]
write(T/'source-scan-manifest.json',[dict(path=n,sha256=sha(p))for p,n in paths])
write(E/'BUSQUEDAS.json',dict(schemaVersion=1,tool='gitleaks8.30.1 dir --redact (config incorporada)',files=len(paths),exitCode=rc,findings=safe,sourceTree='worktree candidato; fuentes de producción y frontend congelado',excluded=['.local','credenciales','logs/binlogs','historial Git','VM','dumps','tests y fixtures'],sqlHeuristic=dict(matches=len(inv),files=len(groups),manuallyClassified=True),limitation='Búsqueda de patrones complementaria; cero coincidencias no demuestra ausencia universal de secretos ni sustituye contratos/pruebas negativas. No se reaudita el antecedente F01 archivado.'))
print(json.dumps(dict(sourceScanned=len(paths),findings=safe,sqlMatches=len(inv),sqlFiles=len(groups))))

"""Build the read-only, file:// reference from reviewed source contracts.

No product imports/execution, HTTP calls, secrets or generated coverage credits.
"""
from pathlib import Path
import argparse,base64,hashlib,html,json,re
ROOT=Path(__file__).resolve().parents[2]
DOC=ROOT/'docs/manual/reference'
LANGS=('es','en','de')
sha=lambda b:hashlib.sha256(b).hexdigest()
def load(name):return json.loads((DOC/name).read_text('utf-8-sig'))
def all_contracts():
    contracts=[]
    for name in ('admin-contracts.json','inventory-contracts.json','shared-contracts.json'):
        value=load(name)
        for c in value['contracts']:
            c={**c,'group':name.removesuffix('-contracts.json')}
            c['id']=re.sub('[^a-zA-Z0-9_-]','-',c['group']+'-'+c['module'])
            contracts.append(c)
    return contracts
def source_bytes(path):
    p=ROOT/path
    if path=='development/frontend/generated/rc9.jsx':p=DOC/'source/rc9.generated.reference.txt'
    if not p.is_file():raise ValueError('source_missing:'+path)
    return p.read_bytes()
def require_bound(coverage):
    if coverage['unbound']or coverage['pendingClassifications']or any(v['unbound']for v in coverage['dynamicDomains'].values()):
        raise ValueError('documentation_binding_incomplete')
def build():
    surface=load('surface.json');contracts=all_contracts();windows=load('windows-surface.json')
    chapters={c['id'] for f in (ROOT/'docs/manual/content').glob('*.json')for c in json.loads(f.read_text('utf-8-sig')).get('chapters',[])}
    supplemental=[]
    if (DOC/'windows-operation-results.json').is_file():
        op=load('windows-operation-results.json')
        for pin in op['sourcePins']:
            if sha(source_bytes(pin['path']))!=pin['sha256']:raise ValueError('operator_source_changed:'+pin['path'])
        action_ids={e['id']for e in windows['actions']};state_ids={e['id']for e in windows['states']}
        if len({e['id']for e in op['results']})!=len(op['results']):raise ValueError('operator_result_duplicate_id')
        op_sources={pin['path']for pin in op['sourcePins']}
        for e in op['results']:
            if set(e.get('actionIds',[]))-action_ids or set(e.get('stateIds',[]))-state_ids:raise ValueError('operator_result_link_unknown:'+e['id'])
            for key in ['label','channel','meaning','resolution','safeRetry','evidenceRequired','doesNotProve']:
                if not all(e.get(key,{}).get(l)for l in LANGS):raise ValueError('operator_translation_missing:'+e['id']+':'+key)
            if set(e.get('chapters',[]))-chapters:raise ValueError('operator_chapter_unknown:'+e['id'])
            for ref in e.get('references',[])+[dict(source=e['source'],line=e['line'])]:
                if ref['source']not in op_sources or not isinstance(ref['line'],int)or not 1<=ref['line']<=len(source_bytes(ref['source']).splitlines()):raise ValueError('operator_reference_invalid:'+e['id'])
        windows['operatorResults']=op['results'];supplemental=op['sourcePins']
    if (DOC/'native20-comparison.json').is_file():
        comparison=load('native20-comparison.json')
        for row in comparison['comparisons']:
            if sha(source_bytes(row['path']))!=row['currentSha256']:raise ValueError('native_comparison_source_changed:'+row['path'])
        windows['nativeComparison']=[dict(id='online20-members',label=dict(es='Qué fuentes coinciden con el paquete Online20 fijado',en='Which sources match the pinned Online20 package',de='Welche Quellen zum festgelegten Online20-Paket passen'),meaning=dict(es='13 miembros son idénticos; el lanzador coincide tras5sustituciones cerradas de empaquetado.17 fuentes no están incluidas como código fuente. No se deduce ausencia de DLL o de función.',en='13members are identical; launcher matches after5closed packaging substitutions.17sources are not shipped as source code. This does not imply missing DLLs or functionality.',de='13Mitglieder sind identisch; Starter passt nach5festgelegten Paket-Ersetzungen.17Quellen werden nicht als Quellcode geliefert. Fehlende DLLs/Funktionen werden nicht abgeleitet.'),result=comparison['limits'],comparison=comparison)]
    nodes={n['id']:n for n in surface['nodes']}
    fs=surface['fieldSchemas']
    # Expanded factory descriptors retain a definition/call-site id as well as an
    # instanceId. Both come from the frozen AST; neither is an invented UI field.
    extra_domains={'fieldDescriptorIds':{x['id']for x in fs['fieldDescriptors']+fs['fieldInstances']},'fieldInstanceIds':{x['instanceId']for x in fs['fieldInstances']},'controlFactoryCallIds':{x['id']for x in fs['controlFactoryCalls']},'operationDefinitionIds':{x['id']for x in fs['operationDefinitions']}}
    extra_bound={k:{}for k in extra_domains}
    refs={};errors=[]
    chapters={c['id'] for f in (ROOT/'docs/manual/content').glob('*.json')for c in json.loads(f.read_text('utf-8-sig')).get('chapters',[])}
    for c in contracts:
        for prop in ('title','where','purpose','permissions'):
            if not isinstance(c.get(prop),dict) or not all(c[prop].get(l)for l in LANGS):errors.append(c['id']+':'+prop)
        if set(c.get('chapters',[]))-chapters:errors.append(c['id']+':chapter')
        for kind in ('fields','actions','states'):
            for i,e in enumerate(c.get(kind,[])):
                ident=c['id']+'-'+kind+'-'+str(i);e['id']=ident
                for site in e.get('sourceSites',[]):
                    if site not in nodes:errors.append('unknown-site:'+site)
                    else:refs.setdefault(site,[]).append(dict(contract=c['id'],entry=ident,kind=kind,key=e.get('key')))
                for domain,valid_ids in extra_domains.items():
                    for site in e.get(domain,[]):
                        if site not in valid_ids:errors.append('unknown-'+domain+':'+site)
                        else:extra_bound[domain].setdefault(site,[]).append(dict(contract=c['id'],entry=ident,key=e.get('key')))
                for prop in ({'fields':['meaning','validation','invalid'],'actions':['meaning','result','failure','cancellation'],'states':['meaning','response']}[kind]):
                    if not isinstance(e.get(prop),dict) or not all(e[prop].get(l)for l in LANGS):errors.append(ident+':'+prop)
    pins=[]
    for f in surface['files']:
        data=source_bytes(f.get('path',f.get('source','')))
        if sha(data)!=f['sha256']:errors.append('source_changed:'+f.get('path',f.get('source','')))
        pins.append(dict(path=f.get('path',f.get('source')),sha256=sha(data),bytes=len(data)))
    if errors:raise ValueError(json.dumps(errors,ensure_ascii=False))
    classifications=[]
    for name in ('admin-contracts.json','inventory-contracts.json','shared-contracts.json'):
        classifications+=load(name).get('classifications',[])
    by_class={e.get('sourceSite'):e for e in classifications}
    for e in classifications:
        domain=e.get('domain')
        if domain and (domain not in extra_domains or e['sourceSite']not in extra_domains[domain]):
            raise ValueError('unknown-classification:'+e['sourceSite'])
        if not domain and e.get('sourceSite')not in nodes:
            raise ValueError('unknown-classification:'+str(e.get('sourceSite')))
        if not e.get('classification')or not isinstance(e.get('reason'),dict)or not all(e['reason'].get(l)for l in LANGS):
            raise ValueError('classification_reason_missing:'+str(e.get('sourceSite')))
    unbound=[dict(id=n['id'],category=n['category'],source=n['source'],component=n.get('component'))for n in nodes.values()if n['id']not in refs and n['id']not in by_class]
    pending=[e for e in classifications if 'needs-' in e.get('classification','')]
    coverage=dict(schemaVersion=1,date='2026-12-02',scope='source51 / documented Windows protocols; not runtime test coverage',languages=list(LANGS),sourceFileCount=len(pins),sourcePins=pins,sourceNodeCount=len(nodes),boundNodeCount=len(refs),classifiedNodeCount=len([n for n in nodes if n in by_class and n not in refs]),unbound=unbound,pendingClassifications=pending,contractCount=len(contracts),entryCounts={k:sum(len(c.get(k,[]))for c in contracts)for k in ('fields','actions','states')},bindings=refs,independentReviewAccepted=False,totalCoverageClaimed=False,coverageNote='Counts alone do not establish completeness. Source-derived message/descriptor and semantic review gates are explicit; unresolved items remain open.')
    coverage['dynamicDomains']={k:dict(total=len(v),bound=len(extra_bound[k]),classified=len({e['sourceSite']for e in classifications if e.get('domain')==k and e['sourceSite']not in extra_bound[k]}),unbound=sorted(v-set(extra_bound[k])-{e['sourceSite']for e in classifications if e.get('domain')==k}))for k,v in extra_domains.items()}
    coverage['messageCatalogue']=surface['userText']['counts']
    coverage['operatorResultCount']=len(windows.get('operatorResults',[]))
    coverage['operatorResultSourceCount']=len(supplemental)
    coverage['nativeComparisonAvailable']='nativeComparison'in windows
    payload=dict(productBaseline=surface['productBaseline'],contracts=contracts,windows=windows,nodes=list(nodes.values()),coverage=coverage,classifications=classifications,fieldSchemas=surface.get('fieldSchemas'),userText=surface.get('userText'),feedbackRouters=surface.get('feedbackRouters'))
    raw=json.dumps(payload,ensure_ascii=False,separators=(',',':')).replace('<','\\u003c').replace('>','\\u003e').replace('&','\\u0026')
    css=Path(__file__).with_name('total_reference.css').read_text('utf-8')
    js=Path(__file__).with_name('total_reference.js').read_text('utf-8')
    h=lambda t:base64.b64encode(hashlib.sha256(t.encode()).digest()).decode()
    page='''<!doctype html><html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><meta name="referrer" content="no-referrer"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src 'self' data:; style-src 'sha256-'''+h(css)+''' '; script-src 'sha256-'''+h(js)+''' '; connect-src 'none'; base-uri 'none'; form-action 'none'"><title>RackClick · Referencia de controles / Control reference / Bedienreferenz</title><style>'''+css+'''</style></head><body><a class="skip" href="#content">Contenido / Content / Inhalt</a><header><a href="../index.html">RackClick · Manual</a><label>Idioma / Language / Sprache <select id="language"><option value="es">Español</option><option value="en">English</option><option value="de">Deutsch</option></select></label><button id="print" type="button">Imprimir / Print / Drucken</button></header><main id="content"><h1 id="title"></h1><p id="intro"></p><p id="limit" class="notice"></p><nav class="tools"><label><span id="search-label"></span><input id="search" type="search" autocomplete="off" spellcheck="false"></label><label><span id="area-label"></span><select id="area"><option value="all">Todo / All / Alles</option><option value="admin">Administración / Administration</option><option value="inventory">Inventario / Inventory / Inventar</option><option value="shared">Navegación / Navigation</option><option value="windows">Windows / CLI</option><option value="messages">Mensajes / Messages / Meldungen</option></select></label><button id="clear" type="button"></button></nav><p id="count" role="status" aria-live="polite"></p><div class="layout"><nav id="contents" aria-label="Reference index"></nav><section id="cards" aria-label="Reference entries"></section></div><section id="coverage"><h2 id="coverage-title"></h2><pre id="coverage-summary"></pre><p><a href="COVERAGE-TOTAL.json">COVERAGE-TOTAL.json</a> · <a href="surface.json">AST surface</a></p></section></main><script id="reference-data" type="application/json">'''+raw+'''</script><script>'''+js+'''</script></body></html>\n'''
    # No extra whitespace may be included inside the CSP hash tokens.
    page=page.replace(h(css)+" '",h(css)+"'").replace(h(js)+" '",h(js)+"'")
    return {'index.html':page.encode(),'COVERAGE-TOTAL.json':(json.dumps(coverage,ensure_ascii=False,indent=2)+'\n').encode()}
def main():
    p=argparse.ArgumentParser(description=__doc__);g=p.add_mutually_exclusive_group(required=True);g.add_argument('--write',action='store_true');g.add_argument('--check',action='store_true');p.add_argument('--require-bound',action='store_true');a=p.parse_args();out=build();different=[]
    if a.require_bound:require_bound(json.loads(out['COVERAGE-TOTAL.json']))
    for name,data in out.items():
        f=DOC/name
        if a.write:f.write_bytes(data)
        elif not f.is_file()or f.read_bytes()!=data:different.append(name)
    c=json.loads(out['COVERAGE-TOTAL.json']);print(json.dumps(dict(valid=not different,contracts=c['contractCount'],entries=c['entryCounts'],bound=c['boundNodeCount'],unbound=len(c['unbound']),pending=len(c['pendingClassifications']),totalCoverageClaimed=False,different=different)));return int(bool(different))
if __name__=='__main__':raise SystemExit(main())

"""Read-only validation of QA guide/catalogue and reused launcher bindings."""
import copy
import hashlib
import json
from datetime import datetime, timezone
from html.parser import HTMLParser
from pathlib import Path

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
R = ROOT / '.local/github-installable-20261112/worktree'
checks = []


def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()


def check(label, assertion, **detail):
    assert assertion, label
    checks.append(dict(label=label, result='PASS', **detail))


class Guide(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.active = []
        self.articles = {}
        self.current = None

    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if tag in {'script', 'img', 'svg', 'iframe', 'object', 'embed', 'form'} or any(k.lower().startswith('on') for k in values):
            self.active.append((tag, attrs))
        if tag == 'article':
            self.current = values['id']
            self.articles[self.current] = ''

    def handle_data(self, data):
        if self.current is not None: self.articles[self.current] += data

    def handle_endtag(self, tag):
        if tag == 'article': self.current = None


guide = json.loads((ROOT / 'docs/QA-I05-LOCAL.json').read_text('utf-8-sig'))
check('Guide explicitly bound to lab49 and reused I04 entry with no manual adoption',
      guide['candidateSchema'] == 49 and guide['entry'] == 'ABRIR-QA-I04.cmd' and not guide['manualWascarAcceptance'])
check('Five scoped manual cases', [c['id'] for c in guide['cases']] == [f'I05-QA-0{n}' for n in range(1, 6)])
parsed = Guide()
parsed.feed((ROOT / 'GUIA-QA-I05.html').read_text('utf-8-sig'))
check('Guide passive and contains exactly five matching articles', not parsed.active
      and set(parsed.articles) == {c['id'] for c in guide['cases']})
for case in guide['cases']:
    text = parsed.articles[case['id']]
    check('HTML contains all structured steps and expected text ' + case['id'],
          all(value in text for value in [case['title'], case['expected'], *case['steps']]))
check('Guide and HTML exact in ROOT/R', all(sha(ROOT / p) == sha(R / p) for p in ['docs/QA-I05-LOCAL.json', 'GUIA-QA-I05.html']))

for name, directory in [('ROOT', ROOT), ('R', R)]:
    previous = json.loads((ROOT / f'.local/i05-6671-20261201/qa-before-{name}.json').read_text('utf-8-sig'))
    current = json.loads((directory / 'docs/QA-CASOS-WASCAR.json').read_text('utf-8-sig'))
    old = {c['id']: c for c in previous['cases']}
    new = {c['id']: c for c in current['cases']}
    check(name + ' catalogue190 to195 unique entries', len(old) == 190 and len(new) == len(current['cases']) == 195)
    check(name + ' first189 catalogue entries exact', all(old[k] == new[k] for k in old if k != 'QA-190'))
    check(name + ' all prior feature states exact', all(old[k]['feature'] == new[k]['feature'] for k in old))
    repaired = copy.deepcopy(old['QA-190'])
    repaired['steps'] = [s.replace('pulsa Abrir.', 'pulsa su nombre.') for s in repaired['steps']]
    check(name + ' QA190 only nonexistent button wording repaired', new['QA-190'] == repaired)
    for number, case in enumerate(guide['cases'], 191):
        c = new[f'QA-{number}']
        check(name + ' scoped new case binding ' + c['id'], c['feature'] == 'planned' and c['title'] == case['title']
              and c['expected'] == case['expected'] and c['steps'][1:] == case['steps']
              and c['localGuide'] == 'GUIA-QA-I05.html')

entry = json.loads((ROOT / 'evidence/s1-20261130/i04-064-065/ENTRADA-VERIFICADA.json').read_text('utf-8-sig'))
check('Reused entry code and five pinned sources exact in ROOT/R', len(entry['sourcePins']) == 5
      and all(sha(ROOT / row['path']) == row['sha256'] == sha(R / row['path']) for row in entry['sourcePins']))
check('Inherited real start/GUI/restart and four roles attributed only to I04 receipt',
      entry['result'] == 'PASS' and entry['fourAccountRolesVerified'] and entry['sameCandidate77']
      and entry['dataPreserved'] and entry['stopped'] and entry['realHeadlessLoginNavigationAndRestart'])

result = dict(result='PASS', utc=datetime.now(timezone.utc).isoformat(), checks=len(checks),
              executedBy='independent reviewer; no launcher invocation', launcherExecuted=False,
              checksDetail=checks, sourceGuideSha256=sha(ROOT / 'docs/QA-I05-LOCAL.json'),
              sourceHtmlSha256=sha(ROOT / 'GUIA-QA-I05.html'))
(OUT / 'QA-VINCULOS-REVISOR.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', 'utf-8')
print(json.dumps({k:v for k,v in result.items() if k != 'checksDetail'}, ensure_ascii=False))

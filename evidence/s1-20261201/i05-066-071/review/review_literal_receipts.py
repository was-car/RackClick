"""Independent parsing of the author's public downloaded bytes, not a GUI rerun."""
import ast
import base64
import csv
import hashlib
import io
import json
from datetime import datetime, timezone
from html.parser import HTMLParser
from pathlib import Path

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
R = ROOT / '.local/github-installable-20261112/worktree'
PUBLIC = OUT.parent / 'literal69'
checks = []


def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()


def check(label, assertion):
    assert assertion, label
    checks.append(dict(label=label, result='PASS'))


class Parsed(HTMLParser):
    def __init__(self):
        super().__init__(convert_charrefs=True)
        self.lang = None
        self.active = []
        self.rows = []
        self.row = None
        self.cell = None
        self.headings = []
        self.heading = None

    def handle_starttag(self, tag, attrs):
        values = dict(attrs)
        if tag == 'html': self.lang = values.get('lang')
        if tag in {'script', 'img', 'svg', 'iframe', 'object', 'embed', 'form', 'link'} or any(k.lower().startswith('on') for k in values):
            self.active.append((tag, attrs))
        if 'data-report-row' in values:
            assert self.row is None
            self.row = dict(kind=values['data-report-row'], id=values.get('data-id'), cells=[], text='')
        if self.row is not None and tag in {'td', 'th'}:
            self.cell = ''
        if tag == 'h2': self.heading = ''

    def handle_data(self, data):
        if self.row is not None: self.row['text'] += data
        if self.cell is not None: self.cell += data
        if self.heading is not None: self.heading += data

    def handle_endtag(self, tag):
        if tag in {'td', 'th'} and self.cell is not None:
            self.row['cells'].append(self.cell)
            self.cell = None
        if tag == 'tr' and self.row is not None:
            self.rows.append(self.row)
            self.row = None
        if tag == 'h2' and self.heading is not None:
            self.headings.append(self.heading)
            self.heading = None


frozen_source = PUBLIC / 'test-sources/test_i05_cable_literal_gui.py'
tree = ast.parse(frozen_source.read_text('utf-8-sig'))
constants = {n.targets[0].id: ast.literal_eval(n.value) for n in tree.body
             if isinstance(n, ast.Assign) and len(n.targets) == 1 and isinstance(n.targets[0], ast.Name)
             and n.targets[0].id in {'NOTE', 'LABEL_A', 'LABEL_B'}}
record = json.loads((PUBLIC / 'result.json').read_text('utf-8-sig'))
expected = json.loads((PUBLIC / 'expected-project.json').read_text('utf-8-sig'))
reports = json.loads((PUBLIC / 'downloaded-reports.json').read_text('utf-8-sig'))
original = next(c for c in expected['connections'] if c['note'] == constants['NOTE'])
check('Author receipt successful with shut down lab/processes and stable inputs', record['result'] == 'PASS' and record['labStopped'] and record['serversStopped'] and record['testInputsUnchanged'])
check('Public frozen test sources match current ROOT and R', all(
    sha(PUBLIC / 'test-sources' / Path(p).name) == d == sha(ROOT / p) == sha(R / p)
    for p, d in record['inputs'].items() if Path(p).name in {'test_i05_cable_literal_gui.py', 'browser-i05-cable-literal.mjs'}))
check('Exactly promised report scope', len(reports) == 4 and len(record['reportReceipts']) == 4)

for result in reports:
    report = result['report']
    name = report['filename']
    raw = (PUBLIC / 'downloads' / name).read_bytes()
    check('Download bytes exact ' + name, raw == base64.b64decode(report['contentBase64'])
          and len(raw) == report['byteLength'] and sha(PUBLIC / 'downloads' / name) == report['sha256'])
    if name.endswith('.csv'):
        check('CSV BOM present', raw.startswith(b'\xef\xbb\xbf'))
        rows = list(csv.DictReader(io.StringIO(raw.decode('utf-8-sig'), newline='')))
        cable = next(c for c in rows if c['connection_id'] == original['id'])
        check('CSV three cable IDs exact', len(rows) == 3 and {c['connection_id'] for c in rows} == {c['id'] for c in expected['connections']})
        check('CSV note/color/endpoints/literal labels and formula encoding exact',
              cable['note'] == constants['NOTE'] and cable['color'] == '#12ab34'
              and cable['from_port_id'] == original['fromPortId'] and cable['to_port_id'] == original['toPortId']
              and cable['from_label'] == "'" + constants['LABEL_A'] and cable['to_label'] == "'" + constants['LABEL_B'])
    else:
        parser = Parsed()
        parser.feed(raw.decode('utf-8'))
        check('Passive HTML exact language/row count ' + report['language'], parser.lang == report['language']
              and not parser.active and len(parser.rows) == report['rowCount'] == 19)
        connections = {row['id']: row for row in parser.rows if row['kind'] == 'connection'}
        ports = {row['id']: row for row in parser.rows if row['kind'] == 'port'}
        cable = connections[original['id']]['cells']
        check('HTML all cable IDs and literal attributes exact ' + report['language'],
              set(connections) == {c['id'] for c in expected['connections']} and cable[3] == constants['NOTE']
              and constants['LABEL_A'] in cable[1] and constants['LABEL_B'] in cable[2]
              and original['fromPortId'] in cable[1] and original['toPortId'] in cable[2] and '#12ab34' in cable[4]
              and constants['LABEL_A'] in ports[original['fromPortId']]['text']
              and constants['LABEL_B'] in ports[original['toPortId']]['text'])
        check('HTML translated heading exact ' + report['language'],
              {'en': 'Connections', 'de': 'Verbindungen', 'es': 'Conexiones'}[report['language']] in parser.headings)

result = dict(result='PASS', utc=datetime.now(timezone.utc).isoformat(), checks=len(checks),
              executedBy='independent reviewer; parsing public author downloads',
              postgresExecuted=False, browserExecuted=False, buildExecuted=False,
              checksDetail=checks, sourceReceiptSha256=sha(PUBLIC / 'result.json'))
(OUT / 'LITERALIDAD-BYTES-REVISOR.json').write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n', 'utf-8')
print(json.dumps({k: v for k, v in result.items() if k != 'checksDetail'}, ensure_ascii=False))

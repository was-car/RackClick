"""Persistent isolated I06 schema50 laboratory; no installer or existing QA access."""
from pathlib import Path
import argparse
import hashlib
import importlib.util
import json
import os
import re
import secrets
import shutil
import subprocess
import sys
import uuid

ENTRY = Path(__file__).resolve()
SOURCE = ENTRY.parents[2]
# This task's explicit native toolchain/laboratory root, independent of source clone.
ROOT = Path('C:/RackClick_SVR').resolve()
HOME = ROOT / '.local/qa-i06-7276'
POINTER = HOME / 'current.json'
SCOPE = 'i06-072-076-schema50-20261201'
PROFILE = 'i06-7276'
MANIFEST_SHA = '120919074a8b8591f16e3676d68838808bbc979183426edbcb9a3eff5fc1acb7'
DLL_SHA = 'e66b56d22ee7bec817474ca20a4951b8f3daf099972e63439ed47555737de3f2'
FRONT_SHA = '5294fd87a263ec700a4901466535070f270b0db943f69997a62985cb128f4c0e'
CANDIDATE = ROOT / '.local/i06-7276-20261201/candidate50-i06'
EDGE = Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
sys.path.insert(0, str(SOURCE / 'tools/windows'))
sys.path.insert(0, str(SOURCE / 'development/server/tests'))


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def home_identity():
    if HOME.resolve() != (ROOT / '.local/qa-i06-7276').resolve() or POINTER.resolve() != (HOME / 'current.json').resolve():
        raise RuntimeError('I06 home identity mismatch; refusing foreign QA')


def safe_directory(value):
    path = Path(value).resolve()
    if path.parent != (ROOT / '.local/labs').resolve() or not re.fullmatch(r'manual-qa-i06-[0-9a-f]{32}', path.name):
        raise RuntimeError('Invalid I06 directory; refusing foreign QA before reading credentials')
    return path


def verify_candidate(path):
    path = Path(path).resolve()
    manifest_path = path / 'CANDIDATE.json'
    if sha(manifest_path) != MANIFEST_SHA:
        raise RuntimeError('I06 candidate manifest mismatch')
    manifest = json.loads(manifest_path.read_text(encoding='utf-8'))
    records = manifest['files']
    paths = [record['path'] for record in records]
    if len(paths) != 78 or len(set(paths)) != 78 or manifest['schema'] != 50:
        raise RuntimeError('Invalid I06 candidate file set')
    actual = {p.relative_to(path).as_posix() for p in path.rglob('*') if p.is_file()}
    if actual != set(paths) | {'CANDIDATE.json'}:
        raise RuntimeError('I06 candidate file set mismatch')
    for record in records:
        target = (path / record['path']).resolve()
        if not target.is_relative_to(path) or sha(target) != record['sha256']:
            raise RuntimeError('I06 frozen artifact mismatch')
    if sha(path / 'server/RackClick.Server.dll') != DLL_SHA or sha(path / 'frontend/app.js') != FRONT_SHA:
        raise RuntimeError('I06 frozen entry artifact mismatch')
    return records


def validate_config(directory, cfg):
    home_identity()
    if safe_directory(directory) != directory.resolve():
        raise RuntimeError('I06 directory identity mismatch')
    if cfg.get('i06Scope') != SCOPE:
        raise RuntimeError('I06 scope mismatch')
    if cfg.get('profile') != PROFILE or cfg.get('host') != '127.0.0.1' or cfg.get('directory') != str(directory):
        raise RuntimeError('I06 profile identity mismatch')
    for key in ('webPort', 'pgPort'):
        if type(cfg.get(key)) is not int or not 1024 <= cfg[key] <= 65535:
            raise RuntimeError('I06 loopback port invalid')
    if cfg.get('origin') != f'http://127.0.0.1:{cfg["webPort"]}':
        raise RuntimeError('I06 origin identity mismatch')
    if not re.fullmatch(r'rc_db_[0-9a-f]{32}', cfg.get('database', '')):
        raise RuntimeError('I06 database identity mismatch')
    if cfg.get('dllSha256') != DLL_SHA or cfg.get('bundleSha256') != FRONT_SHA or cfg.get('manifestSha256') != MANIFEST_SHA:
        raise RuntimeError('I06 configured artifact pins mismatch')
    expected_artifact = directory / 'versions/candidate50'
    if Path(cfg.get('artifactDirectory', '')).resolve() != expected_artifact.resolve():
        raise RuntimeError('I06 artifact directory mismatch')
    # Never permit another DB/endpoint through an edited runtime connection.
    parts = dict(part.split('=', 1) for part in cfg.get('connection', '').split(';') if '=' in part)
    suffix = cfg['database'][6:]
    if (parts.get('Host') != '127.0.0.1' or parts.get('Port') != str(cfg['pgPort'])
            or parts.get('Database') != cfg['database'] or parts.get('Username') != 'rc_runtime_' + suffix):
        raise RuntimeError('I06 restricted runtime identity mismatch')


def load():
    home_identity()
    pointer = json.loads(POINTER.read_text(encoding='utf-8'))
    directory = safe_directory(pointer['directory'])
    if pointer.get('i06Scope') != SCOPE:
        raise RuntimeError('I06 pointer scope mismatch; refusing credentials')
    cfg = json.loads((directory / 'manual-qa.json').read_text(encoding='utf-8'))
    validate_config(directory, cfg)
    artifact_directory(directory, cfg)
    return directory, cfg


def artifact_directory(directory, cfg, verify=True):
    validate_config(directory, cfg)
    result = directory / 'versions/candidate50'
    # All actions, including status/stop, reject a changed frozen candidate.
    verify_candidate(result)
    return result


def configure(profile):
    if profile != 'manual':
        raise RuntimeError('Unsupported I06 profile')
    home_identity()
    base = _base
    base.HOME, base.POINTER, base.PROFILE = HOME, POINTER, PROFILE


def toolchain_setup():
    import pg_support as pg
    pg.WORKSPACE = ROOT
    pg.SERVER_ROOT = SOURCE / 'development/server'
    pg.DEFAULT_DLL = CANDIDATE / 'server/RackClick.Server.dll'
    return pg


def prepare():
    home_identity()
    if POINTER.exists():
        return load()
    verify_candidate(CANDIDATE)
    pg = toolchain_setup()
    from test_i03_group_role_matrix import MatrixLab
    from test_room_device_move_gui import fixture
    from pg_support import Client
    lab = MatrixLab('manual-qa-i06')
    directory = safe_directory(lab.directory)
    artifacts = directory / 'versions/candidate50'
    shutil.copytree(CANDIDATE, artifacts)  # refuses existing destination, never updates it
    verify_candidate(artifacts)
    passwords = {}
    try:
        lab.start()
        database = lab.create_database('persistent-i06-7276')
        ids, password = fixture(lab, database, artifacts / 'server/RackClick.Server.dll')
        passwords['move-admin'] = password
        house, admin = ids['house'], ids['admin']
        second_group = secrets.token_hex(16)
        # All SQL literals are closed fixture values/new generated UUIDs. No user input.
        statements = [
            f"DELETE FROM user_group_member WHERE user_id='{ids['outsider']}';",
            f"DELETE FROM app_user WHERE id='{ids['outsider']}';",
            f"UPDATE app_user SET username='move-second' WHERE id='{ids['second']}';",
            f"UPDATE customer SET name='Cliente homónimo I06 Ω' WHERE id IN ('{ids['customer']}','{ids['other']}');",
            f"DELETE FROM user_group_member WHERE user_id='{ids['second']}';",
            f"DELETE FROM permission_grant WHERE user_group_id='{ids['techGroup']}';",
            f"INSERT INTO user_group VALUES('{second_group}','{house}','I06 editor without delete');",
            f"INSERT INTO user_group_member VALUES('{house}','{ids['second']}','{ids['baseGroup']}'),('{house}','{ids['second']}','{second_group}');",
            f"INSERT INTO permission_grant VALUES('{secrets.token_hex(16)}','{house}','{ids['techGroup']}','inventory.read','{ids['customer']}',NULL),('{secrets.token_hex(16)}','{house}','{ids['techGroup']}','inventory.delete','{ids['customer']}',NULL);",
        ]
        for customer in (ids['customer'], ids['other']):
            for capability in ('inventory.read', 'inventory.edit'):
                statements.append(f"INSERT INTO permission_grant VALUES('{secrets.token_hex(16)}','{house}','{second_group}','{capability}','{customer}',NULL);")
        lab.sql(database, 'BEGIN;\n' + '\n'.join(statements) + '\nCOMMIT;', sensitive=True)
        lab.grant_runtime(database)
        # Reuse the native password endpoint/hasher, with independent random passwords.
        server = lab.start_server(database, dll=artifacts / 'server/RackClick.Server.dll', frontend=artifacts / 'frontend')
        client = Client(server)
        if client.login('move-admin', password).status != 200:
            raise RuntimeError('I06 synthetic account setup login failed')
        for key in ('second', 'reader', 'technician'):
            username = 'move-' + key
            passwords[username] = secrets.token_urlsafe(32)
            revision = lab.sql(database, 'SELECT revision FROM systemhaus')
            response = client.request('POST', f"/api/v1/admin/users/{ids[key]}/password", {'password': passwords[username]},
                {'If-Match': f'"{revision}"', 'Idempotency-Key': str(uuid.uuid4()), 'X-RackClick-Actor': admin})
            if response.status != 200:
                raise RuntimeError('I06 native password initialization failed')
        # Create commercial hardware ONLY through its catalogue API. UUID/ports,
        # fixed metadata and physical classification all come from the server.
        route = f"/api/v1/customers/{ids['customer']}"
        def command(kind, payload):
            project = client.request('GET', route + '/project')
            if project.status != 200:
                raise RuntimeError('I06 synthetic hardware project read failed')
            response = client.request('POST', route + '/commands', {'type': kind, 'payload': payload},
                {'If-Match': f'"{project.json()["revision"]}"', 'Idempotency-Key': str(uuid.uuid4()), 'X-RackClick-Actor': admin})
            if response.status != 200:
                raise RuntimeError('I06 catalogue hardware HTTP initialization failed')
            return response.json()
        created = command('device.createHardware', {'profileKey': 'selected-nb-bd9d2291941ee640',
            'profileVersion': 'selected506l-20261101-v1', 'roomId': ids['roomA'], 'name': 'AP U7 Outdoor QA I06 Ω'})
        ids['ap'] = created['result']['resourceId']
        project = client.request('GET', route + '/project').json()
        device = next(d for d in project['devices'] if d['id'] == ids['ap'])
        ports = [p for p in project['ports'] if p['deviceId'] == ids['ap']]
        if (device['kind'] != 'endDevice' or device['roomId'] != ids['roomA'] or device['rackId'] is not None
                or device['hardwareProfileKey'] != 'selected-nb-bd9d2291941ee640'
                or device['properties'].get('hardwareProfileVersion') != 'selected506l-20261101-v1'
                or len(ports) != 1 or ports[0]['type'] != 'rj45'):
            raise RuntimeError('I06 actual AP physical catalogue shape mismatch')
        ids['apPort'], ids['apGroup'], ids['apPeerPort'] = ports[0]['id'], ports[0]['groupId'], ids['pb2']
        cable = command('connections.create', {'fromPortId': ids['apPeerPort'], 'toPortId': ids['apPort'],
            'color': '#13579b', 'note': 'Cable AP U7 Outdoor QA I06 Ω', 'patch': 'tested', 'confirmedReservedPortIds': []})
        ids['apCable'] = cable['result']['resourceId']
        server.close()
        roles = [
            {'username': 'move-admin', 'role': 'principal; read/edit/delete, ambos clientes', 'userId': admin},
            {'username': 'move-second', 'role': 'read/edit, sin delete, ambos clientes', 'userId': ids['second']},
            {'username': 'move-reader', 'role': 'read, sin edit/delete, cliente A', 'userId': ids['reader']},
            {'username': 'move-technician', 'role': 'read/delete, sin edit, cliente A', 'userId': ids['technician']},
        ]
        cfg = {'i06Scope': SCOPE, 'profile': PROFILE, 'directory': str(directory), 'host': '127.0.0.1',
               'webPort': pg.free_port(), 'pgPort': lab.port, 'database': database.name,
               'connection': database.connection(lab.port), 'dllSha256': DLL_SHA, 'bundleSha256': FRONT_SHA,
               'manifestSha256': MANIFEST_SHA, 'artifactDirectory': str(artifacts), 'fixture': ids, 'accounts': roles,
               'customers': [{'id': ids['customer'], 'name': 'Cliente homónimo I06 Ω', 'label': 'A: Rack origen / Rack destino'},
                             {'id': ids['other'], 'name': 'Cliente homónimo I06 Ω', 'label': 'B: Otro sitio / Sin otro destino'}]}
        cfg['origin'] = f'http://127.0.0.1:{cfg["webPort"]}'
        cfg['apCreation'] = {'method': 'HTTP device.createHardware + connections.create',
            'profileKey': 'selected-nb-bd9d2291941ee640', 'profileVersion': 'selected506l-20261101-v1',
            'deviceId': ids['ap'], 'portId': ids['apPort'], 'cableId': ids['apCable'],
            'hardwareOperationId': created['operationId'], 'connectionOperationId': cable['operationId']}
        validate_config(directory, cfg)
        (directory / 'manual-qa.json').write_text(json.dumps(cfg, indent=2, ensure_ascii=False), encoding='utf-8')
        (directory / 'accounts.private.json').write_text(json.dumps(passwords), encoding='utf-8')
        text = f'QA I06 72/76 · laboratorio sintético · schema50\nURL: http://127.0.0.1:{cfg["webPort"]}\n\n'
        text += '\n\n'.join(f'{r["username"]} · {r["role"]}\nContraseña: {passwords[r["username"]]}' for r in roles)
        text += '\n\nClientes homónimos: identificar A/B por UUID y por racks indicados en la guía.\nNo compartir ni incluir en capturas. Datos y cuentas se conservan al detener/reabrir.\n'
        (directory / 'ACCESO-PRIVADO.txt').write_text(text, encoding='utf-8-sig')
    finally:
        lab.close()
    POINTER.write_text(json.dumps({'i06Scope': SCOPE, 'directory': str(directory)}), encoding='utf-8')
    return directory, cfg


def open_qa(directory, cfg):
    guide = ROOT / 'GUIA-QA-I06.html'
    if not guide.is_file() or not EDGE.is_file():
        raise RuntimeError('I06 guide or native Edge is missing')
    profile = HOME / 'edge-profile'
    profile.mkdir(exist_ok=True)
    import pg_support
    pg_support.protect_directory(profile)
    # Separate Edge data directory prevents sharing host-wide RackClick session cookies.
    subprocess.Popen([str(EDGE), '--user-data-dir=' + str(profile), '--no-first-run',
                      '--no-default-browser-check', '--new-window', guide.as_uri(),
                      f'http://127.0.0.1:{cfg["webPort"]}'], stdin=subprocess.DEVNULL,
                     stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                     creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    os.startfile(str(directory / 'ACCESO-PRIVADO.txt'))


_base = None


def bind_base():
    global _base
    spec = importlib.util.spec_from_file_location('i06_reused_qa_local', SOURCE / 'tools/windows/Qa-Local.py')
    base = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(base)
    base.ROOT = ROOT
    base.__file__ = str(ENTRY)  # _serve and _worker must re-enter this wrapper
    base.configure, base.load, base.prepare = configure, load, prepare
    base.artifact_directory = artifact_directory
    base.toolchain = toolchain_setup().toolchain
    _base = base
    configure('manual')
    return base


def main():
    base = bind_base()
    # Only this worker/supervisor environment; no machine or prior QA settings.
    os.environ['MfaKeyStore__Enabled'] = 'false'
    if len(sys.argv) > 1 and sys.argv[1] == 'open':
        parser = argparse.ArgumentParser(description=__doc__)
        parser.add_argument('action', choices=('open',))
        parser.add_argument('--profile', choices=('manual',), default='manual')
        parser.parse_args()
        HOME.mkdir(parents=True, exist_ok=True)
        base.protect_directory(HOME)
        import msvcrt
        with (HOME / 'control.lock').open('a+b') as lock:
            lock.seek(0)
            msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
            directory, cfg = load()
            if not base.ready(directory, cfg):
                raise RuntimeError('Start I06 QA before opening it')
            open_qa(directory, cfg)
        return
    base.main()


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        print(f'I06 QA failed: {type(error).__name__}; inspect private I06 logs.', file=sys.stderr)
        sys.exit(1)

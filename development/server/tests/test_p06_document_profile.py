"""Verify the document profile over real Kestrel and a newly initialized PostgreSQL 17 cluster."""
import argparse
import base64
import concurrent.futures
from datetime import datetime, timedelta
import hashlib
import json
import random
import struct
import subprocess
import uuid
import zlib
from pathlib import Path

from pg_support import Client, Lab, NO_WINDOW, SERVER_ROOT
from test_hardware_mounting_gui import fixture


EMPTY = dict(technician='', projectTitle='', notes='', logoPngBase64=None)


def png():
    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data))
    samples = random.Random(6).randbytes(96 * 96 * 3)
    rows = b''.join(b'\0' + samples[i:i+288] for i in range(0, len(samples), 288))
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', 96, 96, 8, 2, 0, 0, 0))
            + chunk(b'IDAT', zlib.compress(rows)) + chunk(b'IEND', b''))


def expect(response, status, code=None):
    actual = response.json()
    assert response.status == status, (status, response.status, actual.get('error'))
    if code:
        assert actual.get('error') == code, actual
    return actual


def upgrade(lab, previous_dll, dll):
    db = lab.create_database('document-profile-upgrade-from-51')
    ids, _ = fixture(lab, db, previous_dll)
    # Give this disposable source the same generated identities as a native Windows installation.
    installation = uuid.uuid4().hex
    owner, runtime, backup = [f'rc_{role}_{installation}' for role in ('owner', 'runtime', 'backup')]
    native_name = 'rc_db_' + installation
    lab.sql('postgres', f"""ALTER ROLE {db.owner} RENAME TO {owner}; ALTER ROLE {db.runtime} RENAME TO {runtime};
        CREATE ROLE {backup} LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE; ALTER DATABASE {db.name} RENAME TO {native_name}""")
    db.name, db.owner, db.runtime = native_name, owner, runtime
    (db.directory/'owner.pgpass').write_text(f'127.0.0.1:{lab.port}:{native_name}:{owner}:{db.owner_password}\n', encoding='utf-8')
    lab.sql(db, f'GRANT SELECT,INSERT,UPDATE,DELETE ON customer TO {runtime}; GRANT SELECT ON customer TO {backup}')
    receipts = "SELECT string_agg(version::text||digest,',' ORDER BY version) FROM schema_migration WHERE version<=51"
    initial = lab.sql(db, receipts)
    assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '51|51'
    owner_env = lab.environment()
    owner_env['ConnectionStrings__RackClick'] = db.connection(lab.port, runtime=False)
    def prepare_compensation():
        intent = {'operation':'prepare-runtime','connectionString':db.connection(lab.port,runtime=False),'runtimeRole':runtime}
        result = subprocess.run([str(lab.dotnet), str(dll), '--compensation-schema'], env=lab.environment(),
                                input=json.dumps(intent)+'\n', text=True, capture_output=True, timeout=60, creationflags=NO_WINDOW)
        assert result.returncode == 0, 'Existing compensation role or restore checks rejected'
        assert json.loads(result.stdout)['code'] == 'compensation_runtime_prepared'
    prepare_compensation()
    assert lab.sql(db, 'SELECT max(version) FROM schema_migration') == '51'
    for _ in range(2):
        result = subprocess.run([str(lab.dotnet), str(dll), '--migrate'], env=owner_env, cwd=SERVER_ROOT,
                                capture_output=True, timeout=60, creationflags=NO_WINDOW)
        assert result.returncode == 0, 'Schema upgrade failed'
        assert lab.sql(db, receipts) == initial
        assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '52|52'
        assert lab.sql(db, 'SELECT count(*) FROM customer_document_profile') == '0'
        assert lab.sql(db, f"SELECT revision FROM customer WHERE id='{ids['customer']}'") == '1'
        for privilege in ('SELECT','INSERT','UPDATE','DELETE'):
            assert lab.sql(db, f"SELECT has_table_privilege('{runtime}','customer_document_profile','{privilege}')") == 't'
            assert lab.sql(db, f"SELECT has_table_privilege('{backup}','customer_document_profile','{privilege}')") == ('t' if privilege == 'SELECT' else 'f')
        assert lab.sql(db, f"SELECT NOT has_table_privilege('{runtime}','customer_document_profile','TRUNCATE,REFERENCES,TRIGGER')") == 't'
    prepare_compensation()
    house = lab.sql(db, 'SELECT id FROM systemhaus')
    def rejected(values, error):
        lab.sql(db, f"""DO $$ BEGIN
            BEGIN INSERT INTO customer_document_profile(systemhaus_id,customer_id,technician,project_title,notes,logo_png) VALUES({values});
                RAISE EXCEPTION 'Invalid document profile unexpectedly accepted';
            EXCEPTION WHEN {error} THEN NULL; END;
        END $$""")
    key = f"'{house}','{ids['customer']}'"
    for data in (f"{key},repeat('🙂',161),'','',NULL", f"{key},'',E'multi\\nline','',NULL",
                 f"{key},'','',chr(133),NULL", f"{key},'',chr(65535),'',NULL", f"{key},'','','',decode(repeat('00',200),'hex')"):
        rejected(data, 'check_violation')
    rejected(f"'{uuid.uuid4()}','{ids['customer']}','','','',NULL", 'foreign_key_violation')


def run(dll, previous_dll):
    with Lab('p06-document-profile') as lab:
        if previous_dll:
            upgrade(lab, previous_dll, dll)
        db = lab.create_database('customer-document-profile')
        ids, password = fixture(lab, db, dll)
        lab.grant_runtime(db)
        customer, hidden = ids['customer'], str(uuid.uuid4())
        house = lab.sql(db, 'SELECT id FROM systemhaus')
        lab.sql(db, f"""INSERT INTO customer(id,systemhaus_id,name)
            SELECT '{hidden}',systemhaus_id,name FROM customer WHERE id='{customer}'""")
        assert lab.sql(db, 'SELECT count(*),max(version) FROM schema_migration') == '52|52'
        assert lab.sql(db, f"""SELECT NOT rolsuper AND NOT has_schema_privilege(rolname,'public','CREATE')
            AND has_table_privilege(rolname,'customer_document_profile','SELECT,INSERT,UPDATE')
            FROM pg_roles WHERE rolname='{db.runtime}'""") == 't'
        server = lab.start_server(db, dll=dll)
        route = f'/api/v1/customers/{customer}/document-profile'
        other = f'/api/v1/customers/{hidden}/document-profile'

        def account(name):
            c = Client(server)
            expect(c.login(name, password), 200)
            return c, expect(c.request('GET', '/api/v1/me'), 200)['user']['id']

        def headers(actor, revision, request=None):
            return {'X-RackClick-Actor': actor, 'Idempotency-Key': request or str(uuid.uuid4()),
                    'If-Match': f'"{revision}"', 'Content-Type': 'application/json'}

        def verify_profile(value, path, revision, profile, stored):
            assert set(value) == {'customerId','revision','profile','createdAt','updatedAt'}
            assert (value['revision'],value['profile'],value['customerId']) == (revision,profile,path.split('/')[4])
            if stored:
                created, updated = (datetime.fromisoformat(value[k]) for k in ('createdAt','updatedAt'))
                assert created.utcoffset() == updated.utcoffset() == timedelta(0) and created <= updated
            else:
                assert value['createdAt'] is None and value['updatedAt'] is None

        def get(c, path, revision, profile, stored=True):
            response = c.request('GET', path)
            value = expect(response, 200)
            verify_profile(value, path, revision, profile, stored)
            assert response.headers['etag'] == f'"{revision}"'
            return value

        admin, actor = account('hardware-admin')
        reader, reader_id = account('hardware-reader')
        get(reader, route, 1, EMPTY, stored=False)
        get(admin, other, 1, EMPTY, stored=False)
        expect(reader.request('GET', other), 404, 'not_found')
        expect(server.request('GET', route), 401, 'authentication_required')
        expect(reader.request('PUT', other, EMPTY, headers(reader_id, 1)), 404, 'not_found')
        expect(reader.request('PUT', route, EMPTY, headers(reader_id, 1)), 403, 'forbidden')
        required = headers(actor, 1)
        for header, status, code in [('If-Match', 428, 'revision_required'), ('X-RackClick-Actor', 422, 'actor_required'),
                                     ('Idempotency-Key', 422, 'request_id_invalid')]:
            expect(admin.request('PUT', route, EMPTY, {k: v for k, v in required.items() if k != header}), status, code)
        expect(admin.request('PUT', route, EMPTY, {**required, 'X-RackClick-Actor':reader_id}), 409, 'actor_changed')
        expect(admin.request('PUT', route, EMPTY, {**required, 'X-RackClick-CSRF':'incorrect'}), 403, 'csrf_invalid')
        openapi = expect(admin.request('GET', '/api/v1/openapi.json'), 200)
        assert set(openapi['paths']['/api/v1/customers/{id}/document-profile']) == {'get', 'put'}
        assert openapi['components']['schemas']['CustomerDocumentProfile']['additionalProperties'] is False

        valid_png = png()
        profile = dict(technician="A🙂" * 80, projectTitle=' Ö <>& “客户” ', notes="a\r\nb\tc🙂",
                       logoPngBase64=base64.b64encode(valid_png).decode('ascii'))
        assert len(profile['logoPngBase64']) > 16384
        # A scoped customer-group manager must still have independent read access.
        group = str(uuid.uuid4())
        lab.sql(db, f"""INSERT INTO customer_group VALUES('{group}','{house}','document editors');
            INSERT INTO customer_group_member(systemhaus_id,customer_id,group_id) VALUES('{house}','{customer}','{group}');
            INSERT INTO permission_grant VALUES('{uuid.uuid4()}','{house}','{ids['readGroup']}','customer.manage',NULL,'{group}')""")
        replay_headers = headers(reader_id, 1)
        response = reader.request('PUT', route, profile, replay_headers)
        saved = expect(response, 200)
        assert response.headers['etag'] == '"2"'
        verify_profile(saved, route, 2, profile, True)
        assert saved['createdAt'] == saved['updatedAt']
        assert lab.sql(db, f"SELECT actor_id FROM audit_event WHERE request_id='{replay_headers['Idempotency-Key']}'") == reader_id
        assert lab.sql(db, "SELECT encode(sha256(logo_png),'hex') FROM customer_document_profile") == hashlib.sha256(valid_png).hexdigest()
        assert get(admin, route, 2, profile) == saved
        get(admin, other, 1, EMPTY, stored=False)
        assert expect(reader.request('PUT', route, profile, replay_headers), 200) == saved
        expect(reader.request('PUT', route, EMPTY, replay_headers), 409, 'request_id_reused')
        expect(reader.request('PUT', route, EMPTY, headers(reader_id, 1)), 412, 'revision_conflict')
        invalid = [dict(EMPTY, technician='🙂' * 161), dict(EMPTY, technician='multi\nline'),
                   dict(EMPTY, projectTitle='x' * 201), dict(EMPTY, notes='x' * 2001), dict(EMPTY, notes='a\x85b'),
                   dict(EMPTY, technician='x\ufffe'), dict(EMPTY, projectTitle='x\uffff'), dict(EMPTY, notes='\U0010fffe'),
                   dict(EMPTY, notes=None), dict(EMPTY, customerId=hidden), {}, '{"technician":"","technician":"","projectTitle":"","notes":"","logoPngBase64":null}',
                   b'{"technician":"\\ud800","projectTitle":"","notes":"","logoPngBase64":null}']
        for body in invalid:
            expect(admin.request('PUT', route, body, headers(actor, 2)), 422, 'document_profile_invalid')
        for logo in ('', 'data:image/png;base64,' + profile['logoPngBase64'], profile['logoPngBase64'] + ' ',
                     base64.b64encode(b'wrong format').decode('ascii')):
            expect(admin.request('PUT', route, dict(EMPTY, logoPngBase64=logo), headers(actor, 2)), 422, 'document_logo_invalid')
        expect(admin.request('PUT', route, ' ' * 262145, headers(actor, 2)), 413, 'request_too_large')

        # Two different idempotency keys and the same revision can produce only one committed profile.
        choices = [dict(EMPTY, projectTitle=choice) for choice in ('first','second')]
        def compete(value):
            return admin.request('PUT', route, value, headers(actor, 2))
        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            results = list(pool.map(compete, choices))
        assert sorted(r.status for r in results) == [200,412]
        winner = next(choice for choice, result in zip(choices,results) if result.status == 200)
        updated = get(admin, route, 3, winner)
        assert updated['createdAt'] == saved['createdAt']
        assert datetime.fromisoformat(updated['updatedAt']) > datetime.fromisoformat(saved['updatedAt'])
        assert expect(reader.request('PUT', route, profile, replay_headers), 200) == saved
        lab.sql(db, f"DELETE FROM customer_group_member WHERE customer_id='{customer}' AND group_id='{group}'")
        expect(reader.request('PUT', route, profile, replay_headers), 403, 'forbidden')
        expect(reader.request('PUT', route, EMPTY, headers(reader_id, 3)), 403, 'forbidden')
        # A database failure writing the audit event must roll back the profile, revision and receipt.
        lab.sql(db, """CREATE FUNCTION reject_profile_audit() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN IF NEW.action='customer.documentProfile.set' THEN RAISE EXCEPTION 'synthetic audit failure'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER reject_profile_audit BEFORE INSERT ON audit_event FOR EACH ROW EXECUTE FUNCTION reject_profile_audit()""")
        clear = headers(actor, 3)
        expect(admin.request('PUT', route, EMPTY, clear), 503, 'service_unavailable')
        assert get(admin, route, 3, winner) == updated
        assert lab.sql(db, "SELECT count(*) FROM operation WHERE request_id='" + clear['Idempotency-Key'] + "'") == '0'
        lab.sql(db, "DROP TRIGGER reject_profile_audit ON audit_event")
        cleared = expect(admin.request('PUT', route, EMPTY, clear), 200)
        assert lab.sql(db, "SELECT count(*) FROM customer_document_profile WHERE logo_png IS NULL") == '1'
        assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='customer.documentProfile.set'") == '3'
        assert lab.sql(db, """SELECT count(*) FROM operation WHERE result_json->>'kind'='customerDocumentProfile'
            AND NOT result_json ?| ARRAY['profile','notes','logoPngBase64']""") == '3'
        assert reader.request('POST','/api/v1/auth/logout').status == 204
        expect(reader.request('GET', route), 401, 'authentication_required')
        server.close()
        server = lab.start_server(db, dll=dll)
        admin, _ = account('hardware-admin')
        assert get(admin, route, 4, EMPTY) == cleared
        get(admin, other, 1, EMPTY, stored=False)
        limit = 9007199254740991
        lab.sql(db, f"UPDATE customer SET revision={limit} WHERE id='{customer}'")
        # Replay of a valid prior write still returns the prior times, even at the ceiling.
        assert expect(admin.request('PUT', route, EMPTY, clear), 200) == cleared
        expect(admin.request('PUT', route, profile, headers(actor, limit)), 409, 'inventory_revision_exhausted')
        assert get(admin, route, limit, EMPTY)['updatedAt'] == cleared['updatedAt']
        assert lab.sql(db, "SELECT count(*) FROM audit_event WHERE action='customer.documentProfile.set'") == '3'
        assert lab.sql(db, "SELECT count(*) FROM operation WHERE result_json->>'kind'='customerDocumentProfile'") == '3'
        return dict(result='PASS', schema=52, postgresql=lab.sql('postgres','SHOW server_version'),
                    serverSha256=hashlib.sha256(dll.read_bytes()).hexdigest(), auditEvents=3,
                    concurrentStatuses=sorted(r.status for r in results), restartVerified=True,
                    upgrade51RepeatedAndConstraintsVerified=previous_dll is not None)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('--dll', type=Path, required=True)
    parser.add_argument('--previous-dll', type=Path)
    args = parser.parse_args()
    print(json.dumps(run(args.dll.resolve(strict=True), args.previous_dll.resolve(strict=True) if args.previous_dll else None), indent=2))

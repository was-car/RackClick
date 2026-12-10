"""Exercise the HTTPS dashboard permissions on the native Windows PostgreSQL fixture."""
import secrets
import unittest
import uuid

from pg_support import Client, Lab


class HttpsCertificateAccess(unittest.TestCase):
    def test_only_both_current_global_grants_can_read(self):
        route = '/api/v1/admin/https-certificate'
        with Lab('https-certificate-access') as lab:
            db = lab.create_database('permissions')
            password = secrets.token_urlsafe(32)
            self.assertEqual(lab.bootstrap(db, 'https-admin', password).returncode, 0)
            lab.grant_runtime(db)
            server = lab.start_server(db)
            self.assertEqual(server.request('GET', route).status, 401)
            client = Client(server)
            self.assertEqual(client.login('https-admin', password).status, 200)
            baseline = client.request('GET', route)
            self.assertEqual(baseline.status, 200)
            self.assertEqual(baseline.json(), {'origin': server.origin, 'status': 'http', 'certificate': None,
                                               'labOperatorAvailable': False, 'certificateUploadAvailable': False})
            self.assertEqual(baseline.headers['cache-control'], 'no-store')
            self.assertEqual(client.request('POST', route).status, 405)
            group = str(uuid.uuid4())
            customer = str(uuid.uuid4())
            lab.sql(db, f"""INSERT INTO customer_group(id,systemhaus_id,name)
                            SELECT '{group}',id,'Scope' FROM systemhaus;
                            INSERT INTO customer(id,systemhaus_id,name)
                            SELECT '{customer}',id,'Scope' FROM systemhaus""")
            for capability in ('systemhaus.manage', 'security.manage'):
                for column, scope_id in [('customer_id', customer), ('customer_group_id', group)]:
                    with self.subTest(capability=capability, column=column):
                        lab.sql(db, f"UPDATE permission_grant SET {column}='{scope_id}' WHERE capability='{capability}'")
                        denied = client.request('GET', route)
                        self.assertEqual(denied.status, 403)
                        self.assertEqual(denied.json(), {'error': 'forbidden'})
                        lab.sql(db, f"UPDATE permission_grant SET {column}=NULL WHERE capability='{capability}'")
                        self.assertEqual(client.request('GET', route).status, 200)
            self.assertEqual(client.request('POST', '/api/v1/auth/logout').status, 204)
            self.assertEqual(client.request('GET', route).status, 401)


if __name__ == '__main__':
    unittest.main()

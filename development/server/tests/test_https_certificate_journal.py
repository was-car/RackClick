"""Verify durable certificate receipts under the restricted PostgreSQL runtime role."""
import os
import secrets
import subprocess
import unittest

from pg_support import Lab, NO_WINDOW, SERVER_ROOT


class CertificateJournalIntegration(unittest.TestCase):
    def test_persistent_start_and_result(self):
        project = SERVER_ROOT / 'tests/RackClick.Quality.Tests'
        tests = project / 'bin/Debug/net10.0/RackClick.Quality.Tests.dll'
        self.assertTrue(tests.is_file(), 'Build the quality tests in Debug first')
        with Lab('certificate-audit') as lab:
            db = lab.create_database('audit')
            self.assertEqual(lab.bootstrap(db, 'https-audit-fixture', secrets.token_urlsafe(32)).returncode, 0)
            lab.grant_runtime(db)
            env = dict(os.environ, RACKCLICK_TEST_HTTPS_AUDIT_PG=db.connection(lab.port))
            result = subprocess.run([lab.dotnet, 'vstest', tests,
                                    '/TestCaseFilter:FullyQualifiedName~CertificateJournalIntegrationTests',
                                    '/logger:trx;LogFileName=journal.trx',
                                    '/ResultsDirectory:' + str(lab.directory)],
                                    cwd=SERVER_ROOT, env=env, capture_output=True, creationflags=NO_WINDOW, timeout=120)
            self.assertEqual(result.returncode, 0, 'See private journal.trx')
            from xml.etree import ElementTree
            trx = ElementTree.parse(lab.directory / 'journal.trx')
            self.assertEqual([x.get('outcome') for x in trx.findall('.//{*}UnitTestResult')], ['Passed'])

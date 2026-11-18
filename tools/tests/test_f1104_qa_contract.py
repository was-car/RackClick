"""F11.04: operator labels, honest availability and additive QA updates.

This does not execute product/VM/QA users or write personal browser results.
"""
import copy
import importlib.util
import json
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('qa_guide_f1104', ROOT/'tools/windows/qa_guide.py')
qa = importlib.util.module_from_spec(spec)
spec.loader.exec_module(qa)


class F1104QaContract(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.catalog = json.loads(qa.CATALOG.read_text('utf-8'))
        cls.cases = {c['id']: c for c in cls.catalog['cases']}

    def text(self, case):
        return '\n'.join(self.cases[case]['steps'])

    def test_enrollment_names_the_actual_button(self):
        self.assertIn('Configurar autenticador', self.text('QA-181'))
        self.assertNotIn('Iniciar configuración', self.text('QA-181'))

    def test_verification_names_the_actual_submit(self):
        self.assertIn('Verificar e iniciar sesión', self.text('QA-181'))
        self.assertNotIn('Verificar con el autenticador', self.text('QA-181'))

    def test_users_entry_is_the_visible_sidebar_button(self):
        for name in ['QA-182', 'QA-183']:
            self.assertIn('botón lateral «Usuarios»', self.text(name))
            self.assertNotIn('Administración → Usuarios', self.text(name))

    def test_preferences_use_their_own_query_and_login_labels(self):
        self.assertIn('Consultar original', self.text('QA-183'))
        self.assertNotIn('Consultar resultado original', self.text('QA-183'))
        self.assertIn('Iniciar sesión de nuevo', self.cases['QA-182']['steps'][5])

    def test_new_f11_ui_is_not_enabled_by_existing_qa_context(self):
        # Even a synthetic context matching every historical integration cannot
        # enable planned cases. No actual lab pointer or private credentials read.
        catalog = copy.deepcopy(self.catalog)
        for k, value in catalog.items():
            if k.endswith('Builds') and isinstance(value, list):
                for row in value:
                    if isinstance(row, dict):
                        row.update(bundle='synthetic-bundle', dll='synthetic-dll')
        ctx = dict(configured=True, roles=True, restored=True, bundle='synthetic-bundle', dll='synthetic-dll', origin='http://127.0.0.1:9999', profile='manual')
        page = qa.render(catalog, ctx)
        for name in ['QA-181', 'QA-182', 'QA-183', 'QA-184', 'QA-185', 'QA-186']:
            self.assertEqual(self.cases[name]['feature'], 'planned')
            row = page.split('data-case="'+name+'"', 1)[1].split('</article>', 1)[0]
            self.assertIn('NO DISPONIBLE · pendiente', row)
            self.assertNotIn('DISPONIBLE EN TU SNAPSHOT', row)

    def test_guide_keeps_saved_notes_and_marks_changed_versions(self):
        page = qa.render(self.catalog, dict(configured=False, roles=False, bundle='', origin='', profile='manual'))
        self.assertIn("RackClick.QA.Wascar.results.v1", page)
        self.assertIn('conservar notas y volver a probar', page)
        self.assertIn('records={...records,...accepted}', page)
        self.assertIn('Los casos retirados se conservarán en futuras exportaciones.', page)
        self.assertIn('Tus notas actuales se conservaron.', page)


if __name__ == '__main__':
    unittest.main()

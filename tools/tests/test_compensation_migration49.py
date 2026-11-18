"""Pure generator tests; no PostgreSQL, MSBuild or deployment."""
import hashlib
import importlib.util
from pathlib import Path
import tempfile
import unittest

TOOL = Path(__file__).resolve().parents[1] / "build_compensation_migration49.py"
spec = importlib.util.spec_from_file_location("migration49_builder", TOOL)
builder = importlib.util.module_from_spec(spec)
spec.loader.exec_module(builder)

class Migration49SnapshotTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory(prefix="rackclick-migration49-test-")
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.components = self.root / "components"
        self.components.mkdir()
        for name in builder.COMPONENTS:
            (self.components / name).write_bytes(("-- synthetic " + name + "\nSELECT 1;\n").encode())
        self.output = self.root / "049-inventory-compensation-v2.sql"

    def test_all_fifteen_components_are_ordered_and_byte_pinned(self):
        value = builder.render(self.components)
        previous = -1
        self.assertEqual(15, len(builder.COMPONENTS))
        for name in builder.COMPONENTS:
            raw = (self.components / name).read_bytes()
            marker = ("-- BEGIN COMPONENT " + name + " SHA256 " + hashlib.sha256(raw).hexdigest() + "\n").encode()
            position = value.index(marker)
            self.assertGreater(position, previous)
            self.assertIn(marker + raw, value)
            previous = position

    def test_two_constructions_are_identical(self):
        self.assertEqual(builder.render(self.components), builder.render(self.components))

    def test_check_accepts_the_exact_snapshot(self):
        self.output.write_bytes(builder.render(self.components))
        builder.check(self.components, self.output)

    def test_a_changed_component_invalidates_the_old_snapshot(self):
        self.output.write_bytes(builder.render(self.components))
        first = self.components / builder.COMPONENTS[0]
        first.write_bytes(first.read_bytes() + b"-- changed\n")
        with self.assertRaises(ValueError):
            builder.check(self.components, self.output)

    def test_a_changed_output_is_rejected(self):
        self.output.write_bytes(builder.render(self.components) + b"SELECT 2;\n")
        with self.assertRaises(ValueError):
            builder.check(self.components, self.output)

    def test_a_missing_component_fails_closed(self):
        (self.components / builder.COMPONENTS[-1]).unlink()
        with self.assertRaises(ValueError):
            builder.render(self.components)

    def test_a_new_unregistered_component_is_not_silently_omitted(self):
        (self.components / "compensation-new-v2.sql").write_bytes(b"SELECT 99;\n")
        with self.assertRaises(ValueError):
            builder.render(self.components)

    def test_original_component_line_endings_are_preserved(self):
        first = self.components / builder.COMPONENTS[0]
        first.write_bytes(b"-- synthetic\r\nSELECT 1;\r\n")
        self.assertIn(first.read_bytes(), builder.render(self.components))

    def test_empty_or_invalid_utf8_is_rejected(self):
        first = self.components / builder.COMPONENTS[0]
        for body in (b"", b"\xff", b"\xef\xbb\xbfSELECT 1;\n"):
            first.write_bytes(body)
            with self.assertRaises(ValueError):
                builder.render(self.components)

    def test_the_historical_48_sql_is_pinned_and_never_a_generator_output(self):
        old = TOOL.parents[0].parent / "development/server/database/048-mfa-loss-startup.sql"
        self.assertEqual("e730ac80059aac986a086aa6c7737bdd0c3f8a24c3c653cc365c2ea9c3d7e210", hashlib.sha256(old.read_bytes()).hexdigest())
        self.assertNotIn(old.name, builder.COMPONENTS)

    def test_explicit_cli_write_and_check_use_the_same_bytes(self):
        flags = ["--components", str(self.components), "--output", str(self.output)]
        self.assertEqual(0, builder.main(["--write", *flags]))
        self.assertEqual(builder.render(self.components), self.output.read_bytes())
        self.assertEqual(0, builder.main(["--check", *flags]))

    def test_cli_check_never_repairs_a_changed_output(self):
        self.output.write_bytes(b"changed")
        self.assertEqual(1, builder.main(["--check", "--components", str(self.components), "--output", str(self.output)]))
        self.assertEqual(b"changed", self.output.read_bytes())

if __name__ == "__main__":
    unittest.main()

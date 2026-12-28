"""Exact-output fixtures for temporary base-script assembly (no host scans)."""

import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from builder.src.linpeasBaseBuilder import LinpeasBaseBuilder  # noqa: E402
from builder.src.yamlGlobals import PEAS_CHECKS_MARKUP  # noqa: E402


class BaseBuilderAssemblyTests(unittest.TestCase):
    def setUp(self):
        self.builder = LinpeasBaseBuilder.__new__(LinpeasBaseBuilder)
        self.builder.linpeas_base = ""
        self.builder.base = []
        self.builder.variables = []
        self.builder.functions = []
        self.builder.checks = []
        self.sections = [
            {"name": "First", "name_check": "first", "folder_path": "/first/"},
            {"name": "Second", "name_check": "second", "folder_path": "/second/"},
        ]
        self.tmpdir = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmpdir.cleanup)
        self.output = Path(self.tmpdir.name) / "base.sh"
        for name, value in (
            ("LINPEAS_PARTS", {"modules": self.sections}),
            ("TEMPORARY_LINPEAS_BASE_PATH", str(self.output)),
        ):
            patcher = patch("builder.src.linpeasBaseBuilder." + name, value)
            patcher.start()
            self.addCleanup(patcher.stop)

    def check(self, path, code, mitre=(), initial=()):
        return SimpleNamespace(path=path, sh_code=code,
                               mitre_ids=list(mitre), initial_functions=list(initial))

    def build(self):
        self.builder.build()
        self.assertEqual(self.output.read_text(), self.builder.linpeas_base)
        return self.builder.linpeas_base

    def test_empty_selection_and_existing_prefix(self):
        headings = "\n\n\n# Variables\n\n\n\n\n# Functions\n\n\n\n\n# Checks\n\n"
        self.assertEqual(self.build(), headings)
        self.builder.linpeas_base = "existing " + PEAS_CHECKS_MARKUP
        self.assertEqual(self.build(), "existing " + headings)
        self.assertEqual(self.build(), "existing " + headings * 2)

    def test_exact_sections_filters_order_whitespace_and_initializers(self):
        self.builder.base = [SimpleNamespace(sh_code=" \n" + PEAS_CHECKS_MARKUP + "\n ")]
        self.builder.variables = [SimpleNamespace(sh_code="  VALUE='λ' \n")]
        self.builder.functions = [SimpleNamespace(sh_code=" helper(){ :; } \n")]
        self.builder.checks = [
            self.check("/first/10_later.sh", "  echo later\n", ("T1082",), ("init_shared",)),
            self.check("/first/2_earlier.sh", "echo earlier", (), ("init_shared", "init_other")),
            self.check("/first/unordered.sh", "printf '%s\\n' '$literal'", ("T1082", "T1083")),
            self.check("/second/plain.sh", "echo plain", (), ("init_shared",)),
            self.check("/outside/ignored.sh", "ignored"),
        ]
        tail = (
            "\nfi\necho ''\necho ''\n"
            'if [ "$WAIT" ]; then echo "Press enter to continue"; read "asd"; fi\n'
        )
        expected = (
            "first,second\n\n"
            "\n\n\n# Variables\n\nVALUE='λ'\n\n"
            "\n\n\n# Functions\n\nhelper(){ :; }\n\n"
            "\n\n\n# Checks\n\n"
            "\nif echo $CHECKS | grep -q first; then\n"
            'if check_mitre_filter "T1082,T1083"; then\n'
            'print_title "First"\n'
            "init_shared\ninit_other\necho earlier\n\n"
            'if check_mitre_filter "T1082"; then\n'
            "echo later\n\nfi\n\n"
            'if check_mitre_filter "T1082,T1083"; then\n'
            "printf '%s\\n' '$literal'\n\nfi\n\nfi\n" + tail +
            "\nif echo $CHECKS | grep -q second; then\n"
            'print_title "Second"\n'
            "echo plain\n\n" + tail
        )
        self.assertEqual(self.build(), expected)

    def test_large_repeated_content_is_not_truncated_or_rewritten(self):
        code = "printf '%s\\n' 'spaces \\ tabs\t λ ${literal}'\n" * 10000
        self.builder.functions = [SimpleNamespace(sh_code=code) for _ in range(4)]
        result = self.build()
        self.assertIn((code.strip() + "\n\n") * 4, result)

    def test_write_errors_still_propagate_after_assembly(self):
        with patch("builtins.open", side_effect=PermissionError("fixture denied")):
            with self.assertRaisesRegex(PermissionError, "fixture denied"):
                self.builder.build()
        self.assertIn("# Checks", self.builder.linpeas_base)


if __name__ == "__main__":
    unittest.main()

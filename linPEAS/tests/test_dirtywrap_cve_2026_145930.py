import os
import subprocess
import tempfile
import unittest
from pathlib import Path


class DirtyWrapTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        parts = Path(__file__).resolve().parents[1] / "builder" / "linpeas_parts"
        cls.helper = parts / "functions" / "kernel_cve_registry_checks.sh"
        cls.version = parts / "functions" / "lp_version_lt.sh"

    def run_shell(self, script, release="6.12.121"):
        with tempfile.TemporaryDirectory() as tmp:
            uname = Path(tmp) / "uname"
            uname.write_text('#!/bin/sh\n[ "$1" = -s ] && echo Linux || echo "$DW_TEST_RELEASE"\n')
            uname.chmod(0o755)
            env = os.environ.copy()
            env.update(PATH=f"{tmp}:{env['PATH']}", DW_TEST_RELEASE=release)
            command = (
                f'. "{self.version}"; . "{self.helper}"; '
                'print_3title() { printf "TITLE:%s\\n" "$1"; }; '
                'print_info() { :; }; '
                f'{script}'
            )
            result = subprocess.run(["sh", "-c", command], text=True, capture_output=True, env=env)
            self.assertEqual(result.returncode, 0, result.stderr)
            return result.stdout

    def test_upstream_and_vendor_boundary_leads(self):
        cases = {
            "4.19.99": "not-affected-upstream",
            "4.18.0-553.191.1.el8_10": "candidate",
            "4.20.0": "candidate",
            "6.1.194": "candidate",
            "6.1.195": "fixed-upstream",
            "6.6.164": "candidate",
            "6.6.165": "fixed-upstream",
            "6.12.121+deb13-cloud-amd64": "candidate",
            "6.12.121-vendor": "candidate",
            "6.12.122": "fixed-upstream",
            "6.18.67": "candidate",
            "6.18.68": "fixed-upstream",
            "7.2.15": "candidate",
            "7.3.8": "candidate",
            "7.3.9": "fixed-upstream",
            "7.4.0-rc5": "candidate",
            "7.4.0-rc6": "fixed-upstream",
            "7.4.0": "fixed-upstream",
            "invalid": "unknown",
        }
        for release, expected in cases.items():
            with self.subTest(release=release):
                self.assertEqual(
                    self.run_shell(f'kercve_dirtywrap_status "{release}"').strip(), expected
                )

    def test_alert_requires_candidate_and_ktls_evidence(self):
        for state in ("loaded", "built-in", "loadable"):
            with self.subTest(state=state):
                script = (
                    f'kercve_dirtywrap_module_state() {{ echo {state}; }}; '
                    'kercve_check_dirtywrap'
                )
                self.assertIn("TITLE:DirtyWrap", self.run_shell(script))
        for state in ("unavailable", "hard-disabled", "unknown"):
            with self.subTest(state=state):
                script = (
                    f'kercve_dirtywrap_module_state() {{ echo {state}; }}; '
                    'kercve_check_dirtywrap'
                )
                self.assertEqual(self.run_shell(script), "")
        script = 'kercve_dirtywrap_module_state() { echo loaded; }; kercve_check_dirtywrap'
        self.assertEqual(self.run_shell(script, release="6.12.122"), "")
        self.assertEqual(self.run_shell("ROOT_FOLDER=/offline; " + script), "")


if __name__ == "__main__":
    unittest.main()

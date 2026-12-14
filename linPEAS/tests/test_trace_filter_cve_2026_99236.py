import os
import shlex
import subprocess
import tempfile
import unittest
from pathlib import Path


class TraceFilterCVE202699236Tests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        parts = Path(__file__).resolve().parents[1] / "builder" / "linpeas_parts"
        cls.helper = parts / "functions" / "checkTraceFilterCVE202699236.sh"
        cls.version_helper = parts / "functions" / "lp_version_lt.sh"

    def run_check(self, script, release="6.12.114", perf="1"):
        with tempfile.TemporaryDirectory() as tmp:
            for name, body in {
                "uname": '#!/bin/sh\n[ "$1" = -s ] && echo Linux || echo "$TF_TEST_RELEASE"\n',
                "cat": '#!/bin/sh\n[ "$1" = /proc/sys/kernel/perf_event_paranoid ] && echo "$TF_TEST_PERF"\n',
            }.items():
                path = Path(tmp) / name
                path.write_text(body, encoding="utf-8")
                path.chmod(0o755)
            env = os.environ.copy()
            env.update(
                PATH=f"{tmp}:{env['PATH']}",
                TF_TEST_RELEASE=release,
                TF_TEST_PERF=perf,
            )
            command = (
                f'. "{self.version_helper}"; . "{self.helper}"; '
                'print_3title() { printf "TITLE:%s\\n" "$1"; }; '
                'print_info() { :; }; '
                f'{script}'
            )
            result = subprocess.run(
                ["sh", "-c", command], text=True, capture_output=True, env=env, check=False
            )
            self.assertEqual(result.returncode, 0, result.stderr)
            return result.stdout

    def test_upstream_boundaries(self):
        cases = {
            "4.16.9": "not-affected",
            "4.17.0": "candidate",
            "5.10.272": "candidate",
            "5.10.273": "fixed",
            "5.15.223": "candidate",
            "5.15.224": "fixed",
            "6.1.190": "candidate",
            "6.1.191": "fixed",
            "6.6.160": "candidate",
            "6.6.161": "fixed",
            "6.12.114": "candidate",
            "6.12.115": "fixed",
            "6.18.59": "candidate",
            "6.18.60": "fixed",
            "7.2.13": "candidate",
            "7.2.14": "fixed",
            "7.3.0": "candidate",
            "7.3.1": "fixed",
            "7.4.0": "fixed",
            "6.12.114-vendor": "candidate",
            "broken": "unknown",
        }
        for release, expected in cases.items():
            with self.subTest(release=release):
                self.assertEqual(
                    self.run_check(f'tf99236_upstream_status "{release}"').strip(), expected
                )

    def test_candidate_requires_unprivileged_perf_access(self):
        self.assertIn("TITLE:Trace-event filter", self.run_check("checkTraceFilterCVE202699236"))
        self.assertIn("TITLE:Trace-event filter", self.run_check("checkTraceFilterCVE202699236", perf="2"))
        self.assertEqual(self.run_check("checkTraceFilterCVE202699236", perf="4"), "")
        self.assertEqual(self.run_check("checkTraceFilterCVE202699236", release="6.12.115"), "")

    def test_offline_root_is_skipped(self):
        self.assertEqual(
            self.run_check("ROOT_FOLDER=/offline; checkTraceFilterCVE202699236"), ""
        )

    def test_config_classification_keeps_line_boundaries_and_disabled_priority(self):
        cases = (
            ("", "0:unknown"),
            ("CONFIG_EVENT_TRACING=y\nCONFIG_PERF_EVENTS=y", "0:event tracing and perf enabled"),
            ("CONFIG_EVENT_TRACING=y", "0:unknown"),
            ("CONFIG_PERF_EVENTS=y", "0:unknown"),
            ("CONFIG_EVENT_TRACING=m\nCONFIG_PERF_EVENTS=y", "0:unknown"),
            ("CONFIG_EVENT_TRACING=y\nCONFIG_PERF_EVENTS=y\nCONFIG_PERF_EVENTS=n", "1:unknown"),
            ("# CONFIG_EVENT_TRACING is not set\nCONFIG_EVENT_TRACING=y\nCONFIG_PERF_EVENTS=y", "1:unknown"),
            ("# CONFIG_PERF_EVENTS is not set", "1:unknown"),
            ("CONFIG_EVENT_TRACING=n", "1:unknown"),
            ("XCONFIG_EVENT_TRACING=n\nCONFIG_EVENT_TRACING=y\nCONFIG_PERF_EVENTS=y", "0:event tracing and perf enabled"),
            ("CONFIG_EVENT_TRACING=y suffix\nCONFIG_PERF_EVENTS=y", "0:unknown"),
        )
        for config, expected in cases:
            with self.subTest(config=config):
                script = (
                    f"tf99236_config={shlex.quote(config)}; "
                    "tf99236_config_state=unknown; "
                    "tf99236_classify_config; tf99236_result=$?; "
                    "printf '%s:%s' \"$tf99236_result\" \"$tf99236_config_state\""
                )
                self.assertEqual(self.run_check(script), expected)


if __name__ == "__main__":
    unittest.main()

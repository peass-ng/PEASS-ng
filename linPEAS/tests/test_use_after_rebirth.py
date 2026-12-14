"""Read-only upstream boundary checks for the TCP/IP Use-After-Rebirth lead."""

import os
import subprocess
import unittest
from pathlib import Path


HELPER = Path(__file__).resolve().parents[1] / "builder/linpeas_parts/functions/kernel_cve_registry_checks.sh"


class UseAfterRebirthTests(unittest.TestCase):
    def run_status(self, release, cve):
        script = '. "$HELPER"; kercve_uar_status "$RELEASE" "$CVE"'
        env = dict(os.environ, HELPER=str(HELPER), RELEASE=release, CVE=cve)
        result = subprocess.run(["sh", "-c", script], env=env, text=True, capture_output=True, check=True)
        return result.stdout.strip()

    def test_independent_stable_fix_boundaries(self):
        cases = {
            "2.6.11": ("unknown", "unknown"),
            "5.10.270": ("candidate", "candidate"),
            "6.1.193": ("candidate", "candidate"),
            "6.1.194": ("fixed-upstream", "fixed-upstream"),
            "6.6.163": ("candidate", "candidate"),
            "6.6.164": ("fixed-upstream", "fixed-upstream"),
            "6.12.119": ("candidate", "candidate"),
            "6.12.120": ("fixed-upstream", "candidate"),
            "6.12.121": ("fixed-upstream", "fixed-upstream"),
            "6.18.66": ("fixed-upstream", "candidate"),
            "6.18.67": ("fixed-upstream", "fixed-upstream"),
            "7.0.0-30-generic": ("candidate", "candidate"),
            "7.3.7": ("fixed-upstream", "candidate"),
            "7.3.8": ("fixed-upstream", "fixed-upstream"),
            "7.4.0-rc1": ("fixed-upstream", "fixed-upstream"),
            "unparseable": ("unknown", "unknown"),
        }
        for release, expected in cases.items():
            with self.subTest(release=release):
                self.assertEqual((self.run_status(release, "143204"), self.run_status(release, "143466")), expected)

    def test_one_heading_only_for_a_running_linux_candidate(self):
        script = '''
. "$HELPER"
uname() { [ "$1" = -s ] && printf '%s\n' "$SYSTEM" || printf '%s\n' "$RELEASE"; }
print_3title() { printf 'TITLE:%s\n' "$1"; }
print_info() { :; }
print_list() { printf '%b' "$1"; }
E=E
SED_RED_YELLOW='&'
kercve_check_use_after_rebirth
'''
        for release, system, offline, root, heading in (
            ("7.0.0-30-generic", "Linux", "", "/", True),
            ("6.12.120", "Linux", "", "/", True),
            ("6.12.121", "Linux", "", "/", False),
            ("7.0.0-30-generic", "Darwin", "", "/", False),
            ("7.0.0-30-generic", "Linux", "/offline", "/", False),
            ("7.0.0-30-generic", "Linux", "", "/offline", False),
        ):
            with self.subTest(release=release, system=system, offline=offline, root=root):
                env = dict(os.environ, HELPER=str(HELPER), RELEASE=release, SYSTEM=system, SEARCH_IN_FOLDER=offline, ROOT_FOLDER=root)
                result = subprocess.run(["sh", "-c", script], env=env, text=True, capture_output=True, check=True)
                self.assertEqual(result.stdout.count("TITLE:Use-After-Rebirth"), int(heading))


if __name__ == "__main__":
    unittest.main()

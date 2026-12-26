"""Probe deadlines work without GNU timeout and never contact external DNS."""

import os
import shutil
import socket
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path


PARTS = Path(__file__).resolve().parents[1] / "builder" / "linpeas_parts"
DNS = PARTS / "functions/check_dns.sh"
AUDIT = [PARTS / "9_interesting_files" / name for name in (
    "24_Passwords_TTY.sh", "25_IPs_logs.sh",
)]


class ProbeDeadlineTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.bin = Path(self.temp.name)
        for command in ("bash", "xxd", "grep", "sed", "sleep"):
            executable = shutil.which(command)
            if not executable:
                self.skipTest(f"{command} is required")
            (self.bin / command).symlink_to(executable)
        self.env = {**os.environ, "PATH": str(self.bin)}

    def script(self, name, content):
        path = self.bin / name
        path.write_text("#!/bin/sh\n" + content)
        path.chmod(0o755)

    def test_dns_reply_without_timeout_returns_immediately(self):
        for shell in ("/bin/sh", "/bin/bash"):
            with self.subTest(shell=shell):
                self.dns_case(shell, reply=True)

    def test_dropped_dns_is_bounded_without_timeout(self):
        for shell in ("/bin/sh", "/bin/bash"):
            with self.subTest(shell=shell):
                self.dns_case(shell, reply=False)

    def dns_case(self, shell, reply):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as server:
            server.bind(("127.0.0.1", 0))
            server.settimeout(2)
            received = []

            def serve():
                try:
                    packet, peer = server.recvfrom(1024)
                    received.append(packet)
                    if reply:
                        server.sendto(b"\xcf\xc9\x81\x80", peer)
                except socket.timeout:
                    pass

            thread = threading.Thread(target=serve)
            thread.start()
            source = DNS.read_text().replace(
                "/dev/udp/1.1.1.1/53",
                f"/dev/udp/127.0.0.1/{server.getsockname()[1]}",
            )
            start = time.monotonic()
            try:
                result = subprocess.run(
                    [shell, "-c", source + "\ncheck_dns " + ("2" if reply else "0.2")],
                    env=self.env, text=True, capture_output=True, timeout=3,
                )
            finally:
                thread.join(timeout=3)
            elapsed = time.monotonic() - start
            self.assertTrue(received, "fixture did not receive the DNS query")
            expected = "DNS accessible\n" if reply else "DNS is not accessible\n"
            self.assertEqual(expected, result.stdout, result.stderr)
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertLess(elapsed, 1.5)

    def audit_case(self, path, mode, stalled):
        base = (PARTS / "linpeas_base/0_variables_base.sh").read_text()
        # Execute only the real helper, not the host-enumerating base script.
        helper = "bounded_command() {" + base.split("bounded_command() {", 1)[1].split("\n}\n", 1)[0] + "\n}\n"
        timeout = shutil.which("timeout")
        if mode != "fallback" and not timeout:
            self.skipTest("timeout required to emulate timeout/gtimeout")
        self.script("find", "exit 0\n")
        if stalled:
            self.script("aureport", f'exec "{sys.executable}" -c "import time; time.sleep(2)"\n')
        else:
            self.script("aureport", "echo 'sudo AUDIT_RECORD'\n")
        selected = ""
        if mode != "fallback":
            selected = str(self.bin / mode)
            # Some coreutils dispatchers reject execution via a renamed symlink.
            self.script(mode, f'exec "{timeout}" "$@"\n')
        source = path.read_text()
        self.assertIn("bounded_command 30 aureport --tty", source)
        # Shorten only the test deadline, preserving the actual helper/probe.
        source = source.replace("bounded_command 30 aureport", "bounded_command 0.2 aureport")
        prelude = f"WF_TIMEOUT='{selected}'; E=E; SED_RED='&'; print_2title() {{ :; }};\n"
        start = time.monotonic()
        try:
            result = subprocess.run(
                ["/bin/sh", "-c", prelude + helper + source],
                env=self.env, text=True, capture_output=True, timeout=3,
            )
        finally:
            if selected:
                Path(selected).unlink()
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(not stalled, "AUDIT_RECORD" in result.stdout, result.stderr)
        self.assertLess(time.monotonic() - start, 1.5)

    def test_audit_output_survives_timeout_gtimeout_and_no_utility(self):
        for path in AUDIT:
            for mode in ("timeout", "gtimeout", "fallback"):
                with self.subTest(path=path.name, mode=mode):
                    self.audit_case(path, mode, stalled=False)

    def test_stalled_audit_is_bounded_in_all_modes(self):
        for path in AUDIT:
            for mode in ("timeout", "gtimeout", "fallback"):
                with self.subTest(path=path.name, mode=mode):
                    self.audit_case(path, mode, stalled=True)

    def test_changed_shell_snippets_parse(self):
        for path in [DNS, *AUDIT]:
            for shell in ("/bin/sh", "/bin/bash"):
                with self.subTest(path=path.name, shell=shell):
                    result = subprocess.run([shell, "-n", str(path)], capture_output=True, text=True)
                    self.assertEqual(0, result.returncode, result.stderr)


if __name__ == "__main__":
    unittest.main()

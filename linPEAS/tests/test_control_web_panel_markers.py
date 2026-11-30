"""The CWP marker pass retains both distinct, bounded report lines."""

import os
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path


SOURCE = Path(__file__).resolve().parents[1] / (
    "builder/linpeas_parts/7_software_information/Control_Web_Panel.sh"
)


class ControlWebPanelMarkerTests(unittest.TestCase):
    def test_marker_groups_and_read_limit(self):
        with tempfile.TemporaryDirectory(prefix="cwp-markers-") as temp:
            root = Path(temp) / "cwpsrv"
            api = root / "var/services/user_api/v1/app/routes/api.php"
            api.parent.mkdir(parents=True)
            script = Path(temp) / "check.sh"
            script.write_text(
                "MACPEAS=; SEARCH_IN_FOLDER=; E=E; SED_RED_YELLOW=x\n"
                'print_3title() { printf "TITLE: %s\\n" "$1"; }\n'
                'print_info() { :; }\n'
                'lp_version_lt() { return 0; }\n'
                + SOURCE.read_text().replace("/usr/local/cwpsrv", str(root)),
                encoding="utf-8",
            )
            bin_dir = Path(temp) / "bin"
            bin_dir.mkdir()
            for name, body in {"rpm": "echo 1.28", "ss": ":"}.items():
                command = bin_dir / name
                command.write_text("#!/bin/sh\n" + body + "\n", encoding="utf-8")
                command.chmod(0o755)
            env = {**os.environ, "PATH": str(bin_dir) + os.pathsep + os.environ["PATH"]}
            cases = (
                (None, (), ()),
                (b"ordinary text\n", (), ()),
                (b"newpass valid_token access_token restoredatabase user_panel_dashboard newpass\n",
                 ("access_token", "newpass", "restoredatabase", "user_panel_dashboard", "valid_token"), ()),
                (b"mysql passwd shell_exec client_id authorization_code mysql\n", (),
                 ("authorization_code", "client_id", "mysql", "passwd", "shell_exec")),
                (b"\0mysql\0newpass\xffshell_exec\n", ("newpass",), ("mysql", "shell_exec")),
                (b"x" * 65530 + b"newpass" + b"shell_exec", (), ()),
            )
            for shell in ("dash", "bash"):
                if not shutil.which(shell):
                    continue
                for data, routes, cues in cases:
                    with self.subTest(shell=shell, data=data[:30] if data else data):
                        if data is None:
                            if api.exists():
                                api.unlink()
                        else:
                            api.write_bytes(data)
                        result = subprocess.run(
                            [shell, str(script)], env=env, capture_output=True,
                            text=True, timeout=5,
                        )
                        self.assertEqual(0, result.returncode, result.stderr)
                        route_line = "Readable API route markers (review authentication and input handling): "
                        cue_line = "Readable API shell/SQL markers (trace request parameters to sinks): "
                        self.assertEqual(
                            [route_line + " ".join(routes) + " "] if routes else [],
                            [line for line in result.stdout.splitlines() if line.startswith(route_line)],
                        )
                        self.assertEqual(
                            [cue_line + " ".join(cues) + " "] if cues else [],
                            [line for line in result.stdout.splitlines() if line.startswith(cue_line)],
                        )


if __name__ == "__main__":
    unittest.main()

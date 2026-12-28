"""Metadata/configuration fixtures only; no log messages or session changes."""

import os
import shlex
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


REPO = Path(__file__).resolve().parents[2]
HELPER = REPO / "linPEAS/builder/linpeas_parts/functions/checkRsyslogOmusrmsgCVE2026151656.sh"


def shell(script, env=None):
    result = subprocess.run(
        ["sh", "-c", f". {shlex.quote(str(HELPER))}\n{script}"],
        text=True, capture_output=True, timeout=5, env=env, check=False,
    )
    if result.returncode or result.stderr:
        raise AssertionError(f"exit {result.returncode}: {result.stderr}")
    return result.stdout


class RsyslogOmusrmsgTests(unittest.TestCase):
    def rule(self, text):
        with tempfile.TemporaryDirectory() as temporary:
            config = Path(temporary) / "rsyslog.conf"
            config.write_text(text)
            return shell(f"rs151656_broadcast_rule {shlex.quote(str(config))}")

    def check(self, cache, version="8.2510.0-1.fc44", processes="0 rsyslogd", **overrides):
        env = os.environ.copy()
        env.update(
            MACPEAS="", SEARCH_IN_FOLDER="", ROOT_FOLDER="/",
            PSTORAGE_RSYSLOG=str(cache),
        )
        env.update(overrides)
        return shell("\n".join([
            'print_2title() { printf "TITLE: %s\\n" "$1"; }',
            'print_info() { printf "SOURCE: %s\\n" "$1"; }',
            'uname() { printf "Linux\\n"; }',
            f"ps() {{ printf '%s\\n' {shlex.quote(processes)}; }}",
            f"rs151656_package_version() {{ printf '%s\\n' {shlex.quote(version)}; }}",
            'rsyslogd() { echo "DAEMON MUST NOT RUN" >&2; return 99; }',
            'logger() { echo "LOGGER MUST NOT RUN" >&2; return 99; }',
            "checkRsyslogOmusrmsgCVE2026151656",
            "printf ''",  # Returning from a skipped check must not exit the shell.
        ]), env)

    def test_common_legacy_broadcast_forms(self):
        for rule in (
            "*.emerg :omusrmsg:*", "*.emerg *", "*.* :omusrmsg:*;MyFormat",
            "  *.emerg\t:omusrmsg:* # notify logged-in users",
            "/* preceding comment */ *.emerg :omusrmsg:*",
        ):
            with self.subTest(rule=rule):
                self.assertEqual(self.rule(rule + "\n"), "1:legacy broadcast\n")

    def test_rainerscript_multiline_reordered_and_quoted_parameters(self):
        for rule in (
            '*.emerg action(type="omusrmsg" users="*")',
            'action (\n users = "*"\n type = "omusrmsg"\n)',
            "action(type='omusrmsg' users='*')",
            'action(/* comment */ users="*"\n # comment\n type="omusrmsg")',
            'action(type="omusrmsg" users="root")\naction(type="omusrmsg" users="*")',
        ):
            with self.subTest(rule=rule):
                self.assertIn(":RainerScript broadcast\n", self.rule(rule + "\n"))

    def test_comments_strings_module_loads_and_restricted_recipients_are_not_actions(self):
        for rule in (
            '# *.emerg :omusrmsg:*', '  # action(type="omusrmsg" users="*")',
            '/*\n*.emerg :omusrmsg:*\naction(type="omusrmsg" users="*")\n*/',
            'module(load="omusrmsg")', '*.emerg :omusrmsg:root', '*.emerg root',
            '*.emerg :omusrmsg:*root',
            'action(type="omusrmsg" users="root")',
            'action(type="omusrmsg") action(type="omfile" users="*")',
            'action(type="omfile" template="action(type=\\"omusrmsg\\" users=\\"*\\")")',
            'set $.text = "*.emerg :omusrmsg:*";',
            'action(type="omusrmsg" users="*"',  # Unclosed declaration.
        ):
            with self.subTest(rule=rule):
                self.assertEqual(self.rule(rule + "\n"), "")

    def test_limits_and_non_regular_files(self):
        self.assertEqual(self.rule("# filler\n" * 512 + "*.emerg :omusrmsg:*\n"), "")
        self.assertEqual(self.rule("x" * 2049 + "\n*.emerg :omusrmsg:*\n"), "")
        self.assertEqual(self.rule("*.emerg :omusrmsg:*\n" + "#" * 65536), "")
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            target = root / "target"
            target.write_text("*.emerg :omusrmsg:*\n")
            link = root / "rsyslog.conf"
            link.symlink_to(target)
            fifo = root / "fifo"
            os.mkfifo(fifo)
            for path in (link, fifo, root, root / "missing"):
                with self.subTest(path=path):
                    self.assertEqual(shell(f"rs151656_broadcast_rule {shlex.quote(str(path))}"), "")

    def test_upstream_version_boundary_epochs_revisions_and_unknowns(self):
        for version, expected in (
            ("7.6.0-1", "affected"), ("8.2312.0-1", "affected"),
            ("8.2612.1-1", "affected"), ("8.2612.15-1", "affected"),
            ("1:8.2612.15-2", "affected"), ("8.2612.16", "fixed"),
            ("8.2612.16-1", "fixed"), ("8.2612.17-1", "fixed"),
            ("8.2701.0-1", "fixed"), ("9.0.0-1", "fixed"),
            ("", "unknown"), ("not-a-version", "unknown"),
            ("8.2612.16~rc1-1", "unknown"), ("8.2612", "unknown"),
        ):
            with self.subTest(version=version):
                self.assertEqual(shell(f"rs151656_upstream_status {shlex.quote(version)}"), expected + "\n")

    def test_package_query_is_targeted_installed_only_and_sanitized(self):
        with tempfile.TemporaryDirectory() as temporary:
            bindir = Path(temporary)
            query = bindir / "dpkg-query"
            query.write_text(
                '#!/bin/sh\n'
                '[ "$#" = 3 ] && [ "$1" = -W ] && [ "$3" = rsyslog ] || exit 2\n'
                'printf "%s\\n" "$QUERY_OUTPUT"\n'
            )
            query.chmod(0o755)
            env = os.environ.copy()
            env["PATH"] = f"{bindir}:{env.get('PATH', '')}"
            for output, expected in (
                ("installed 8.2510.0-1", "8.2510.0-1\n"),
                ("config-files 8.2510.0-1", ""),
                ("not-installed", ""),
                ("installed $(DO_NOT_RUN)", ""),
                ("installed 8.2510.0-1 extra", ""),
            ):
                with self.subTest(output=output):
                    env["QUERY_OUTPUT"] = output
                    self.assertEqual(shell("rs151656_package_version", env), expected)

    def test_positive_correlation_is_redacted_and_read_only(self):
        with tempfile.TemporaryDirectory(prefix="rsyslog fixture ") as temporary:
            root = Path(temporary)
            config = root / "rsyslog.conf"
            content = 'module(load="imuxsock")\n*.emerg :omusrmsg:*\n$Secret DO_NOT_PRINT\n'
            config.write_text(content)
            before = config.stat()
            output = self.check(config)
            self.assertEqual(config.read_text(), content)
            self.assertEqual(config.stat().st_mtime_ns, before.st_mtime_ns)
        self.assertIn("review candidate (CVE-2026-151656)", output)
        self.assertIn(f"{config}:2:legacy broadcast", output)
        self.assertIn("Vendor backports and running binary version unverified", output)
        self.assertIn("not proof of exploitability", output)
        self.assertNotIn("DO_NOT_PRINT", output)
        self.assertNotIn("$Secret", output)
        self.assertEqual(output.count("TITLE:"), 1)

    def test_nonroot_unrelated_absent_and_fixed_daemons_are_quiet(self):
        with tempfile.TemporaryDirectory() as temporary:
            config = Path(temporary) / "rsyslog.conf"
            config.write_text("*.emerg :omusrmsg:*\n")
            for processes in ("", "104 rsyslogd", "0 syslogd", "0 rsyslogd-helper"):
                with self.subTest(processes=processes):
                    self.assertEqual(self.check(config, processes=processes), "")
            self.assertEqual(self.check(config, version="8.2612.16-1"), "")
            self.assertIn("Installed rsyslog package: unknown", self.check(config, version=""))
            config.write_text("# *.emerg :omusrmsg:*\n")
            self.assertEqual(self.check(config), "")

    def test_offline_macos_and_missing_discovery_are_quiet(self):
        for overrides in (
            {"SEARCH_IN_FOLDER": "/fixture"}, {"ROOT_FOLDER": "/fixture/"},
            {"MACPEAS": "1"}, {"PSTORAGE_RSYSLOG": ""},
        ):
            with self.subTest(overrides=overrides):
                self.assertEqual(self.check("/etc/rsyslog.conf", **overrides), "")
        self.assertEqual(shell("uname() { echo Darwin; }; checkRsyslogOmusrmsgCVE2026151656"), "")

    def test_dropins_file_cap_findings_cap_and_no_recursion(self):
        with tempfile.TemporaryDirectory() as temporary:
            configs = Path(temporary) / "rsyslog.d"
            configs.mkdir()
            for number in range(33):
                (configs / f"{number:02}.conf").write_text("# no action\n")
            (configs / "32.conf").write_text("*.emerg :omusrmsg:*\n")
            self.assertEqual(self.check(configs), "")
            nested = configs / "nested"
            nested.mkdir()
            (nested / "rule.conf").write_text("*.emerg :omusrmsg:*\n")
            (configs / "00.conf").write_text("*.emerg :omusrmsg:*\n")
            output = self.check(configs)
            self.assertIn("00.conf:1:legacy broadcast", output)
            self.assertNotIn("32.conf", output)
            self.assertNotIn("nested", output)
            for number in range(12):
                (configs / f"{number:02}.conf").write_text("*.emerg :omusrmsg:*\n")
            self.assertEqual(self.check(configs).count(":1:legacy broadcast"), 8)

    def test_catalog_generates_narrow_cached_storage_not_a_second_content_check(self):
        sys.path.insert(0, str(REPO / "linPEAS"))
        from builder.src.linpeasBuilder import LinpeasBuilder
        from builder.src.peasLoaded import PEASLoaded

        loaded = PEASLoaded()
        record = next(item for item in loaded.peasrecords if item.name == "Rsyslog")
        self.assertFalse(record.auto_check)
        builder = LinpeasBuilder.__new__(LinpeasBuilder)
        builder.ploaded = loaded
        builder.bash_find_f_vars = {"FIND_ETC"}
        builder.bash_find_d_vars = {"FIND_DIR_ETC"}
        builder.bash_storages = set()
        storage = next(line for line in builder._LinpeasBuilder__generate_storages()
                       if line.startswith("PSTORAGE_RSYSLOG="))
        env = os.environ.copy()
        env.update(
            ROOT_FOLDER="/",
            FIND_ETC="/etc/rsyslog.conf\n/etc/nested/rsyslog.conf\n/etc/nested/etc/rsyslog.conf\n/etc/other.conf",
            FIND_DIR_ETC="/etc/rsyslog.d\n/etc/nested/rsyslog.d\n/etc/nested/etc/rsyslog.d",
        )
        output = shell(storage + '\nprintf "%s\\n" "$PSTORAGE_RSYSLOG"', env)
        self.assertEqual(output.splitlines(), ["/etc/rsyslog.conf", "/etc/rsyslog.d"])


if __name__ == "__main__":
    unittest.main()

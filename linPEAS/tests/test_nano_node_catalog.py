"""Nano node files: RPC control flag shown in red, wallet store only listed."""

import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

import yaml


ROOT = Path(__file__).resolve().parents[2]
TITLE = "Nano node"


class NanoNodeCatalogTests(unittest.TestCase):
    def test_catalog_entries_and_generated_output(self):
        catalog = yaml.safe_load((ROOT / "build_lists/sensitive_files.yaml").read_text())
        records = [item["value"] for item in catalog["search"] if item["name"] == TITLE]
        self.assertEqual(1, len(records))
        group = records[0]
        self.assertTrue(group["config"]["auto_check"])
        entries = {item["name"]: item["value"] for item in group["files"]}
        self.assertEqual({"config-rpc.toml", "wallets.ldb"}, entries.keys())
        self.assertTrue(entries["wallets.ldb"]["just_list_file"])
        self.assertNotIn("just_list_file", entries["config-rpc.toml"])
        for value in entries.values():
            self.assertEqual("f", value["type"])
            self.assertEqual(["common"], value["search_in"])

        sys.path.insert(0, str(ROOT / "linPEAS"))
        from builder.src.linpeasBuilder import LinpeasBuilder
        from builder.src.peasLoaded import PEASLoaded

        builder = LinpeasBuilder.__new__(LinpeasBuilder)
        builder.ploaded = PEASLoaded()
        builder.hidden_files = set()
        builder.bash_find_f_vars = set()
        builder.bash_find_d_vars = set()
        builder.bash_storages = set()
        builder._LinpeasBuilder__get_files_to_search()
        builder._LinpeasBuilder__generate_finds()
        builder._LinpeasBuilder__generate_storages()
        section = builder._LinpeasBuilder__generate_sections()[TITLE]
        self.assertEqual(0, subprocess.run(["sh", "-n"], input=section, text=True,
                                           capture_output=True, timeout=2).returncode)

        with tempfile.TemporaryDirectory() as tmp:
            data = Path(tmp) / "Nano"
            data.mkdir()
            rpc = data / "config-rpc.toml"
            rpc.write_text(
                "# Enable or disable control-level requests.\n"
                "#enable_control = false\n"
                "\n"
                "address = \"::1\"\n"
                "enable_control = true\n"
            )
            wallets = data / "wallets.ldb"
            wallets.write_bytes(b"DO_NOT_PRINT_WALLET_BYTES")
            result = subprocess.run(
                ["sh", "-c", "print_2title() { :; }; " + section],
                env={**os.environ,
                     "PSTORAGE_NANO_NODE": "%s\n%s\n" % (rpc, wallets),
                     "E": "E", "SED_RED": "RED(&)"},
                text=True, capture_output=True, timeout=2,
            )
            self.assertEqual(0, result.returncode, result.stderr)
            self.assertIn(str(rpc.parent), result.stdout)
            self.assertIn("RED(enable_control = true)", result.stdout)
            self.assertIn('address = "::1"', result.stdout)
            self.assertNotIn("control-level requests", result.stdout)
            self.assertIn("RED(wallets.ldb)", result.stdout)
            self.assertNotIn("DO_NOT_PRINT_WALLET_BYTES", result.stdout)


if __name__ == "__main__":
    unittest.main()

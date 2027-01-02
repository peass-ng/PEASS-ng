import unittest
from datetime import datetime, timezone
from unittest.mock import patch
from urllib.error import HTTPError

import build_lists.update_windows_version_defs as updater

from build_lists.update_windows_version_defs import (
    RawEntry,
    add_server_2022_fixed_build_indicator,
    build_definitions,
)
from build_lists.validate_windows_version_defs import validate_entry


class NvdFeedAvailabilityTests(unittest.TestCase):
    def setUp(self):
        clock = patch.object(updater, "datetime")
        self.clock = clock.start()
        self.addCleanup(clock.stop)
        self.clock.now.return_value = datetime(2027, 1, 1, tzinfo=timezone.utc)

    @staticmethod
    def download_error(year, status):
        error = RuntimeError("Feed download failed")
        error.__cause__ = HTTPError(
            updater.NVD_FEED_URL_TEMPLATE.format(year=year), status, "HTTP error", {}, None
        )
        return error

    def test_unpublished_current_year_does_not_discard_previous_feeds(self):
        missing = self.download_error(2027, 404)

        def download(url, **kwargs):
            if "2027" in url:
                raise missing
            return b"published feed"

        with patch.object(updater, "download_bytes", side_effect=download), patch.object(
            updater, "extract_exploit_ids_from_feed", return_value={"CVE-2026-1234"}
        ) as extract, self.assertLogs(level="WARNING") as logs:
            result = updater.load_nvd_exploit_ids(
                start_year=2026, end_year=2027, timeout=1, retries=1, max_workers=2
            )
        self.assertEqual(result, {"CVE-2026-1234"})
        extract.assert_called_once_with(b"published feed", year=2026)
        self.assertIn("not published yet", " ".join(logs.output))

    def test_missing_historical_and_future_feeds_still_fail(self):
        for year in (2026, 2028):
            with self.subTest(year=year):
                error = self.download_error(year, 404)
                with patch.object(updater, "download_bytes", side_effect=error):
                    with self.assertRaises(RuntimeError) as raised:
                        updater.fetch_nvd_year(year, timeout=1, retries=1)
                self.assertIs(raised.exception, error)

    def test_other_current_year_download_errors_still_fail(self):
        errors = [self.download_error(2027, status) for status in (403, 429, 500, 503)]
        errors.append(RuntimeError("Connection timed out"))
        for error in errors:
            with self.subTest(error=error.__cause__):
                with patch.object(updater, "download_bytes", side_effect=error):
                    with self.assertRaises(RuntimeError) as raised:
                        updater.fetch_nvd_year(2027, timeout=1, retries=1)
                self.assertIs(raised.exception, error)

    def test_published_current_year_is_parsed_normally(self):
        with patch.object(updater, "download_bytes", return_value=b"published feed"), patch.object(
            updater, "extract_exploit_ids_from_feed", return_value={"CVE-2027-1234"}
        ) as extract:
            result = updater.fetch_nvd_year(2027, timeout=1, retries=1)
        self.assertEqual(result, {"CVE-2027-1234"})
        extract.assert_called_once_with(b"published feed", year=2027)

    def test_real_downloader_preserves_http_error_cause(self):
        error = HTTPError("https://example.invalid/feed", 404, "Not Found", {}, None)
        with patch.object(updater, "urlopen", side_effect=error):
            with self.assertRaises(RuntimeError) as raised:
                updater.download_bytes("https://example.invalid/feed", timeout=1, retries=1)
        self.assertIs(raised.exception.__cause__, error)


class WindowsVersionDefinitionsTests(unittest.TestCase):
    def test_server_2022_fixed_build_comes_from_cna_range(self):
        data = {}
        record = {
            "cveMetadata": {"cveId": "CVE-2024-30088"},
            "containers": {"cna": {"affected": [{
                "vendor": "Microsoft",
                "product": "Windows Server 2022",
                "platforms": ["x64-based Systems"],
                "versions": [{"version": "10.0.20348.0", "lessThan": "10.0.20348.2527", "status": "affected"}],
            }]}},
        }
        add_server_2022_fixed_build_indicator(data, record)
        indicator = data["fixed_build_indicators"]["CVE-2024-30088"]
        self.assertEqual((indicator["build"], indicator["fixed_ubr"], indicator["fixed_kb"]),
                         (20348, 2527, "5039227"))
        record["containers"]["cna"]["affected"][0]["versions"][0]["lessThan"] = "10.0.20348.2528"
        with self.assertRaises(ValueError):
            add_server_2022_fixed_build_indicator({}, record)

    def test_non_cve_advisories_do_not_break_generated_definitions(self):
        def entry(identifier, kb):
            return RawEntry(
                cve=identifier,
                kb=kb,
                product="Adobe Flash Player on Windows 10 Version 1511 for 32-bit Systems",
                severity="Critical",
                impact="Remote Code Execution",
                supersedes=("1234567",),
            )

        data = build_definitions(
            [entry("ADV160008", "2345678"), entry("CVE-2016-1234", "3456789")],
            {"ADV160008", "CVE-2016-1234"},
            "20261001",
        )
        vulnerabilities = data["products"]["Adobe Flash Player on Windows 10 Version 1511 for 32-bit Systems"]
        self.assertEqual([v["cve"] for v in vulnerabilities], ["CVE-2016-1234"])
        validate_entry("Windows", 0, vulnerabilities[0])
        self.assertEqual(data["kb_supersedes"]["2345678"], ["1234567"])


if __name__ == "__main__":
    unittest.main()

"""Tests for apicompat.py: the baseline download (timeout, retries, SHA-256 pin) and the derived strict mode.

Run: python3 -m unittest scripts/test_apicompat_download.py
"""
import io
import shutil
import subprocess
import pathlib
import socket
import sys
import tempfile
import unittest
import urllib.error

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
import apicompat  # noqa: E402


class Response(io.BytesIO):
    def __enter__(self):
        return self

    def __exit__(self, *exc):
        self.close()


class DownloadTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.TemporaryDirectory()
        self.dest = pathlib.Path(self.dir.name) / "p.nupkg"
        self.sleeps = []

    def tearDown(self):
        self.dir.cleanup()

    def run_download(self, opener):
        apicompat.download("https://example.invalid/p.nupkg", self.dest, opener=opener, sleep=self.sleeps.append)

    def test_every_attempt_passes_the_timeout(self):
        seen = []

        def opener(url, timeout=None):
            seen.append(timeout)
            return Response(b"data")

        self.run_download(opener)

        self.assertEqual([apicompat.DOWNLOAD_TIMEOUT_SECONDS], seen)
        self.assertEqual(60, apicompat.DOWNLOAD_TIMEOUT_SECONDS)
        self.assertEqual(b"data", self.dest.read_bytes())

    def test_a_stalled_attempt_is_retried_with_backoff_then_succeeds(self):
        calls = []

        def opener(url, timeout=None):
            calls.append(timeout)
            if len(calls) < 3:
                raise socket.timeout("timed out")
            return Response(b"ok")

        self.run_download(opener)

        self.assertEqual(3, len(calls))
        self.assertEqual(2, len(self.sleeps))
        self.assertLess(self.sleeps[0], self.sleeps[1])
        self.assertEqual(b"ok", self.dest.read_bytes())

    def test_three_failures_exit_with_a_clear_message_and_leave_no_partial_file(self):
        def opener(url, timeout=None):
            raise urllib.error.URLError("unreachable")

        with self.assertRaises(SystemExit) as raised:
            self.run_download(opener)

        message = str(raised.exception)
        self.assertIn("after 3 attempts", message)
        self.assertIn("https://example.invalid/p.nupkg", message)
        self.assertFalse(self.dest.exists())

    def test_a_read_that_stalls_midway_is_retried(self):
        class Stalls(Response):
            def read(self, *a):
                raise socket.timeout("read timed out")

        calls = []

        def opener(url, timeout=None):
            calls.append(1)
            return Stalls(b"x") if len(calls) == 1 else Response(b"good")

        self.run_download(opener)

        self.assertEqual(b"good", self.dest.read_bytes())

    def test_every_pin_is_a_sha256_hex_digest(self):
        self.assertTrue(all(len(v) == 64 and int(v, 16) >= 0 for v in apicompat.BASELINE_SHA256.values()))

    def test_download_mode_refuses_a_package_without_a_pin(self):
        with self.assertRaises(SystemExit) as raised:
            apicompat.fetch("TabTabGo.WebStream.NotPinned")

        self.assertIn("No pinned SHA-256", str(raised.exception))

    def test_every_package_is_listed_once_with_the_expected_ids(self):
        ids = [package for package, _, _ in apicompat.PACKAGES]

        self.assertEqual(len(ids), len(set(ids)))
        self.assertEqual(8, len(ids))
        self.assertTrue(all(i.startswith("TabTabGo.WebStream") for i in ids))


class StrictModeTests(unittest.TestCase):
    def test_a_suppression_citing_a_webstream_row_is_counted_as_cited(self):
        xml = "<!-- WB1: net10.0 only -->\n<Suppression></Suppression>\n<!-- WB2: x -->\n<Suppression></Suppression>"

        self.assertEqual(2, apicompat.citations(xml))
        self.assertEqual(0, apicompat.citations("<!-- SB1: old -->\n<Suppression></Suppression>"))

    def run_main_with_a_suppression_file(self, xml, strict=False):
        from unittest import mock

        with tempfile.TemporaryDirectory() as folder:
            compat = pathlib.Path(folder)
            (compat / "Lib.suppressions.xml").write_text(xml)
            clean = subprocess.CompletedProcess([], 0, stdout="", stderr="")
            with mock.patch.object(apicompat, "COMPAT", compat), \
                    mock.patch.object(apicompat, "PACKAGES", [("Lib", "Lib", "net8.0")]), \
                    mock.patch.object(apicompat, "paths", lambda *a, **k: ("Lib", compat, compat)), \
                    mock.patch.object(apicompat, "tool", lambda *a: clean), \
                    mock.patch.object(apicompat, "fetch", lambda *a, **k: compat), \
                    mock.patch.object(apicompat, "reference_args", lambda *a, **k: ""), \
                    mock.patch.object(apicompat, "STRICT", strict), \
                    mock.patch.object(sys, "argv", ["apicompat.py"]), \
                    mock.patch("sys.stdout", new_callable=io.StringIO):
                return apicompat.main()

    def test_main_accepts_a_suppression_file_whose_every_entry_cites_a_row(self):
        self.assertEqual(0, self.run_main_with_a_suppression_file("<!-- WB1: net10.0 -->\n<Suppression></Suppression>"))

    def test_main_fails_a_suppression_file_with_an_uncited_entry(self):
        self.assertEqual(1, self.run_main_with_a_suppression_file("<Suppression></Suppression>"))

    def test_a_patch_release_carries_no_suppression_file(self):
        self.assertEqual(1, self.run_main_with_a_suppression_file("<!-- WB1: net10.0 -->\n<Suppression></Suppression>", strict=True))

    def test_strict_mode_is_derived_from_the_baseline_and_the_version(self):
        self.assertTrue(apicompat.derive_strict("10.0.0", "10.0.1"))
        self.assertTrue(apicompat.derive_strict("8.0.0", "8.0.1"))
        self.assertFalse(apicompat.derive_strict("10.0.1", "11.0.0"))
        self.assertFalse(apicompat.derive_strict("10.0.1", "10.1.0"))

    def test_this_line_runs_strict_because_it_is_a_patch_of_its_baseline(self):
        self.assertEqual("10.0.0", apicompat.BASELINE)
        self.assertTrue(apicompat.derive_strict(apicompat.BASELINE, apicompat.current_version()))
        self.assertEqual(apicompat.derive_strict(apicompat.BASELINE, apicompat.current_version()), apicompat.STRICT)

    def test_only_the_assembly_identity_rule_is_disabled_and_only_in_strict_mode(self):
        self.assertEqual(["--noWarn", "CP0003", "--strict-mode"], apicompat.tool_args(True))
        self.assertEqual([], apicompat.tool_args(False))
        self.assertNotIn("CP1002", " ".join(apicompat.tool_args(True) + apicompat.tool_args(False)))

    def test_the_version_is_read_from_the_build_props(self):
        with tempfile.TemporaryDirectory() as folder:
            props = pathlib.Path(folder) / "Directory.Build.props"
            props.write_text("<Project><PropertyGroup><Version>10.0.1</Version></PropertyGroup></Project>")
            self.assertEqual("10.0.1", apicompat.current_version(props))
            props.write_text("<Project><PropertyGroup><VersionPrefix>11.0.0</VersionPrefix></PropertyGroup></Project>")
            self.assertEqual("11.0.0", apicompat.current_version(props))
            props.write_text("<Project />")
            with self.assertRaises(SystemExit):
                apicompat.current_version(props)

    @unittest.skipUnless(shutil.which("dotnet"), "dotnet is not installed")
    def test_an_extra_public_member_fails_in_strict_mode_and_an_identical_assembly_passes(self):
        with tempfile.TemporaryDirectory() as folder:
            root = pathlib.Path(folder)

            def build(name, members):
                project = root / name
                project.mkdir()
                (project / f"{name}.csproj").write_text(
                    "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework>"
                    "<AssemblyName>Lib</AssemblyName></PropertyGroup></Project>")
                (project / "Lib.cs").write_text("public class C { " + members + " }")
                subprocess.run(["dotnet", "build", str(project), "-c", "Release", "-o", str(project / "out"), "-nologo", "-v", "q"],
                               check=True, capture_output=True)
                return project / "out"

            left = build("left", "public int A() => 1;")
            same = build("same", "public int A() => 1;")
            more = build("more", "public int A() => 1; public int B() => 2;")

            def compare(right):
                return apicompat.tool("--left-assembly", str(left / "Lib.dll"), "--right-assembly", str(right / "Lib.dll"))

            self.assertEqual(0, compare(same).returncode)
            result = compare(more)
            self.assertIn("CP0002", result.stdout + result.stderr)


if __name__ == "__main__":
    unittest.main()

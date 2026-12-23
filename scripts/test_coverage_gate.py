"""Tests for the coverage gate (scripts/coverage-gate.py), including BL-20: a clone whose own path contains
/server/src/ must still merge each source file on one key and exclude only test sources.

Run: python3 -m unittest scripts/test_coverage_gate.py
"""
import pathlib
import subprocess
import sys
import tempfile
import unittest
from xml.sax.saxutils import quoteattr

GATE = pathlib.Path(__file__).resolve().parent / "coverage-gate.py"


def report(classes):
    """A minimal Cobertura report; classes = [(filename, [(line, hits, condition-coverage or None), ...]), ...]."""
    body = []
    for filename, lines in classes:
        rows = "".join(
            f'<line number="{n}" hits="{h}"' + (f' branch="True" condition-coverage="{c}"' if c else "") + " />"
            for n, h, c in lines)
        body.append(f"<class filename={quoteattr(filename)}><lines>{rows}</lines></class>")
    return f"<coverage><packages><package><classes>{''.join(body)}</classes></package></packages></coverage>"


class CoverageGateTests(unittest.TestCase):
    def gate(self, *reports, name="coverage.cobertura.xml", expected=None):
        with tempfile.TemporaryDirectory() as results:
            for i, xml in enumerate(reports):
                folder = pathlib.Path(results) / f"run{i}"
                folder.mkdir()
                (folder / name.format(i=i)).write_text(xml)
            count = len(reports) if expected is None else expected
            return subprocess.run([sys.executable, str(GATE), results, "--expected-reports", str(count)], text=True,
                                  capture_output=True)

    def test_CloneUnderSrcParent_MergesAbsoluteRelativeAndWindowsPaths(self):
        # BL-20: with .index() the absolute path keyed on a clone path that contains /server/src/, so the file counted twice
        # (line 75 %, branch 50 % here instead of 100 %).
        source = "src/TabTabGo.WebStream/Model/UserIdData.cs"
        result = self.gate(
            report([(f"/home/dev/src/clone-v8/server/{source}", [(1, 1, None), (2, 0, "50% (1/2)")])]),
            report([(source, [(2, 3, "100% (2/2)")])]),
            report([("D:\\a\\TabTabGo.WebStream\\TabTabGo.WebStream\\server\\src\\TabTabGo.WebStream\\Model\\UserIdData.cs",
                     [(1, 1, None)])]),
        )

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("line coverage   100.00%", result.stdout)
        self.assertIn("branch coverage 100.00%", result.stdout)

    def test_TestSources_ExcludedOnRepositoryPart_NotOnClonePath(self):
        # A parent folder named "Tests" used to exclude every file; test and TestKit sources still never count, and
        # third-party sources (coverlet.MTP) are ignored.
        clone = "/home/Tests/WebStream-v8"
        result = self.gate(report([
            (f"{clone}/server/src/TabTabGo.WebStream.SignalR/Hub.cs", [(1, 1, None), (2, 1, None)]),
            (f"{clone}/server/test/TabTabGo.WebStream.SignalR.Tests/HubTests.cs", [(1, 0, None)]),
            (f"{clone}/server/test/TabTabGo.WebStream.TestKit/Kit.cs", [(1, 0, None)]),
            ("/_/src/Docker.DotNet/DockerClient.cs", [(1, 0, None)]),
        ]))

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)
        self.assertIn("line coverage   100.00%", result.stdout)

    def test_BelowThreshold_Fails(self):
        result = self.gate(report([
            ("/home/dev/TabTabGo.WebStream/server/src/TabTabGo.WebStream/Model/WebStreamMessage.cs",
             [(1, 1, None), (2, 0, None)]),
        ]))

        self.assertNotEqual(0, result.returncode)
        self.assertIn("line coverage    50.00%", result.stdout)
        self.assertIn("below threshold", result.stderr)

    ONE = report([("/home/dev/TabTabGo.WebStream/server/src/TabTabGo.WebStream/Model/WebStreamMessage.cs", [(1, 1, None)])])

    def test_PrefixedReportNames_AreRead(self):
        result = self.gate(self.ONE, self.ONE, name="TabTabGo.WebStream.Tests{i}.coverage.cobertura.221225101010123.xml")

        self.assertEqual(0, result.returncode, result.stdout + result.stderr)

    def test_FewerReportsThanExpected_FailsClosed(self):
        result = self.gate(self.ONE, expected=2)

        self.assertNotEqual(0, result.returncode)
        self.assertIn("found 1 coverage report(s), expected 2", result.stderr)

    def test_MoreReportsThanExpected_FailsClosed(self):
        result = self.gate(self.ONE, self.ONE, expected=1)

        self.assertNotEqual(0, result.returncode)

    def test_DefaultExpectation_IsOneReportPerTestProject(self):
        with tempfile.TemporaryDirectory() as results:
            (pathlib.Path(results) / "coverage.cobertura.xml").write_text(self.ONE)
            result = subprocess.run([sys.executable, str(GATE), results], text=True, capture_output=True)

        self.assertNotEqual(0, result.returncode)
        self.assertIn("expected 9", result.stderr)


if __name__ == "__main__":
    unittest.main()

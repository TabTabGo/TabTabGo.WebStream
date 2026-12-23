#!/usr/bin/env python3
"""Fail when merged Cobertura coverage of src/ assemblies is below the thresholds (spec FR-9).

Usage: coverage-gate.py <results-dir> [--line 85] [--branch 75] [--expected-reports N]
Reads every *coverage.cobertura*.xml under the directory (coverlet.MTP: <prefix>.coverage.cobertura.<stamp>.xml; server/test/Directory.Build.props
gives every test project its own prefix, because two hosts finishing in the same millisecond used to overwrite each other's report); test and TestKit assemblies are ignored. Lines and branches
are merged per (file, line) across reports so the same source covered by several test projects counts once.
"""
import argparse
import pathlib
import re
import sys
import xml.etree.ElementTree as ET

parser = argparse.ArgumentParser()
parser.add_argument("results")
parser.add_argument("--line", type=float, default=85.0)
parser.add_argument("--branch", type=float, default=75.0)
parser.add_argument("--expected-reports", type=int,
                    help="how many reports must be found; default: one per test project (server/test/*/*Tests.csproj)")
args = parser.parse_args()

reports = sorted(pathlib.Path(args.results).rglob("*coverage.cobertura*.xml"))
expected = args.expected_reports
if expected is None:
    expected = len(list((pathlib.Path(__file__).resolve().parent.parent / "server" / "test").glob("*/*Tests.csproj")))
# Fail closed: a report that was overwritten or never written must not make the figures look better or worse than they are.
if len(reports) != expected:
    sys.exit(f"coverage-gate: found {len(reports)} coverage report(s), expected {expected} (one per test project)")

SOURCE_ROOT = re.compile(r"/src/(TabTabGo\.WebStream|MessageStorage/|Notification/)")

lines = {}      # (file, number) -> hits
branches = {}   # (file, number) -> (covered, total) maximum seen
for report in reports:
    for cls in ET.parse(report).getroot().iter("class"):
        filename = "/" + cls.get("filename", "").replace("\\", "/")
        # Only this repository's own sources (coverlet.MTP also reports third-party assemblies whose deterministic source paths
        # also contain /src/). The report holds a path relative to server/ or an absolute one; either way the repository part
        # starts at the LAST /src/<package folder>, so a clone whose own path contains /src/ still gets one key per file (BL-20).
        found = list(SOURCE_ROOT.finditer(filename))
        if not found:
            continue
        filename = filename[found[-1].start() + 1 :]
        # Test and TestKit sources are excluded on the repository-relative part, never on the clone's own path.
        if "Tests" in filename or "TestKit" in filename:
            continue
        for line in cls.iter("line"):
            key = (filename, line.get("number"))
            lines[key] = max(lines.get(key, 0), int(line.get("hits", "0")))
            cond = line.get("condition-coverage")
            if cond and "(" in cond:
                covered, total = cond.split("(")[1].rstrip(")").split("/")
                old = branches.get(key, (0, 0))
                branches[key] = (max(old[0], int(covered)), max(old[1], int(total)))

if not lines:
    sys.exit("coverage-gate: no coverage data found")
line_rate = 100.0 * sum(1 for h in lines.values() if h > 0) / len(lines)
total_branches = sum(t for _, t in branches.values())
branch_rate = 100.0 * sum(c for c, _ in branches.values()) / total_branches if total_branches else 100.0
print(f"line coverage   {line_rate:6.2f}%  (gate {args.line}%)")
print(f"branch coverage {branch_rate:6.2f}%  (gate {args.branch}%)")
if line_rate < args.line or branch_rate < args.branch:
    sys.exit("coverage-gate: below threshold")

"""Tests for the release verification logic (scripts/release_verify.py) and for the workflows that call it.

Run: python3 -m unittest scripts/test_release_verify.py
"""
import json
import pathlib
import re
import subprocess
import sys
import tempfile
import unittest
import zipfile

SCRIPTS = pathlib.Path(__file__).resolve().parent
REPO = SCRIPTS.parent
sys.path.insert(0, str(SCRIPTS))
import release_verify as rv  # noqa: E402


def props(tfm: str, version: str) -> str:
    return f"<Project><PropertyGroup><TargetFramework>{tfm}</TargetFramework><Version>{version}</Version></PropertyGroup></Project>"


def branches(*names: str) -> str:
    return "\n".join(f"  origin/{n}" for n in names)


class TagTests(unittest.TestCase):
    CASES = [
        ("v8.0.0", "net8.0", "8.0.0", "releases/v8.0.x/v8.0.0"),
        ("v10.0.0", "net10.0", "10.0.0", "releases/v10.0.x/v10.0.0"),
        ("v11.0.0", "net11.0", "11.0.0", "releases/v11.0.x/v11.0.0"),
        ("v11.2.3", "net11.0", "11.2.3", "releases/v11.2.x/v11.2.3"),
    ]

    def test_valid_tags_pass(self):
        for tag, tfm, declared, branch in self.CASES:
            with self.subTest(tag=tag):
                result = rv.check_tag(tag, props(tfm, declared), branches("main", branch))
                self.assertEqual(tag[1:], result.version)

    def test_the_declared_version_must_equal_the_tag_version(self):
        with self.assertRaises(rv.ReleaseError):
            rv.check_tag("v11.0.0", props("net11.0", "11.0.0-rc.1"), branches("releases/v11.0.x/v11.0.0"))
        with self.assertRaises(rv.ReleaseError):
            rv.check_tag("v11.0.1", props("net11.0", "11.0.0"), branches("releases/v11.0.x/v11.0.1"))

    def test_target_framework_major_must_match_the_tag_major(self):
        with self.assertRaises(rv.ReleaseError):
            rv.check_tag("v10.0.0", props("net8.0", "10.0.0"), branches("releases/v10.0.x/v10.0.0"))
        with self.assertRaises(rv.ReleaseError):
            rv.check_tag("v11.0.0", props("net10.0", "11.0.0"), branches("releases/v11.0.x/v11.0.0"))

    def test_the_commit_must_be_on_a_release_branch_of_the_same_major_minor(self):
        for bad in ("releases/v10.0.x/v10.0.0", "releases/v11.1.x/v11.1.0", "feature/x", "main"):
            with self.subTest(branch=bad), self.assertRaises(rv.ReleaseError):
                rv.check_tag("v11.0.0", props("net11.0", "11.0.0"), branches(bad))

    def test_pre_release_and_build_metadata_tags_are_refused_with_the_stable_only_message(self):
        # Every release is stable: no -rc / -beta / -alpha / -preview tag and no +build metadata, even when Directory.Build.props
        # declares the same version and the branch exists.
        for tag in ("v11.0.0-rc.1", "v11.0.0-beta.1", "v11.0.0-alpha.1", "v11.0.0-preview.1", "v11.0.0-rc", "v1.2.3-gamma.1",
                    "v11.0.0-rc.1-x", "v1.2.3-rc.01", "v1.2.3-rc.0", "v11.0.0+x", "v11.0.0+build.5", "v11.0.0-rc.1+x"):
            with self.subTest(tag=tag):
                with self.assertRaises(rv.ReleaseError) as raised:
                    rv.parse_tag(tag)
                self.assertIn("only stable vMAJOR.MINOR.PATCH tags are released", str(raised.exception))
                with self.assertRaises(rv.ReleaseError):
                    rv.check_tag(tag, props("net11.0", tag[1:]), branches("releases/v11.0.x/v11.0.0"))

    def test_malformed_tags_are_refused(self):
        for tag in ("v11.0", "11.0.0", "v1.2.3\nextra", "v1.2.3 ", "v1.2.3-\nrc", ""):
            with self.subTest(tag=repr(tag)), self.assertRaises(rv.ReleaseError):
                rv.parse_tag(tag)


class TagStrictnessTests(unittest.TestCase):
    def test_non_ascii_digits_and_leading_zeros_are_refused(self):
        # \d matches Arabic-Indic digits and the old pattern accepted leading zeros: v010.0.0 is not canonical.
        for tag in ("v\u0661\u0660.0.0", "v010.0.0", "v1.02.3", "v1.2.03", "v00.0.0"):
            with self.subTest(tag=ascii(tag)), self.assertRaises(rv.ReleaseError):
                rv.parse_tag(tag)

    def test_zero_components_are_fine(self):
        for tag in ("v0.0.0", "v10.0.10", "v1.2.3"):
            with self.subTest(tag=tag):
                self.assertEqual(tag[1:], rv.parse_tag(tag).version)


class AuditGateTests(unittest.TestCase):
    CLEAN_V = "The given project `A` has no vulnerable packages given the current sources.\nThe given project `B` has no vulnerable packages given the current sources.\n"
    CLEAN_D = "The given project `A` has no deprecated packages given the current sources.\n"

    def test_clean_output_passes(self):
        rv.check_audit(self.CLEAN_V, "vulnerable")
        rv.check_audit(self.CLEAN_D, "deprecated")

    def test_findings_fail(self):
        with self.assertRaises(rv.ReleaseError):
            rv.check_audit(self.CLEAN_V + "Project `C` has the following vulnerable packages\n   > Foo 1.0.0 High\n", "vulnerable")
        with self.assertRaises(rv.ReleaseError):
            rv.check_audit(self.CLEAN_D + "Project `C` has the following deprecated packages\n   > Foo 1.0.0 Legacy\n", "deprecated")

    def test_an_unreachable_vulnerability_source_fails_closed(self):
        # dotnet list exits 0 and prints a warning when it cannot read the audit data: that must not pass.
        for text in (
            self.CLEAN_V + "warning NU1900: Error occurred while getting package vulnerability data: Unable to load the service index for source https://api.nuget.org/v3/index.json.\n",
            "warning NU1900: Error occurred while getting package vulnerability data\n",
            self.CLEAN_V + "error: Unable to load the service index for source https://api.nuget.org/v3/index.json.\n",
            self.CLEAN_V + "Failed to retrieve information about 'X' from remote source\n",
            "",
            "Build succeeded.\n",
        ):
            with self.subTest(text=text[:50]), self.assertRaises(rv.ReleaseError):
                rv.check_audit(text, "vulnerable")

    def test_the_cli_exit_code_follows_the_verdict(self):
        with tempfile.TemporaryDirectory() as tmp:
            good = pathlib.Path(tmp) / "good.txt"
            bad = pathlib.Path(tmp) / "bad.txt"
            good.write_text(self.CLEAN_V)
            bad.write_text("warning NU1900: Error occurred while getting package vulnerability data\n")
            run = lambda f: subprocess.run([sys.executable, str(SCRIPTS / "release_verify.py"), "audit", "--kind", "vulnerable", "--file", str(f)],
                                           capture_output=True, text=True).returncode
            self.assertEqual(0, run(good))
            self.assertEqual(1, run(bad))


class NotPublishedTests(unittest.TestCase):
    def test_a_version_that_exists_on_nuget_org_blocks_the_release(self):
        with self.assertRaises(rv.ReleaseError) as raised:
            rv.check_not_published(["Pkg.A", "Pkg.B"], "1.2.3", lambda url: 200 if "pkg.b" in url else 404)
        self.assertIn("Pkg.B", str(raised.exception))

    def test_an_unpublished_version_passes(self):
        urls = []
        rv.check_not_published(["Pkg.A"], "1.2.3", lambda url: urls.append(url) or 404)
        self.assertEqual(["https://api.nuget.org/v3-flatcontainer/pkg.a/1.2.3/pkg.a.nuspec"], urls)

    def test_an_unclear_answer_fails_closed(self):
        for answer in (500, 403, 302):
            with self.subTest(answer=answer), self.assertRaises(rv.ReleaseError):
                rv.check_not_published(["Pkg.A"], "1.2.3", lambda url, a=answer: a)

        def boom(url):
            raise OSError("network down")

        with self.assertRaises(rv.ReleaseError):
            rv.check_not_published(["Pkg.A"], "1.2.3", boom)

    @unittest.skipIf(not (REPO / ".github" / "workflows" / "release.yml").exists(), "release.yml lands in A9")
    def test_the_publish_job_runs_the_check_before_the_push(self):
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        check = text.index("release_verify.py not-published")
        self.assertLess(check, text.index("dotnet nuget push"))


class PackageSetTests(unittest.TestCase):
    IDS = ["Pkg.A", "Pkg.B"]

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.out = pathlib.Path(self.tmp.name)

    def tearDown(self):
        self.tmp.cleanup()

    def pack(self, package_id, version="11.0.0", tfm="net11.0", readme=True, symbols=True, deps=()):
        dependencies = "".join(f'<dependency id="{d}" version="1.0.0" />' for d in deps)
        with zipfile.ZipFile(self.out / f"{package_id}.{version}.nupkg", "w") as z:
            z.writestr(
                f"{package_id}.nuspec",
                f"<package><metadata><version>{version}</version><dependencies><group>{dependencies}</group></dependencies></metadata></package>")
            z.writestr(f"lib/{tfm}/{package_id}.dll", b"x")
            if readme:
                z.writestr("README.md", "r")
        if symbols:
            (self.out / f"{package_id}.{version}.snupkg").write_bytes(b"s")

    def full_set(self, **kwargs):
        for i in self.IDS:
            self.pack(i, **kwargs)

    def check(self):
        rv.check_packages(self.out, self.IDS, "11.0.0", "net11.0")

    def test_complete_set_passes(self):
        self.full_set()
        self.check()

    def test_each_defect_is_reported(self):
        for name, kwargs in (("wrong tfm", {"tfm": "net8.0"}), ("no readme", {"readme": False}), ("no symbols", {"symbols": False})):
            with self.subTest(name):
                self.tmp.cleanup()
                self.tmp = tempfile.TemporaryDirectory()
                self.out = pathlib.Path(self.tmp.name)
                self.pack("Pkg.A")
                self.pack("Pkg.B", **kwargs)
                with self.assertRaises(rv.ReleaseError):
                    self.check()

    def test_missing_package_and_wrong_version_are_reported(self):
        self.pack("Pkg.A")
        with self.assertRaises(rv.ReleaseError):
            self.check()
        self.pack("Pkg.B")
        (self.out / "Pkg.B.11.0.0.nupkg").unlink()
        with zipfile.ZipFile(self.out / "Pkg.B.11.0.0.nupkg", "w") as z:
            z.writestr("Pkg.B.nuspec", "<version>9.9.9</version>")
            z.writestr("lib/net11.0/x.dll", b"x")
            z.writestr("README.md", "r")
        with self.assertRaises(rv.ReleaseError):
            self.check()

    def test_only_the_signalr_package_may_depend_on_signalr(self):
        # FR-21 / spec 8.2: a host that does not use SignalR must not get it through any other package.
        self.IDS = ["TabTabGo.WebStream", "TabTabGo.WebStream.SignalR"]
        self.pack("TabTabGo.WebStream")
        self.pack("TabTabGo.WebStream.SignalR", deps=["TabTabGo.WebStream"])
        self.check()
        (self.out / "TabTabGo.WebStream.11.0.0.nupkg").unlink()
        self.pack("TabTabGo.WebStream", deps=["TabTabGo.WebStream.SignalR"])
        with self.assertRaisesRegex(rv.ReleaseError, "SignalR"):
            self.check()

    def test_a_transport_sdk_is_allowed_only_in_its_own_adapter(self):
        self.IDS = ["TabTabGo.WebStream", "TabTabGo.WebStream.AzureWebPubSub"]
        self.pack("TabTabGo.WebStream")
        self.pack("TabTabGo.WebStream.AzureWebPubSub", deps=["Azure.Messaging.WebPubSub"])
        self.check()
        (self.out / "TabTabGo.WebStream.11.0.0.nupkg").unlink()
        self.pack("TabTabGo.WebStream", deps=["Azure.Messaging.WebPubSub"])
        with self.assertRaisesRegex(rv.ReleaseError, "WebPubSub"):
            self.check()

    def test_package_ids_are_compared_without_regard_to_case(self):
        # NuGet ids are case-insensitive: a lower-case id must not slip past the rule
        for dependency in ("tabtabgo.webstream.signalr", "awssdk.core", "microsoft.azure.signalr", "AZURE.MESSAGING.WEBPUBSUB"):
            with self.subTest(dependency):
                self.tmp.cleanup()
                self.tmp = tempfile.TemporaryDirectory()
                self.out = pathlib.Path(self.tmp.name)
                self.IDS = ["TabTabGo.WebStream"]
                self.pack("TabTabGo.WebStream", deps=[dependency])
                with self.assertRaises(rv.ReleaseError):
                    self.check()

    def test_a_package_may_be_named_in_any_case_for_its_own_dependencies(self):
        self.IDS = ["tabtabgo.webstream.signalr"]
        self.pack("tabtabgo.webstream.signalr", deps=["TabTabGo.WebStream.SignalR"])
        self.check()

    def test_the_azure_signalr_service_sdk_is_never_a_dependency(self):
        self.IDS = ["TabTabGo.WebStream.SignalR"]
        self.pack("TabTabGo.WebStream.SignalR", deps=["Microsoft.Azure.SignalR"])
        with self.assertRaisesRegex(rv.ReleaseError, "Microsoft.Azure.SignalR"):
            self.check()

    def test_the_check_is_stable_over_300_runs_of_the_real_command(self):
        # Regression: `unzip -l | grep -q` under pipefail failed 31-42 times in 300 runs (SIGPIPE when grep -q exits early).
        self.full_set()
        failures = 0
        for _ in range(300):
            result = subprocess.run(
                [sys.executable, str(SCRIPTS / "release_verify.py"), "packages", "--dir", str(self.out), "--expected", " ".join(self.IDS),
                 "--version", "11.0.0", "--tfm", "net11.0"], capture_output=True, text=True)
            failures += result.returncode != 0
        self.assertEqual(0, failures)


NO_RELEASE_YML = not (REPO / ".github" / "workflows" / "release.yml").exists()


@unittest.skipIf(NO_RELEASE_YML, "release.yml lands in A9")
class WorkflowHygieneTests(unittest.TestCase):
    def test_no_pipeline_ends_in_grep_q(self):
        # `x | grep -q` under `set -o pipefail` fails randomly with SIGPIPE; capture first or use a here-string / [[ =~ ]].
        offenders = []
        for path in sorted((REPO / ".github" / "workflows").glob("*.yml")) + sorted(SCRIPTS.glob("*.sh")):
            for number, line in enumerate(path.read_text().splitlines(), 1):
                code = line.split("#", 1)[0]
                if re.search(r"\|\s*grep\s+(-[a-zA-Z]*q|-[a-zA-Z]*\s+-[a-zA-Z]*q)", code) or re.search(r"\|\s*grep\s+-[a-zA-Z]*q", code):
                    offenders.append(f"{path.name}:{number}: {line.strip()}")
        self.assertEqual([], offenders)

    def test_the_audit_steps_use_the_fail_closed_gate(self):
        for name in ("release.yml", "ci.yml"):
            text = (REPO / ".github" / "workflows" / name).read_text()
            self.assertIn("release_verify.py audit --kind vulnerable", text, name)
            self.assertIn("release_verify.py audit --kind deprecated", text, name)

    def test_release_workflow_uses_the_script_for_tag_and_package_checks(self):
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        self.assertIn("scripts/release_verify.py tag", text)
        self.assertIn("scripts/release_verify.py packages", text)
        self.assertNotIn('core="${version%%-*}"', text)


    # Release-workflow structure (no YAML library in the standard library: the jobs and steps are split textually).
    @staticmethod
    def _jobs(text):
        jobs, current = {}, None
        for line in text.splitlines():
            match = re.match(r"^  ([a-z][a-z-]*):\s*$", line)
            if match and "jobs:" in text.split(line)[0]:
                current = match.group(1)
                jobs[current] = []
            elif current is not None:
                jobs[current].append(line)
        return {name: "\n".join(lines) for name, lines in jobs.items()}

    @staticmethod
    def _steps(job):
        return re.split(r"(?m)^      - ", job)[1:]

    def test_no_job_downloads_packages_into_the_workspace_before_a_checkout(self):
        # actions/checkout empties the workspace on a fresh runner: a download made before it into the workspace is wiped, the
        # re-inspect then fails after the approval and the tag is burned. Download outside the workspace (runner.temp) or after it.
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        for name, job in self._jobs(text).items():
            steps = self._steps(job)
            for index, step in enumerate(steps):
                if "actions/download-artifact@" not in step:
                    continue
                path = re.search(r"(?m)^\s+path:\s*(\S.*)$", step)
                self.assertIsNotNone(path, f"{name}: download step without a path")
                outside = path.group(1).startswith("${{ runner.temp }}")
                checkout_later = any("actions/checkout@" in later for later in steps[index + 1:])
                self.assertTrue(outside or not checkout_later, f"{name}: download into the workspace before a checkout")

    def test_publish_scripts_come_from_the_resolved_sha_and_packages_from_runner_temp(self):
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        publish = self._jobs(text)["publish"]
        self.assertIn("ref: ${{ needs.guard.outputs.sha }}", publish)
        self.assertNotIn("refs/tags", publish)
        self.assertIn("path: ${{ runner.temp }}/out", publish)
        self.assertNotIn("out/*.nupkg\" --api-key", publish.replace("$RUNNER_TEMP/out/*.nupkg", ""))

    def test_publish_runs_only_for_a_real_run_and_uses_the_standard_names(self):
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        publish = self._jobs(text)["publish"]
        self.assertIn("if: needs.guard.outputs.dry_run == 'false'", publish)
        self.assertIn("environment: nuget-stable", publish)
        self.assertIn("vars.STABLE_PUBLISH_MODE", text)
        self.assertIn("vars.NUGET_USER", publish)
        for stale in ("RELEASE_APPROVAL_MODE", "nuget-release", "secrets.NUGET_USER", "NUGET_API_KEY: ${{ secrets"):
            self.assertNotIn(stale, text)

    def test_the_push_has_no_skip_duplicate(self):
        # The not-published check is the guard: a silent skip would make a re-run of a release look green.
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        pushes = [line for line in text.splitlines() if "dotnet nuget push" in line]
        self.assertEqual(1, len(pushes))
        self.assertNotIn("--skip-duplicate", pushes[0])
        self.assertIn("not-published", text)

    def test_the_github_release_step_refuses_a_moved_tag(self):
        text = (REPO / ".github" / "workflows" / "release.yml").read_text()
        release = self._jobs(text)["github-release"]
        self.assertIn("git/ref/tags/${TAG}", release)
        self.assertIn("while [ \"$type\" = \"tag\" ]", release)   # annotated tags are followed to a commit, however many levels
        self.assertIn("git/tags/${resolved}", release)
        self.assertIn("could not resolve tag", release)           # an empty answer fails
        self.assertIn("could not dereference annotated tag", release)
        self.assertIn("needs.guard.outputs.sha", release)
        self.assertIn("now points at", release)


class ReleaseContentTests(unittest.TestCase):
    PACKAGES = (
        "TabTabGo.WebStream TabTabGo.WebStream.SignalR TabTabGo.WebStream.MessageStorage TabTabGo.WebStream.MessageStorage.EFCore "
        "TabTabGo.WebStream.Notification TabTabGo.WebStream.Notification.EFCore TabTabGo.WebStream.Notification.API TabTabGo.WebStream.AMQP")

    def release(self):
        return (REPO / ".github" / "workflows" / "release.yml").read_text()

    def test_release_lists_the_eight_packages(self):
        self.assertIn(f"EXPECTED_PACKAGES: '{self.PACKAGES}'", self.release())

    def test_release_publishes_with_trusted_publishing_only(self):
        text = self.release()
        self.assertIn("NuGet/login@", text)
        self.assertNotIn("secrets.NUGET_API_KEY", text)
        self.assertNotIn("secrets.NUGET", text)

    def test_release_points_the_scripts_at_the_server_folder(self):
        text = self.release()
        self.assertIn("--props server/Directory.Build.props", text)
        self.assertIn("server/TabTabGo.WebStream.sln", text)
        self.assertNotIn("TabTabGo.Storage", text)

    def test_release_and_ci_run_the_assembly_api_compatibility_check_against_8_0_0(self):
        for name in ("release.yml", "ci.yml"):
            text = (REPO / ".github" / "workflows" / name).read_text()
            self.assertIn("python3 scripts/apicompat.py", text)
            self.assertIn("dotnet tool restore", text)

    def test_ci_runs_apicompat_after_the_tests_the_scans_and_the_package_checks(self):
        text = (REPO / ".github" / "workflows" / "ci.yml").read_text()
        build_test_pack = text[:text.index("  secret-scan:")]
        apicompat = build_test_pack.index("python3 scripts/apicompat.py")
        for earlier in ("dotnet test --solution", "scripts/coverage-gate.py", "--kind vulnerable", "release_verify.py packages"):
            self.assertLess(build_test_pack.index(earlier), apicompat, earlier)

    def test_the_coverage_gate_is_enforced_in_ci(self):
        text = (REPO / ".github" / "workflows" / "ci.yml").read_text()
        self.assertIn("scripts/coverage-gate.py", text)
        self.assertNotIn("continue-on-error", text)

    def test_the_repository_licence_is_mit_as_the_packages_declare(self):
        licence = (REPO / "LICENSE").read_text()
        self.assertTrue(licence.lstrip().startswith("MIT License"))
        self.assertIn("Copyright (c) 2026 TabTabGo", licence)
        self.assertNotIn("GNU GENERAL PUBLIC LICENSE", licence)
        self.assertIn("<PackageLicenseExpression>MIT</PackageLicenseExpression>", (REPO / "server" / "src" / "Directory.Build.props").read_text())

    def test_the_secret_scan_comment_does_not_claim_leaks_in_the_history(self):
        text = (REPO / ".github" / "workflows" / "ci.yml").read_text()
        self.assertNotIn("already-reported", text)
        self.assertNotIn("owner-rotated", text)


class OutdatedTests(unittest.TestCase):
    """FR-25: every package is at its latest stable version at a release cut, or carries a documented PinReason."""

    @staticmethod
    def report(*packages, problems=None):
        entries = [
            {"id": i, "requestedVersion": r, "resolvedVersion": r, "latestVersion": latest}
            for i, r, latest in packages
        ]
        project = {"path": "/x/A.csproj", "frameworks": [{"framework": "net8.0", "topLevelPackages": entries}]}
        if problems:
            project["problems"] = problems
        return json.dumps({"version": 1, "parameters": "--outdated", "sources": ["https://api.nuget.org/v3/index.json"], "projects": [project]})

    PROPS = (
        '<Project><ItemGroup>'
        '<PackageVersion Include="Microsoft.Extensions.Options" Version="8.0.2" />'
        '<PackageVersion Include="xunit.v3" Version="4.0.4" />'
        '</ItemGroup></Project>')

    PINNED = PROPS.replace(
        '</ItemGroup>', '<PackageVersion Include="System.IO.Hashing" Version="8.0.0" PinReason="11.x has no net8.0 asset" /></ItemGroup>')

    def check(self, all_json, minor_json, props=PROPS, tools=None, versions=None):
        rv.check_outdated(all_json, minor_json, props, tools_text=tools, fetch_versions=versions or (lambda package_id: []))

    def test_up_to_date_passes(self):
        empty = self.report()
        self.check(empty, empty)

    def test_an_outdated_package_without_a_pin_fails(self):
        with self.assertRaisesRegex(rv.ReleaseError, "xunit.v3"):
            self.check(self.report(("xunit.v3", "4.0.4", "4.0.5")), self.report())

    def test_same_major_families_are_judged_within_their_major(self):
        # 11.0.1 exists for Microsoft.Extensions.Options, but the v8 line stays on major 8: the highest-minor report decides
        self.check(self.report(("Microsoft.Extensions.Options", "8.0.2", "11.0.1")), self.report())
        with self.assertRaisesRegex(rv.ReleaseError, "Microsoft.Extensions.Options"):
            self.check(self.report(), self.report(("Microsoft.Extensions.Options", "8.0.2", "8.0.3")))

    def test_other_packages_are_judged_by_the_report_without_highest_minor(self):
        with self.assertRaisesRegex(rv.ReleaseError, "xunit.v3"):
            self.check(self.report(("xunit.v3", "4.0.4", "5.0.0")), self.report())

    def test_a_pinned_package_may_stay_behind(self):
        self.check(self.report(), self.report(("System.IO.Hashing", "8.0.0", "8.0.1")), props=self.PINNED)

    def test_a_pin_whose_package_has_caught_up_is_stale(self):
        with self.assertRaisesRegex(rv.ReleaseError, "System.IO.Hashing.*pin"):
            self.check(self.report(), self.report(), props=self.PINNED)

    def test_package_ids_match_without_regard_to_case(self):
        self.check(self.report(), self.report(("system.io.hashing", "8.0.0", "8.0.1")), props=self.PINNED)

    def test_a_pin_needs_a_reason(self):
        props = '<Project><ItemGroup><PackageVersion Include="xunit.v3" Version="4.0.4" PinReason="" /></ItemGroup></Project>'
        with self.assertRaisesRegex(rv.ReleaseError, "PinReason"):
            self.check(self.report(("xunit.v3", "4.0.4", "4.0.5")), self.report(), props=props)

    def test_a_check_that_cannot_complete_fails_closed(self):
        for name, text in (
            ("not json", "restore failed"),
            ("no projects", json.dumps({"version": 1, "projects": []})),
            ("problems", self.report(problems=[{"level": "error", "text": "Unable to load the service index"}])),
        ):
            with self.subTest(name):
                with self.assertRaises(rv.ReleaseError):
                    self.check(text, self.report())
                with self.assertRaises(rv.ReleaseError):
                    self.check(self.report(), text)

    def test_tools_are_checked_through_the_feed(self):
        tools = json.dumps({"version": 1, "isRoot": True, "tools": {"microsoft.dotnet.apicompat.tool": {"version": "8.0.100", "commands": ["x"]}}})
        feed = {"microsoft.dotnet.apicompat.tool": ["8.0.100", "8.0.101", "9.0.100", "9.0.101-preview.1"]}
        with self.assertRaisesRegex(rv.ReleaseError, "apicompat"):
            self.check(self.report(), self.report(), tools=tools, versions=lambda i: feed[i])   # 8.0.101 within major 8
        feed["microsoft.dotnet.apicompat.tool"] = ["8.0.100", "9.0.100"]
        self.check(self.report(), self.report(), tools=tools, versions=lambda i: feed[i])

    def test_a_pinned_tool_may_stay_behind(self):
        tools = json.dumps({"version": 1, "tools": {"dotnet-sample": {"version": "1.0.0", "pinReason": "2.x drops net8", "commands": ["x"]}}})
        self.check(self.report(), self.report(), tools=tools, versions=lambda i: ["1.0.0", "2.0.0"])
        with self.assertRaisesRegex(rv.ReleaseError, "pin"):
            self.check(self.report(), self.report(), tools=tools, versions=lambda i: ["1.0.0"])

    def test_the_cli_reads_reports_from_files_and_sets_the_exit_code(self):
        with tempfile.TemporaryDirectory() as folder:
            folder = pathlib.Path(folder)
            (folder / "all.json").write_text(self.report())
            (folder / "minor.json").write_text(self.report())
            (folder / "props").write_text(self.PINNED)
            command = [sys.executable, str(SCRIPTS / "release_verify.py"), "outdated", "--props", str(folder / "props"),
                       "--all-json", str(folder / "all.json"), "--minor-json", str(folder / "minor.json"), "--tools", str(folder / "none.json")]
            stale = subprocess.run(command, capture_output=True, text=True)   # the pin has caught up
            (folder / "minor.json").write_text(self.report(("System.IO.Hashing", "8.0.0", "8.0.1")))
            fine = subprocess.run(command, capture_output=True, text=True)
        self.assertEqual(1, stale.returncode)
        self.assertEqual(0, fine.returncode, fine.stderr)

    def test_ci_and_release_run_the_check_on_release_lines(self):
        ci = (REPO / ".github" / "workflows" / "ci.yml").read_text()
        release = (REPO / ".github" / "workflows" / "release.yml").read_text()
        self.assertIn("release_verify.py outdated", ci)
        self.assertIn("releases/", ci[ci.index("release_verify.py outdated") - 600:ci.index("release_verify.py outdated")])
        self.assertIn("release_verify.py outdated", release)
        build = WorkflowHygieneTests._jobs(release)["build-test-pack"]
        self.assertIn("release_verify.py outdated", build)


if __name__ == "__main__":
    unittest.main()

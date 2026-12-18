#!/usr/bin/env python3
"""Release verification used by .github/workflows/release.yml (and tested by scripts/test_release_verify.py).

    release_verify.py tag <tag> [--props Directory.Build.props] [--branches TEXT]
    release_verify.py packages --dir out --expected "Id1 Id2" --version V --tfm net10.0
    release_verify.py outdated [--solution S] [--props Directory.Packages.props] [--tools .config/dotnet-tools.json]

Why a script and not shell: `unzip -l f | grep -q x` under `set -o pipefail` fails at random (SIGPIPE when grep -q exits early),
and only stable vMAJOR.MINOR.PATCH tags are released: any pre-release suffix or build metadata is refused. The tag is compared
with the declared <Version>, the releases/vM.m.x branch is derived from it, and package contents are read with zipfile (no pipes).

Exit code 0 = ok; 1 = a check failed (the message is printed as a GitHub ::error::); with `tag`, GitHub step outputs are printed as
key=value lines on stdout after the checks pass.
"""
import argparse
import dataclasses
import json
import pathlib
import re
import subprocess
import sys
import zipfile

# ASCII digits only and no leading zeros: \d also matches other scripts' digits, and v010.0.0 is not canonical.
NUM = r"(0|[1-9][0-9]*)"
TAG_RE = re.compile(rf"^v{NUM}\.{NUM}\.{NUM}$", re.ASCII)
# vN.N.N followed by a pre-release suffix (-...) or build metadata (+...): every release is stable, so these are refused by name.
NOT_STABLE_RE = re.compile(r"^v[0-9]+\.[0-9]+\.[0-9]+[-+]", re.ASCII)
STABLE_ONLY = "only stable vMAJOR.MINOR.PATCH tags are released (no pre-release suffix, no build metadata)"


class ReleaseError(Exception):
    """A release check failed."""


@dataclasses.dataclass(frozen=True)
class Tag:
    version: str      # the version: 11.0.0
    core: str         # the same numeric version
    major: int
    minor: int


def parse_tag(tag: str) -> Tag:
    # fullmatch on a single line: `$` would accept a trailing newline
    match = TAG_RE.fullmatch(tag) if "\n" not in tag else None
    if match is None:
        if "\n" not in tag and NOT_STABLE_RE.match(tag):
            raise ReleaseError(STABLE_ONLY)
        raise ReleaseError("tag does not match vMAJOR.MINOR.PATCH")
    major, minor, patch = match.groups()
    return Tag(version=tag[1:], core=f"{major}.{minor}.{patch}", major=int(major), minor=int(minor))


def _property(props_text: str, name: str) -> str:
    found = re.search(rf"<{name}>([^<]+)<", props_text)
    if found is None:
        raise ReleaseError(f"no <{name}> in Directory.Build.props")
    return found.group(1).strip()


def check_tag(tag: str, props_text: str, branches_text: str) -> Tag:
    parsed = parse_tag(tag)
    tfm = _property(props_text, "TargetFramework")
    if tfm != f"net{parsed.major}.0":
        raise ReleaseError(f"tag major {parsed.major} does not match TargetFramework {tfm}")
    wanted = f"origin/releases/v{parsed.major}.{parsed.minor}.x/"
    if not any(line.strip().lstrip("* ").startswith(wanted) for line in branches_text.splitlines()):
        raise ReleaseError(f"tagged commit is not on a releases/v{parsed.major}.{parsed.minor}.x/* branch")
    declared = _property(props_text, "Version")
    if declared != parsed.version:
        raise ReleaseError(f"tag version {parsed.version} differs from Directory.Build.props Version {declared}")
    return parsed


# A package that is not the named adapter must not depend on the transport it hosts (FR-21, spec 8.2). Prefix -> the only package id
# allowed to depend on it; None means no package may.
TRANSPORT_DEPENDENCIES = {
    "TabTabGo.WebStream.SignalR": "TabTabGo.WebStream.SignalR",
    "Azure.Messaging.WebPubSub": "TabTabGo.WebStream.AzureWebPubSub",
    "Microsoft.Azure.WebPubSub": "TabTabGo.WebStream.AzureWebPubSub",
    "AWSSDK.": "TabTabGo.WebStream.AwsApiGateway",
    "Microsoft.Azure.SignalR": None,  # the Azure SignalR Service SDK belongs to the host, never to this library
}


def check_transport_dependencies(package_id: str, nuspec: str) -> None:
    # NuGet package ids are case-insensitive, so every comparison is too
    package = package_id.casefold()
    for dependency in re.findall(r'<dependency\s+id="([^"]+)"', nuspec):
        for prefix, owner in TRANSPORT_DEPENDENCIES.items():
            if (dependency.casefold().startswith(prefix.casefold()) and dependency.casefold() != package
                    and (owner or "").casefold() != package):
                raise ReleaseError(f"{package_id} depends on {dependency}; only {owner or 'no package'} may")


def check_packages(out_dir: pathlib.Path, expected_ids, version: str, tfm: str) -> None:
    out_dir = pathlib.Path(out_dir)
    expected_ids = list(expected_ids)
    nupkgs = [p for p in out_dir.glob("*.nupkg") if not p.name.endswith(".snupkg")]
    snupkgs = list(out_dir.glob("*.snupkg"))
    if len(nupkgs) != len(expected_ids):
        raise ReleaseError(f"unexpected number of .nupkg: {len(nupkgs)}, expected {len(expected_ids)}")
    if len(snupkgs) != len(expected_ids):
        raise ReleaseError(f"unexpected number of .snupkg: {len(snupkgs)}, expected {len(expected_ids)}")
    for package_id in expected_ids:
        path = out_dir / f"{package_id}.{version}.nupkg"
        if not path.is_file():
            raise ReleaseError(f"missing {path}")
        with zipfile.ZipFile(path) as z:
            names = z.namelist()
            nuspec = z.read(f"{package_id}.nuspec").decode("utf-8") if f"{package_id}.nuspec" in names else ""
        check_transport_dependencies(package_id, nuspec)
        if f"<version>{version}</version>" not in nuspec:
            raise ReleaseError(f"{path} has the wrong version")
        if not any(n.startswith(f"lib/{tfm}/") for n in names):
            raise ReleaseError(f"{path} has no {tfm} lib")
        if "README.md" not in names:
            raise ReleaseError(f"{path} has no README")


# What `dotnet list package --vulnerable|--deprecated` prints when it could not read its data source. The command still exits 0, so
# the output is the verdict and anything unclear is a failure.
AUDIT_FAILURE_MARKERS = (
    "NU1900", "Unable to load the service index", "Failed to retrieve information", "Error occurred while getting",
    "error:", "Response status code does not indicate success", "No such host is known", "Name or service not known",
)


def check_audit(text: str, kind: str) -> None:
    """Fail closed: findings, audit-source errors and output that does not say 'no <kind> packages' for a project all fail."""
    if f"has the following {kind} packages" in text or re.search(r"^\s+>\s", text, re.M):
        raise ReleaseError(f"{kind} packages found")
    for marker in AUDIT_FAILURE_MARKERS:
        if marker in text:
            raise ReleaseError(f"the {kind} audit could not complete ({marker!r} in the output); it is treated as a failure")
    if f"has no {kind} packages" not in text:
        raise ReleaseError(f"the {kind} audit output does not report any project as clean; it is treated as a failure")


def _status(url: str) -> int:
    import urllib.error
    import urllib.request

    class NoRedirect(urllib.request.HTTPRedirectHandler):
        def redirect_request(self, *args, **kwargs):
            return None

    opener = urllib.request.build_opener(NoRedirect)
    try:
        with opener.open(urllib.request.Request(url, method="HEAD"), timeout=30) as response:
            return response.status
    except urllib.error.HTTPError as error:
        return error.code


def check_not_published(package_ids, version: str, status=_status) -> None:
    """Refuse a version that is already on nuget.org: a re-run of a release must fail, not silently skip what is already published."""
    for package_id in package_ids:
        lower = package_id.lower()
        url = f"https://api.nuget.org/v3-flatcontainer/{lower}/{version.lower()}/{lower}.nuspec"
        try:
            code = status(url)
        except Exception as error:  # network failure: unknown, so not safe to publish
            raise ReleaseError(f"could not check whether {package_id} {version} exists on nuget.org: {error}") from error
        if code == 200:
            raise ReleaseError(f"{package_id} {version} is already published on nuget.org; a re-run would silently skip it")
        if code != 404:
            raise ReleaseError(f"unexpected answer {code} for {package_id} {version} on nuget.org")


# Dependency freshness (FR-25). The packages of these families stay within the line's framework major; every other package must be at its
# latest stable. `dotnet list package --outdated --highest-minor` answers the first question, the same command without it the second.
SAME_MAJOR_FAMILIES = ("microsoft.", "system.", "tabtabgo.")


def _is_same_major_family(package_id: str) -> bool:
    return package_id.casefold().startswith(SAME_MAJOR_FAMILIES)


def parse_outdated_report(text: str, name: str) -> dict:
    """The outdated packages of a `dotnet list package --outdated --format json` report: casefolded id -> (id, resolved, latest)."""
    try:
        report = json.loads(text[text.index("{"):]) if "{" in text else json.loads(text)
    except ValueError as error:
        raise ReleaseError(f"the {name} outdated report is not JSON ({error}); the check could not complete") from error
    projects = report.get("projects") or []
    if not projects:
        raise ReleaseError(f"the {name} outdated report lists no project; the check could not complete")
    found = {}
    for project in projects:
        for problem in project.get("problems") or []:
            if str(problem.get("level", "")).casefold() == "error":
                raise ReleaseError(f"the {name} outdated report has an error ({problem.get('text')}); the check could not complete")
        for framework in project.get("frameworks") or []:
            for package in framework.get("topLevelPackages") or []:
                found[package["id"].casefold()] = (package["id"], package.get("resolvedVersion"), package.get("latestVersion"))
    return found


def read_pins(props_text: str) -> dict:
    """PinReason of each PackageVersion item that has the attribute: casefolded id -> (id, reason)."""
    pins = {}
    for item in re.finditer(r"<PackageVersion\s+([^>]*?)/?>", props_text):
        attributes = dict(re.findall(r'(\w+)\s*=\s*"([^"]*)"', item.group(1)))
        if "PinReason" in attributes and "Include" in attributes:
            pins[attributes["Include"].casefold()] = (attributes["Include"], attributes["PinReason"])
    return pins


def _stable(version: str):
    if "-" in version or "+" in version:
        return None
    try:
        return tuple(int(part) for part in version.split("."))
    except ValueError:
        return None


def _tool_latest(package_id: str, current: str, versions) -> str | None:
    """The newest stable version the line may take: within the current major for the same-major families, any for the rest."""
    here = _stable(current)
    candidates = [(_stable(v), v) for v in versions if _stable(v) is not None]
    if _is_same_major_family(package_id) and here:
        candidates = [c for c in candidates if c[0][0] == here[0]]
    newest = max(candidates, default=None)
    return newest[1] if newest and here and newest[0] > here else None


def check_outdated(all_text: str, minor_text: str, props_text: str, tools_text: str | None = None, fetch_versions=None) -> None:
    """Fail on an outdated package without a pin, on a pin whose package has caught up, and on a check that cannot complete."""
    everything = parse_outdated_report(all_text, "plain")
    same_major = parse_outdated_report(minor_text, "highest-minor")
    pins = read_pins(props_text)
    behind = {key: value for key, value in everything.items() if not _is_same_major_family(value[0])}
    behind.update({key: value for key, value in same_major.items() if _is_same_major_family(value[0])})

    problems = []
    for key, (package_id, resolved, latest) in sorted(behind.items()):
        if key not in pins:
            problems.append(f"{package_id} {resolved} is behind {latest} and has no pin (PinReason on its PackageVersion item)")
        elif not pins[key][1].strip():
            problems.append(f"{package_id} has a pin without a reason: PinReason must say why it stays behind")
    for key, (package_id, reason) in sorted(pins.items()):
        if not reason.strip():
            problems.append(f"{package_id} has a pin without a reason: PinReason must say why it stays behind")
        elif key not in behind:
            problems.append(f"{package_id} has a pin (PinReason) but is not behind; remove the stale pin")

    if tools_text is not None:
        tools = (json.loads(tools_text) or {}).get("tools") or {}
        for package_id, tool in sorted(tools.items()):
            versions = (fetch_versions or _feed_versions)(package_id)
            latest = _tool_latest(package_id, tool.get("version", ""), versions)
            reason = tool.get("pinReason")
            if latest and not reason:
                problems.append(f"tool {package_id} {tool.get('version')} is behind {latest} and has no pin (pinReason in its manifest entry)")
            elif reason is not None and not latest:
                problems.append(f"tool {package_id} has a pin (pinReason) but is not behind; remove the stale pin")
    if problems:
        raise ReleaseError("dependency freshness (FR-25): " + "; ".join(problems))


def _feed_versions(package_id: str) -> list:
    import urllib.request

    url = f"https://api.nuget.org/v3-flatcontainer/{package_id.lower()}/index.json"
    try:
        with urllib.request.urlopen(url, timeout=30) as response:
            return json.load(response)["versions"]
    except Exception as error:  # an unreachable feed is not a pass
        raise ReleaseError(f"could not read the versions of tool {package_id} from nuget.org: {error}") from error


def _dotnet_outdated(solution: str, highest_minor: bool) -> str:
    command = ["dotnet", "list", solution, "package", "--outdated", "--format", "json"]
    if highest_minor:
        command.append("--highest-minor")
    result = subprocess.run(command, capture_output=True, text=True)
    if result.returncode != 0:
        raise ReleaseError(f"`{' '.join(command)}` failed with exit code {result.returncode}: {result.stderr.strip() or result.stdout.strip()}")
    return result.stdout


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="command", required=True)
    t = sub.add_parser("tag")
    t.add_argument("tag")
    t.add_argument("--props", default="Directory.Build.props")
    t.add_argument("--branches", required=True, help="output of `git branch -r --contains <sha>`")
    p = sub.add_parser("packages")
    p.add_argument("--dir", required=True)
    p.add_argument("--expected", required=True, help="space-separated package ids")
    p.add_argument("--version", help="default: <Version> of --props")
    p.add_argument("--tfm", help="default: <TargetFramework> of --props")
    p.add_argument("--props", default="Directory.Build.props")
    a = sub.add_parser("audit")
    a.add_argument("--kind", choices=["vulnerable", "deprecated"], required=True)
    a.add_argument("--file", required=True)
    o = sub.add_parser("outdated")
    o.add_argument("--solution", default="server/TabTabGo.WebStream.sln")
    o.add_argument("--props", default="server/Directory.Packages.props")
    o.add_argument("--tools", default=".config/dotnet-tools.json", help="skipped when the file does not exist")
    o.add_argument("--all-json", help="a saved `dotnet list package --outdated --format json` (default: run it)")
    o.add_argument("--minor-json", help="the same with --highest-minor (default: run it)")
    n = sub.add_parser("not-published")
    n.add_argument("--expected", help="space-separated package ids")
    n.add_argument("--dir", help="folder with the packed <id>.<version>.nupkg files (ids are taken from the file names)")
    n.add_argument("--version", required=True)
    args = ap.parse_args(argv)
    try:
        if args.command == "audit":
            check_audit(pathlib.Path(args.file).read_text(errors="replace"), args.kind)
        elif args.command == "outdated":
            everything = pathlib.Path(args.all_json).read_text() if args.all_json else _dotnet_outdated(args.solution, False)
            minor = pathlib.Path(args.minor_json).read_text() if args.minor_json else _dotnet_outdated(args.solution, True)
            tools = pathlib.Path(args.tools)
            check_outdated(everything, minor, pathlib.Path(args.props).read_text(), tools.read_text() if tools.is_file() else None)
        elif args.command == "not-published":
            ids = args.expected.split() if args.expected else [
                f.name[: -len(f".{args.version}.nupkg")] for f in sorted(pathlib.Path(args.dir).glob(f"*.{args.version}.nupkg"))]
            if not ids:
                raise ReleaseError("no packages to check: pass --expected or a --dir that holds the packed packages")
            check_not_published(ids, args.version)
        elif args.command == "tag":
            result = check_tag(args.tag, pathlib.Path(args.props).read_text(), args.branches)
            print(f"version={result.version}")
        else:
            props_path = pathlib.Path(args.props)
            tfm = args.tfm or _property(props_path.read_text(), "TargetFramework")
            version = args.version or _property(props_path.read_text(), "Version")
            check_packages(pathlib.Path(args.dir), args.expected.split(), version, tfm)
    except ReleaseError as error:
        print(f"::error::{error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

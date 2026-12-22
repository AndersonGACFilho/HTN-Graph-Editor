"""dotnet-whitespace: staged C# files match the whitespace rules of .editorconfig (dotnet format)."""

import os
import re
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "dotnet-whitespace"
DIAGNOSTIC = re.compile(r"^(?P<path>.+?)\((?P<line>\d+),\d+\): (?:error|warning) \w+: (?P<message>.*?)(?: \[[^\]]*\])?$")


def parse_diagnostics(output, root):
    """Turns ``dotnet format`` diagnostics into findings with repository-relative paths."""
    findings = []
    for line in output.splitlines():
        match = DIAGNOSTIC.match(line.strip())
        if not match:
            continue
        path = match.group("path")
        if os.path.isabs(path):
            path = os.path.relpath(path, root)
        findings.append(hooklib.Finding(path.replace(os.sep, "/"), int(match.group("line")), HOOK,
                                        match.group("message")))
    return findings


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    if not argv:
        return 0
    executable = shutil.which("dotnet")
    if executable is None:
        return hooklib.tool_missing(HOOK, "dotnet")
    root = os.getcwd()
    # English messages whatever the user's locale, so findings read the same everywhere.
    env = dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en", LANG="C.UTF-8", LC_ALL="C.UTF-8",
               DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
    command = [executable, "format", "whitespace", root, "--folder", "--verify-no-changes", "--include", *argv]
    result = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace", env=env)
    if result.returncode == 0:
        return 0
    findings = parse_diagnostics(result.stdout + "\n" + result.stderr, root)
    if not findings:
        print(f"{HOOK}: dotnet format failed: {(result.stdout + result.stderr).strip()}")
        return 1
    return hooklib.report(findings)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

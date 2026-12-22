"""clang-format: C++ under native/ and unreal/ matches the nearest .clang-format, with a pinned major."""

import argparse
import os
import re
import shutil
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "clang-format"
VERSION = re.compile(r"clang-format version (\d+)\.")
DIAGNOSTIC = re.compile(r"^(?P<path>.+?):(?P<line>\d+):\d+: (?:warning|error): (?P<message>.*?)(?: \[-W[\w-]+\])?$")


def parse_major(version_output):
    """Returns the major version printed by ``clang-format --version``, or ``None``."""
    match = VERSION.search(version_output)
    return int(match.group(1)) if match else None


def parse_diagnostics(output):
    """Turns clang-format's dry-run diagnostics into findings (one per line)."""
    findings = []
    seen = set()
    for line in output.splitlines():
        match = DIAGNOSTIC.match(line)
        if not match:
            continue
        key = (match.group("path"), int(match.group("line")))
        if key in seen:
            continue
        seen.add(key)
        findings.append(hooklib.Finding(key[0], key[1], HOOK, match.group("message")))
    return findings


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    parser = argparse.ArgumentParser(prog=HOOK)
    parser.add_argument("--major", type=int, required=True, help="required clang-format major version")
    parser.add_argument("files", nargs="*")
    args = parser.parse_args(argv)
    if not args.files:
        return 0
    executable = shutil.which("clang-format")
    if executable is None:
        return hooklib.tool_missing(HOOK, "clang-format")
    version = subprocess.run([executable, "--version"], capture_output=True, text=True).stdout
    major = parse_major(version)
    if major != args.major:
        print(f"{HOOK}: clang-format major {major} found, {args.major} required")
        return 1
    result = subprocess.run([executable, "--dry-run", "--Werror", "--style=file", *args.files],
                            capture_output=True, text=True, encoding="utf-8", errors="replace")
    if result.returncode == 0:
        return 0
    findings = parse_diagnostics(result.stderr)
    if not findings:
        print(f"{HOOK}: {result.stderr.strip()}")
        return 1
    return hooklib.report(findings)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

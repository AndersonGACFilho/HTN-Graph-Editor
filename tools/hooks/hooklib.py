"""Shared helpers of the repository's pre-commit hooks (Python standard library only)."""

import os
import re
import subprocess
import sys

ALLOW_MARKER = re.compile(r"(?://|#)\s*hook-allow:\s*(?P<hook>[a-z0-9][a-z0-9-]*)(?P<reason>[^\r\n]*)")
HUNK_HEADER = re.compile(r"^@@ -\d+(?:,\d+)? \+(?P<start>\d+)(?:,(?P<count>\d+))? @@")


class Finding:
    """One problem found by a hook; ``line`` is ``None`` for whole-file findings."""

    def __init__(self, path, line, hook, problem):
        self.path = path
        self.line = line
        self.hook = hook
        self.problem = problem

    def __str__(self):
        if self.line is None:
            return f"{self.path}: {self.hook}: {self.problem}"
        return f"{self.path}:{self.line}: {self.hook}: {self.problem}"

    def __repr__(self):
        return f"Finding({str(self)!r})"


def read_text(path):
    """Returns the file decoded as UTF-8 (BOM removed), or ``None`` when it is not UTF-8 text."""
    try:
        with open(path, "rb") as handle:
            data = handle.read()
    except OSError:
        return None
    if b"\0" in data:
        return None
    try:
        return data.decode("utf-8-sig")
    except UnicodeDecodeError:
        return None


def allow_state(line, hook_id):
    """Returns ``"allowed"``, ``"no-reason"`` or ``None`` for the ``hook-allow`` marker of ``hook_id`` on ``line``."""
    for match in ALLOW_MARKER.finditer(line):
        if match.group("hook") != hook_id:
            continue
        return "allowed" if match.group("reason").strip() else "no-reason"
    return None


def apply_allow_markers(hook_id, path, lines, findings):
    """Drops findings on lines carrying a ``hook-allow`` marker with a reason; reports markers without one."""
    kept = []
    for finding in findings:
        if finding.line is not None and 1 <= finding.line <= len(lines):
            if allow_state(lines[finding.line - 1], hook_id) == "allowed":
                continue
        kept.append(finding)
    for number, line in enumerate(lines, start=1):
        if allow_state(line, hook_id) == "no-reason":
            kept.append(Finding(path, number, hook_id, "hook-allow marker without a reason"))
    kept.sort(key=lambda f: (f.line or 0))
    return kept


def git(*args, check=True):
    """Runs git and returns its standard output as text."""
    result = subprocess.run(["git", *args], capture_output=True, text=True, encoding="utf-8", errors="replace")
    if check and result.returncode != 0:
        raise RuntimeError(f"git {' '.join(args)} failed: {result.stderr.strip()}")
    return result.stdout


def parse_added_lines(diff_text):
    """Returns the new-file line numbers that a ``git diff -U0`` output adds."""
    added = set()
    for line in diff_text.splitlines():
        match = HUNK_HEADER.match(line)
        if not match:
            continue
        start = int(match.group("start"))
        count = 1 if match.group("count") is None else int(match.group("count"))
        added.update(range(start, start + count))
    return added


def added_lines(path):
    """Returns the added line numbers of ``path``: staged lines locally, ``FROM...TO`` lines in CI."""
    from_ref = os.environ.get("PRE_COMMIT_FROM_REF")
    to_ref = os.environ.get("PRE_COMMIT_TO_REF")
    if from_ref and to_ref:
        diff = git("diff", "--no-ext-diff", "-U0", f"{from_ref}...{to_ref}", "--", path)
    else:
        diff = git("diff", "--no-ext-diff", "--cached", "-U0", "--", path)
    return parse_added_lines(diff)


def report(findings):
    """Prints the findings and returns the hook's exit code."""
    for finding in findings:
        print(finding)
    return 1 if findings else 0


def tool_missing(hook_id, tool):
    """Prints the tool-absence message of rule 18 and returns the exit code 1."""
    print(f"{hook_id}: {tool} not found")
    return 1


def run_text_hook(hook_id, argv, check):
    """Runs ``check(path, text)`` over every UTF-8 file in ``argv`` and reports the findings."""
    findings = []
    for path in argv:
        text = read_text(path)
        if text is None:
            continue
        findings.extend(check(path, text))
    return report(findings)


def configure_output():
    """Makes the hook print UTF-8 regardless of the terminal's locale."""
    try:
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    except AttributeError:
        pass

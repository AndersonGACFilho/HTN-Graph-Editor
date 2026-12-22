"""hardcoded-ids: stable-ID string literals on added lines outside a constants class."""

import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402
from csharp_source import CSharpSource  # noqa: E402

HOOK = "hardcoded-ids"
STABLE_ID = re.compile(r"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)*$")
CONSTANTS_TYPE = re.compile(r"(Facts|Ids|Keys|Names)$")


def is_stable_id(value):
    """True for a literal that looks like a stable ID with a ``_`` or ``.`` in it."""
    return bool(STABLE_ID.match(value)) and ("_" in value or "." in value)


def check(path, text, added):
    """Returns the findings of one C# file, looking only at the 1-based line numbers in ``added``."""
    source = CSharpSource(text)
    findings = []
    for literal in source.literals:
        if literal.line not in added or literal.kind == "interpolated" or not is_stable_id(literal.value):
            continue
        scopes = source.scopes_at(literal.line, literal.column)
        if any(scope.is_type and CONSTANTS_TYPE.search(scope.name) for scope in scopes):
            continue
        findings.append(hooklib.Finding(
            path, literal.line, HOOK,
            "stable-ID literal outside a constants class (a type ending with Facts, Ids, Keys or Names)"))
    kept = hooklib.apply_allow_markers(HOOK, path, source.lines, findings)
    return [finding for finding in kept if finding.line in added]


def main(argv):
    """Checks the added lines of the given files and returns the exit code."""
    hooklib.configure_output()
    findings = []
    for path in argv:
        text = hooklib.read_text(path)
        if text is None:
            continue
        added = hooklib.added_lines(path)
        if added:
            findings.extend(check(path, text, added))
    return hooklib.report(findings)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

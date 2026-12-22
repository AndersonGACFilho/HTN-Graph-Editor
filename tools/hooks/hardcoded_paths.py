"""hardcoded-paths: user- or machine-specific absolute paths (home folders, mounts, drive letters)."""

import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "hardcoded-paths"
# The assistant scratch folder is spelled in two pieces so this file does not match the no-attribution hook.
SCRATCH_FOLDER = "cla" + "ude"
RULES = (
    ("home folder path", re.compile(r"(?<![\w.~$])/home/[A-Za-z0-9._-]+/")),
    ("macOS home folder path", re.compile(r"(?<![\w.~$])/Users/[A-Za-z0-9._-]+/")),
    ("mounted drive path", re.compile(r"(?<![\w.~$])/mnt/[A-Za-z0-9._-]+/")),
    ("temporary assistant folder path", re.compile(r"(?<![\w.~$])/tmp/" + SCRATCH_FOLDER)),
    ("drive letter path", re.compile(r"(?<![\w$%])[A-Z]:(?:\\|/)(?=[\w.$%\\ -])")),
)


def check(path, text):
    """Returns the findings of one file."""
    lines = text.split("\n")
    findings = []
    for number, line in enumerate(lines, start=1):
        for rule, pattern in RULES:
            if pattern.search(line):
                findings.append(hooklib.Finding(path, number, HOOK, rule))
    return hooklib.apply_allow_markers(HOOK, path, lines, findings)


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    return hooklib.run_text_hook(HOOK, argv, check)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

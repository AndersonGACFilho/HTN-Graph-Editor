"""hardcoded-secrets: keys, tokens, license files and secret assignments; never prints the value."""

import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "hardcoded-secrets"
LINE_RULES = (
    ("private key block", re.compile(r"-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY(?: BLOCK)?-----")),
    ("GitHub token", re.compile(r"\b(?:ghp|gho|ghs)_[A-Za-z0-9]{36,}\b|\bgithub_pat_[A-Za-z0-9_]{22,}")),
    ("AWS access key", re.compile(r"\b(?:AKIA|ASIA)[0-9A-Z]{16}\b")),
    ("Slack token", re.compile(r"\bxox[abposr]-[A-Za-z0-9-]{10,}")),
)
SECRET_NAME = re.compile(r"(?i)password|passwd|secret|token|api_?key")
SECRET_VALUE = re.compile(r"[\w.-]*[\"']?[ \t]*(?::|=|:=|=>)[ \t]*@?(?P<quote>[\"'])[^\"'\r\n]{8,}(?P=quote)")
# Spelled in pieces so this file is not itself reported as a license file.
LICENSE_START = re.compile(r"<Lic" + r"ense\b")
LICENSE_DATA = re.compile(r"Developer" + r"Data")


def check(path, text):
    """Returns the findings of one file; a finding names the rule, never the matched value."""
    lines = text.split("\n")
    findings = []
    for number, line in enumerate(lines, start=1):
        for rule, pattern in LINE_RULES:
            if pattern.search(line):
                findings.append(hooklib.Finding(path, number, HOOK, rule))
        if any(SECRET_VALUE.match(line, name.end()) for name in SECRET_NAME.finditer(line)):
            findings.append(hooklib.Finding(path, number, HOOK, "secret assigned to a literal"))
    if LICENSE_DATA.search(text):
        for number, line in enumerate(lines, start=1):
            if LICENSE_START.search(line):
                findings.append(hooklib.Finding(path, number, HOOK, "Unity license file"))
                break
    return hooklib.apply_allow_markers(HOOK, path, lines, findings)


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    return hooklib.run_text_hook(HOOK, argv, check)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

"""no-attribution: rejects assistant attribution in files and commit messages.

The patterns are assembled from fragments so this file and its tests do not match themselves.
"""

import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "no-attribution"
ASSISTANT_NAMES = ("Cla" + "ude", "Chat" + "GPT", "Co" + "pilot", "Gem" + "ini")
ASSISTANT_VENDORS = ("anthr" + "opic", "open" + "ai")
_names = "|".join(ASSISTANT_NAMES + ASSISTANT_VENDORS)
RULES = (
    ("co-author trailer naming an assistant",
     re.compile(r"(?i)co-auth" + r"ored-by:.*\b(?:" + _names + r"|assistant)\b")),
    ("assistant no-reply address", re.compile(r"(?i)noreply@" + ASSISTANT_VENDORS[0] + r"\.com")),
    ("generated-with attribution", re.compile(r"Generated" + r" with\b")),
    ("assistant tool name", re.compile(r"(?i)\b(?:" + "|".join(ASSISTANT_NAMES) + r")\b")),
    ("machine-written attribution",
     re.compile(r"(?i)\bAI[- ](?:" + "gener" + "ated|" + "writ" + r"ten)\b|\bwritten by " + "A" + r"I\b")),
)


def check_lines(path, lines, hook=HOOK):
    """Returns one finding per line and rule that matches."""
    findings = []
    for number, line in enumerate(lines, start=1):
        for rule, pattern in RULES:
            if pattern.search(line):
                findings.append(hooklib.Finding(path, number, hook, rule))
    return findings


def check(path, text):
    """Returns the findings of one file."""
    lines = text.split("\n")
    return hooklib.apply_allow_markers(HOOK, path, lines, check_lines(path, lines))


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    return hooklib.run_text_hook(HOOK, argv, check)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

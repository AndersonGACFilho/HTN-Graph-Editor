"""commit-message: conventional subject of at most 72 characters and no assistant attribution.

Usage: ``commit_message.py <message file>`` (commit-msg stage) or ``commit_message.py --range A..B``.
"""

import argparse
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402
import no_attribution  # noqa: E402

HOOK = "commit-message"
MAX_SUBJECT = 72
TYPES = ("feat", "fix", "docs", "refactor", "test", "chore")
SUBJECT = re.compile(r"^(?P<type>[a-z]+)(?:\((?P<scope>[a-z0-9][a-z0-9._/-]*)\))?: \S")
EXEMPT_SUBJECT = re.compile(r"^(?:Merge |Revert \"|fixup! |squash! )")
SCISSORS = re.compile(r"^# -+ >8 -+$")


def message_lines(message):
    """Returns the lines git keeps: comments and everything below the scissors line removed."""
    lines = []
    for line in message.replace("\r\n", "\n").split("\n"):
        if SCISSORS.match(line):
            break
        if line.startswith("#"):
            continue
        lines.append(line)
    while lines and not lines[-1].strip():
        lines.pop()
    while lines and not lines[0].strip():
        lines.pop(0)
    return lines


def check(label, message):
    """Returns the findings of one commit message; ``label`` names it in the output."""
    lines = message_lines(message)
    if not lines:
        return [hooklib.Finding(label, None, HOOK, "empty commit message")]
    findings = []
    subject = lines[0]
    if not EXEMPT_SUBJECT.match(subject):
        match = SUBJECT.match(subject)
        if not match:
            findings.append(hooklib.Finding(
                label, 1, HOOK, "subject is not 'type(scope): summary' or 'type: summary'"))
        elif match.group("type") not in TYPES:
            findings.append(hooklib.Finding(
                label, 1, HOOK, f"unknown type {match.group('type')!r} (use {', '.join(TYPES)})"))
        if len(subject) > MAX_SUBJECT:
            findings.append(hooklib.Finding(
                label, 1, HOOK, f"subject has {len(subject)} characters (at most {MAX_SUBJECT})"))
    findings.extend(no_attribution.check_lines(label, lines, HOOK))
    return findings


def _range_messages(revision_range):
    shas = hooklib.git("rev-list", "--reverse", revision_range).split()
    for sha in shas:
        yield sha[:12], hooklib.git("log", "-1", "--format=%B", sha)


def main(argv):
    """Checks a message file or every commit of a range and returns the exit code."""
    hooklib.configure_output()
    parser = argparse.ArgumentParser(prog=HOOK)
    parser.add_argument("--range", dest="revision_range", help="check every commit of A..B")
    parser.add_argument("message_file", nargs="?")
    args = parser.parse_args(argv)
    findings = []
    if args.revision_range:
        for label, message in _range_messages(args.revision_range):
            findings.extend(check(label, message))
    elif args.message_file:
        with open(args.message_file, encoding="utf-8", errors="replace") as handle:
            findings.extend(check(args.message_file, handle.read()))
    else:
        parser.error("give a message file or --range")
    return hooklib.report(findings)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

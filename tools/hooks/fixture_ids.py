"""fixture-ids: a conformance fixture's ``id`` equals its file name and matches the fixture id pattern."""

import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "fixture-ids"
# docs/specs/conformance.md, rule 1.
FIXTURE_ID = re.compile(r"^([0-9]{2}|partial-[0-9]{2})-[a-z0-9]+(-[a-z0-9]+)*$")


def check(path, text):
    """Returns the findings of one fixture file."""
    stem = os.path.splitext(os.path.basename(path))[0]
    try:
        scenario = json.loads(text)
    except ValueError as error:
        return [hooklib.Finding(path, getattr(error, "lineno", None), HOOK, "fixture is not valid JSON")]
    fixture_id = scenario.get("id") if isinstance(scenario, dict) else None
    if not isinstance(fixture_id, str):
        return [hooklib.Finding(path, None, HOOK, "fixture has no string id")]
    findings = []
    if fixture_id != stem:
        findings.append(hooklib.Finding(path, None, HOOK, f"id {fixture_id!r} differs from the file name {stem!r}"))
    if not FIXTURE_ID.match(fixture_id):
        findings.append(hooklib.Finding(path, None, HOOK, f"id {fixture_id!r} does not match {FIXTURE_ID.pattern}"))
    return findings


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    return hooklib.run_text_hook(HOOK, argv, check)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

"""file-hygiene: whitespace, final newline, line endings, conflict markers, size, JSON and YAML syntax."""

import argparse
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402

HOOK = "file-hygiene"
MAX_BYTES = 5 * 1024 * 1024
CONFLICT_START = re.compile(r"^(<{7}|\|{7})(?: |$)")
CONFLICT_END = re.compile(r"^>{7}(?: |$)")
CONFLICT_MIDDLE = re.compile(r"^={7}$")


def check_text(path, text, eol="lf", check_whitespace=True):
    """Returns the text findings of one file (``eol`` is the line ending ``.gitattributes`` asks for)."""
    findings = []
    lines = text.split("\n")
    markdown = path.lower().endswith((".md", ".markdown"))
    has_conflict_start = any(CONFLICT_START.match(line) for line in lines)
    for number, raw in enumerate(lines, start=1):
        line = raw[:-1] if raw.endswith("\r") else raw
        if raw.endswith("\r") and eol == "lf" and number < len(lines):
            findings.append(hooklib.Finding(path, number, HOOK, "CRLF line ending (expected LF)"))
        if check_whitespace and line != line.rstrip():
            hard_break = markdown and line.strip() and line.endswith("  ") and line.rstrip(" ") == line.rstrip()
            if not hard_break:
                findings.append(hooklib.Finding(path, number, HOOK, "trailing whitespace"))
        if CONFLICT_START.match(line) or CONFLICT_END.match(line) or (
                has_conflict_start and CONFLICT_MIDDLE.match(line)):
            findings.append(hooklib.Finding(path, number, HOOK, "merge conflict marker"))
    if check_whitespace and text and not text.endswith("\n"):
        findings.append(hooklib.Finding(path, None, HOOK, "missing final newline"))
    if path.lower().endswith(".json"):
        findings.extend(_check_json(path, text))
    if path.lower().endswith((".yml", ".yaml")):
        findings.extend(_check_yaml(path, text))
    return findings


def _check_json(path, text):
    try:
        json.loads(text)
    except ValueError as error:
        line = getattr(error, "lineno", None)
        message = getattr(error, "msg", str(error))
        return [hooklib.Finding(path, line, HOOK, f"invalid JSON: {message}")]
    return []


def _check_yaml(path, text):
    try:
        import yaml
    except ImportError:
        return []
    try:
        list(yaml.safe_load_all(text))
    except yaml.YAMLError as error:
        mark = getattr(error, "problem_mark", None)
        line = mark.line + 1 if mark is not None else None
        problem = getattr(error, "problem", None) or "parse error"
        return [hooklib.Finding(path, line, HOOK, f"invalid YAML: {problem}")]
    return []


def _attributes(paths):
    """Returns ``{path: {attribute: value}}`` for the attributes the hook needs."""
    result = {path: {} for path in paths}
    if not paths:
        return result
    output = hooklib.git("check-attr", "-z", "eol", "text", "filter", "--", *paths, check=False)
    parts = output.split("\0")
    for index in range(0, len(parts) - 2, 3):
        path, attribute, value = parts[index], parts[index + 1], parts[index + 2]
        result.setdefault(path, {})[attribute] = value
    return result


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    parser = argparse.ArgumentParser(prog=HOOK)
    parser.add_argument("--no-whitespace", default=None,
                        help="regex of paths whose whitespace and final newline are not checked")
    parser.add_argument("files", nargs="*")
    args = parser.parse_args(argv)
    skip_whitespace = re.compile(args.no_whitespace) if args.no_whitespace else None
    attributes = _attributes(args.files)
    findings = []
    yaml_notice = False
    for path in args.files:
        attrs = attributes.get(path, {})
        lfs = attrs.get("filter") == "lfs"
        try:
            size = os.path.getsize(path)
        except OSError:
            continue
        if size > MAX_BYTES and not lfs:
            findings.append(hooklib.Finding(path, None, HOOK, f"file is {size} bytes, over 5 MB, and not in Git LFS"))
        if lfs or attrs.get("text") == "unset":
            continue
        text = hooklib.read_text(path)
        if text is None:
            continue
        eol = "crlf" if attrs.get("eol") == "crlf" else "lf"
        whitespace = not (skip_whitespace and skip_whitespace.search(path))
        if path.lower().endswith((".yml", ".yaml")) and not yaml_notice:
            try:
                import yaml  # noqa: F401
            except ImportError:
                print(f"{HOOK}: PyYAML not importable; YAML syntax not checked")
                yaml_notice = True
        findings.extend(check_text(path, text, eol, whitespace))
    return hooklib.report(findings)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

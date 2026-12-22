"""magic-numbers: numeric literals on added lines other than 0, 1, -1 and 2 outside named constants."""

import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402
from csharp_source import CSharpSource  # noqa: E402

HOOK = "magic-numbers"
NUMBER = re.compile(
    r"(?<![\w.])(?P<body>0[xX][0-9a-fA-F_]+|0[bB][01_]+|(?:\d[\d_]*)?\.?\d[\d_]*(?:[eE][+-]?\d+)?)"
    r"(?P<suffix>[uU][lL]?|[lL][uU]?|[fFdDmM])?(?!\w)")
ALLOWED_VALUES = (0.0, 1.0, 2.0)
CONSTANT_DECLARATION = re.compile(r"\bconst\b|\bstatic\s+readonly\b|\breadonly\s+static\b")
PARAMETER_BEFORE_DEFAULT = re.compile(
    r"^\s*(?:\[[^\]]*\]\s*)?(?:(?:ref|in|out|params|this)\s+)?[\w.<>\[\],?]+(?:\s*<[^()]*>)?\s+\w+\s*=\s*-?\s*$")
STATEMENT_KEYWORD = re.compile(r"\b(for|foreach|while|if|using|switch|lock|catch|return|when)\s*$")


def numeric_value(body):
    """Returns the value of a literal's digits, or ``None`` when it cannot be parsed."""
    digits = body.replace("_", "")
    try:
        if digits[:2].lower() == "0x":
            return float(int(digits, 16))
        if digits[:2].lower() == "0b":
            return float(int(digits, 2))
        return float(digits)
    except ValueError:
        return None


def _attribute_spans(code_line):
    """Returns the ``[start, end)`` spans of attribute lists that open the line."""
    spans = []
    index = len(code_line) - len(code_line.lstrip())
    while index < len(code_line) and code_line[index] == "[":
        depth = 0
        end = index
        while end < len(code_line):
            if code_line[end] == "[":
                depth += 1
            elif code_line[end] == "]":
                depth -= 1
                if depth == 0:
                    break
            end += 1
        spans.append((index, end + 1))
        index = end + 1
        while index < len(code_line) and code_line[index] == " ":
            index += 1
    return spans


def _is_default_parameter(code_line, column):
    before = code_line[:column]
    depth = 0
    for index in range(len(before) - 1, -1, -1):
        char = before[index]
        if char == ")":
            depth += 1
        elif char == "(":
            if depth == 0:
                if STATEMENT_KEYWORD.search(before[:index]):
                    return False
                segment = before[index + 1:].split(",")[-1]
                return bool(PARAMETER_BEFORE_DEFAULT.match(segment))
            depth -= 1
    return False


def _allowed_by_context(source, line, column):
    code_line = source.code_lines[line - 1]
    if code_line.lstrip().startswith("#") or CONSTANT_DECLARATION.search(code_line):
        return True
    scopes = source.scopes_at(line, column)
    if scopes and scopes[-1].kind == "enum":
        return True
    if any(start <= column < end for start, end in _attribute_spans(code_line)):
        return True
    return _is_default_parameter(code_line, column)


def check(path, text, added):
    """Returns the findings of one C# file, looking only at the 1-based line numbers in ``added``."""
    source = CSharpSource(text)
    findings = []
    for line in sorted(added):
        if line < 1 or line > len(source.code_lines):
            continue
        for match in NUMBER.finditer(source.code_lines[line - 1]):
            value = numeric_value(match.group("body"))
            if value is not None and value in ALLOWED_VALUES:
                continue
            if _allowed_by_context(source, line, match.start()):
                continue
            findings.append(hooklib.Finding(
                path, line, HOOK, f"magic number {match.group(0)} (name it with a const or static readonly field)"))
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

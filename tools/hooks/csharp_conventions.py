"""csharp-conventions: the C# rules of CONTRIBUTING.md that need no compiler."""

import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import hooklib  # noqa: E402
from csharp_source import CSharpSource  # noqa: E402

HOOK = "csharp-conventions"
MARKER_WORDS = re.compile(r"\b(TODO|FIXME|HACK|XXX)\b")
FILE_SCOPED_NAMESPACE = re.compile(r"^\s*namespace\s+[\w.]+\s*;")
NAMESPACE_LINE = re.compile(r"^\s*namespace\s+[\w.]+")
USING_DIRECTIVE = re.compile(r"^\s*(?:global\s+)?using\s+(?!var\b|\()(?:static\s+)?[\w.]+(?:\s*=\s*[\w.<>, ]+)?\s*;")
MODIFIERS = r"(?:(?:public|protected|internal|private|static|sealed|abstract|partial|readonly|unsafe|new|ref)\s+)*"
TYPE_DECLARATION = re.compile(r"^\s*" + MODIFIERS + r"(class|struct|interface|enum|record)\s+([A-Za-z_]\w*)")
DELEGATE_DECLARATION = re.compile(r"^\s*" + MODIFIERS + r"delegate\s+[\w.<>\[\],? ]+?\s+([A-Za-z_]\w*)\s*[<(]")
ATTRIBUTE_PREFIX = re.compile(r"^\s*(\[[^\]]*\]\s*)+")
DOCUMENTED_MEMBER = re.compile(r"^(public|protected)\b")
SORT_CALL = re.compile(r"\.Sort\s*\(")
STATIC_WORD = re.compile(r"\bstatic\b")
NOT_A_FIELD = re.compile(r"\b(readonly|const|class|struct|interface|enum|record|delegate|event|operator|implicit|explicit|using)\b")
UNITY_ENGINE = re.compile(r"\bUnityEngine\b")
UNITY_EDITOR = re.compile(r"\bUnityEditor\b")
PACKAGE_DOCS = re.compile(r"(^|/)Packages/[^/]+/(Runtime|Editor)/")


def _strip_attributes(code_line):
    return ATTRIBUTE_PREFIX.sub("", code_line)


def _is_field(declaration):
    """True when a declaration line ends its head with ``=`` or ``;`` (a field, not a method or property)."""
    match = re.search(r"[=;{(]", declaration)
    if match is None or match.group(0) in "{(":
        return False
    return not declaration[match.start():].startswith("=>")


def _documentable(scopes):
    """True at namespace level or directly in a type body whose enclosing types are all public or protected."""
    return all(scope.kind == "namespace" or (scope.is_type and scope.visible) for scope in scopes)


def _has_summary_above(source, number):
    index = number - 2
    while index >= 0:
        raw = source.lines[index].strip()
        code = source.code_lines[index].strip()
        if not raw or (code.startswith("[") and code.endswith("]")) or raw.startswith("#"):
            index -= 1
            continue
        break
    block = []
    while index >= 0 and source.lines[index].strip().startswith("///"):
        block.append(source.lines[index])
        index -= 1
    text = "\n".join(block)
    return "<summary>" in text or "<inheritdoc" in text


def check(path, text):
    """Returns the findings of one C# file."""
    normalized = path.replace(os.sep, "/")
    source = CSharpSource(text)
    findings = []

    def add(line, problem):
        findings.append(hooklib.Finding(path, line, HOOK, problem))

    for number, line in enumerate(source.lines, start=1):
        match = MARKER_WORDS.search(line)
        if match:
            add(number, f"{match.group(1)} comment (open an issue instead)")

    namespace_line = None
    for number, code in enumerate(source.code_lines, start=1):
        if FILE_SCOPED_NAMESPACE.match(code):
            add(number, "file-scoped namespace (use a block-scoped namespace)")
        if namespace_line is None and NAMESPACE_LINE.match(code):
            namespace_line = number
    if namespace_line is not None:
        for number, code in enumerate(source.code_lines[:namespace_line - 1], start=1):
            if USING_DIRECTIVE.match(code):
                add(number, "using directive before the namespace (place it inside the namespace block)")

    stem = os.path.splitext(os.path.basename(normalized))[0]
    public_types = []
    for number, code in enumerate(source.code_lines, start=1):
        scopes = source.scopes_at(number)
        if any(scope.kind != "namespace" for scope in scopes):
            continue
        declaration = _strip_attributes(code)
        if not re.match(r"^\s*public\b", declaration):
            continue
        match = TYPE_DECLARATION.match(declaration)
        name = match.group(2) if match else None
        if name is None:
            delegate = DELEGATE_DECLARATION.match(declaration)
            name = delegate.group(1) if delegate else None
        if name is not None:
            public_types.append((number, name))
    if len(public_types) > 1:
        for number, name in public_types[1:]:
            add(number, f"second public top-level type {name} (one public type per file)")
    if public_types:
        number, name = public_types[0]
        if stem != name and not stem.startswith(name + "."):
            add(number, f"public type {name} does not match the file name {stem}")

    if PACKAGE_DOCS.search(normalized):
        for number, code in enumerate(source.code_lines, start=1):
            declaration = _strip_attributes(code).strip()
            if not DOCUMENTED_MEMBER.match(declaration):
                continue
            if not _documentable(source.scopes_at(number)):
                continue
            if not _has_summary_above(source, number):
                add(number, "public or protected member without a /// <summary> (or <inheritdoc/>)")

    in_core = "/Runtime/Core/" in "/" + normalized
    in_unity_layer = "/Runtime/Unity/" in "/" + normalized
    if in_core:
        for number, code in enumerate(source.code_lines, start=1):
            if SORT_CALL.search(code):
                add(number, "unstable .Sort( in Runtime/Core (use a stable sort)")
            if UNITY_ENGINE.search(code) or UNITY_EDITOR.search(code):
                add(number, "UnityEngine or UnityEditor referenced from Runtime/Core")
            scopes = source.scopes_at(number)
            if not scopes or not scopes[-1].is_type:
                continue
            declaration = _strip_attributes(code)
            if not STATIC_WORD.search(declaration) or NOT_A_FIELD.search(declaration):
                continue
            if _is_field(declaration):
                add(number, "mutable static field in Runtime/Core (make it const or readonly)")
    if in_unity_layer:
        for number, code in enumerate(source.code_lines, start=1):
            if UNITY_EDITOR.search(code):
                add(number, "UnityEditor referenced from Runtime/Unity")

    return hooklib.apply_allow_markers(HOOK, path, source.lines, findings)


def main(argv):
    """Checks the given files and returns the exit code."""
    hooklib.configure_output()
    return hooklib.run_text_hook(HOOK, argv, check)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

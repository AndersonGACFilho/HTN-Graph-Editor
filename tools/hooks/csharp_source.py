"""A small C# scanner for the hooks: blanks comments and strings, lists literals and tracks brace scopes."""

import bisect
import re

TYPE_HEADER = re.compile(r"\b(class|struct|interface|enum|record)\s+([A-Za-z_]\w*)")
NAMESPACE_HEADER = re.compile(r"\bnamespace\s+([A-Za-z_][\w.]*)")
TYPE_KINDS = ("class", "struct", "interface", "enum", "record")


class Literal:
    """A string literal: 1-based ``line``, 0-based ``column``, raw ``value`` and ``kind``."""

    def __init__(self, line, column, value, kind):
        self.line = line
        self.column = column
        self.value = value
        self.kind = kind


class Scope:
    """One brace scope: ``kind`` is ``namespace``, a type keyword or ``block``; ``name`` may be ``None``.

    ``visible`` is true for a type declared ``public`` or ``protected``.
    """

    def __init__(self, kind, name, visible=False):
        self.kind = kind
        self.name = name
        self.visible = visible

    @property
    def is_type(self):
        """True for class, struct, interface, enum and record bodies."""
        return self.kind in TYPE_KINDS


class CSharpSource:
    """The scanned form of one C# file."""

    def __init__(self, text):
        self.text = text
        self.code, self.literals = _blank(text)
        self.lines = text.split("\n")
        self.code_lines = self.code.split("\n")
        self._line_starts = [0]
        for index, char in enumerate(text):
            if char == "\n":
                self._line_starts.append(index + 1)
        self._events_offsets, self._events_stacks = _scopes(self.code)

    def offset(self, line, column):
        """Returns the text offset of a 1-based line and 0-based column."""
        return self._line_starts[line - 1] + column

    def scopes_at(self, line, column=0):
        """Returns the tuple of scopes enclosing the given position, outermost first."""
        position = self.offset(line, column)
        index = bisect.bisect_right(self._events_offsets, position) - 1
        return self._events_stacks[index] if index >= 0 else ()


def _blank(text):
    """Returns the text with comment and string contents replaced by spaces, and the string literals."""
    out = list(text)
    literals = []
    i = 0
    n = len(text)
    line = 1
    line_start = 0

    def blank(start, end):
        for k in range(start, end):
            if out[k] != "\n":
                out[k] = " "

    while i < n:
        c = text[i]
        if c == "\n":
            line += 1
            line_start = i + 1
            i += 1
            continue
        if c == "/" and i + 1 < n and text[i + 1] == "/":
            end = text.find("\n", i)
            end = n if end < 0 else end
            blank(i, end)
            i = end
            continue
        if c == "/" and i + 1 < n and text[i + 1] == "*":
            end = text.find("*/", i + 2)
            end = n if end < 0 else end + 2
            blank(i, end)
            for k in range(i, end):
                if text[k] == "\n":
                    line += 1
                    line_start = k + 1
            i = end
            continue
        if c == "'":
            j = i + 1
            while j < n and text[j] not in "'\n":
                j += 2 if text[j] == "\\" else 1
            blank(i + 1, min(j, n))
            i = j + 1
            continue
        prefix_match = re.match(r'(\$@|@\$|@|\$)?"', text[i:i + 3])
        if prefix_match and (i == 0 or not (text[i - 1].isalnum() or text[i - 1] == "_")):
            prefix = prefix_match.group(1) or ""
            verbatim = "@" in prefix
            kind = "interpolated" if "$" in prefix else ("verbatim" if verbatim else "regular")
            start = i + len(prefix) + 1
            j = start
            literal_line = line
            column = i - line_start
            while j < n:
                ch = text[j]
                if verbatim:
                    if ch == '"':
                        if j + 1 < n and text[j + 1] == '"':
                            j += 2
                            continue
                        break
                    if ch == "\n":
                        line += 1
                        line_start = j + 1
                else:
                    if ch == "\\":
                        j += 2
                        continue
                    if ch == '"' or ch == "\n":
                        break
                j += 1
            end = min(j, n)
            literals.append(Literal(literal_line, column, text[start:end], kind))
            blank(start, end)
            i = end + 1
            continue
        i += 1
    return "".join(out), literals


def _classify(header):
    namespace = NAMESPACE_HEADER.search(header)
    if namespace:
        return Scope("namespace", namespace.group(1))
    match = TYPE_HEADER.search(header)
    if match:
        visible = re.search(r"\b(public|protected)\b", header[:match.start()]) is not None
        return Scope(match.group(1), match.group(2), visible)
    return Scope("block", None)


def _scopes(code):
    offsets = [0]
    stacks = [()]
    stack = []
    header_start = 0
    for index, char in enumerate(code):
        if char == "{":
            stack.append(_classify(code[header_start:index]))
            offsets.append(index + 1)
            stacks.append(tuple(stack))
            header_start = index + 1
        elif char == "}":
            if stack:
                stack.pop()
            offsets.append(index)
            stacks.append(tuple(stack))
            header_start = index + 1
        elif char == ";":
            header_start = index + 1
    return offsets, stacks

import unittest

import support

import file_hygiene


def problems(path, text):
    return [finding.problem for finding in file_hygiene.check_text(path, text)]


class FileHygieneTests(unittest.TestCase):
    def test_TrailingWhitespace_InCs_IsReported(self):
        self.assertIn("trailing whitespace", problems("A.cs", "class A { }   \n"))

    def test_MissingFinalNewline_IsReported(self):
        self.assertIn("missing final newline", problems("A.cs", "class A { }"))

    def test_ConflictMarker_IsReported(self):
        text = (f"{support.CONFLICT_START} HEAD\na\n{support.CONFLICT_MIDDLE}\nb\n"
                f"{support.CONFLICT_END} branch\n")
        self.assertIn("merge conflict marker", problems("notes.txt", text))

    def test_InvalidJson_IsReported(self):
        self.assertTrue(any(p.startswith("invalid JSON") for p in problems("data.json", '{"id": }\n')))


if __name__ == "__main__":
    unittest.main()

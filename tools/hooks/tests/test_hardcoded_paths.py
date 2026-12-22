import unittest

import support  # noqa: F401

import hardcoded_paths


def problems(text):
    return [finding.problem for finding in hardcoded_paths.check("build.sh", text)]


class HardcodedPathsTests(unittest.TestCase):
    def test_HomePath_IsReported(self):
        self.assertIn("home folder path", problems("cd /ho" + "me/someone/project\n"))

    def test_DriveLetter_IsReported(self):
        self.assertIn("drive letter path", problems('path = "D' + ':\\\\Games\\\\Project"\n'))

    def test_OptPath_IsAllowed(self):
        self.assertEqual(problems("export PATH=/opt/unity/bin:/usr/local/bin:$HOME/bin:~/tools\n"), [])


if __name__ == "__main__":
    unittest.main()

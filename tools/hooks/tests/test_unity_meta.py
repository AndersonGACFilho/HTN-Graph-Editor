import unittest

import support  # noqa: F401

import unity_meta

ROOTS = ["unity/Assets"]


def problems(staged, indexed, guids=None):
    return [str(finding) for finding in unity_meta.check(staged, indexed, guids or {}, ROOTS)]


class UnityMetaTests(unittest.TestCase):
    def test_FileWithoutMeta_IsReported(self):
        indexed = ["unity/Assets/Demo.meta", "unity/Assets/Demo/Robot.cs"]
        self.assertEqual(problems(["unity/Assets/Demo/Robot.cs"], indexed),
                         ["unity/Assets/Demo/Robot.cs: unity-meta: file has no .meta"])

    def test_OrphanMeta_IsReported(self):
        indexed = ["unity/Assets/Gone.cs.meta"]
        self.assertEqual(problems(["unity/Assets/Gone.cs.meta"], indexed),
                         ["unity/Assets/Gone.cs.meta: unity-meta: orphan .meta: unity/Assets/Gone.cs does not exist"])

    def test_DuplicateGuid_IsReported(self):
        indexed = ["unity/Assets/A.cs", "unity/Assets/A.cs.meta", "unity/Assets/B.cs", "unity/Assets/B.cs.meta"]
        guids = {"unity/Assets/A.cs.meta": "0" * 32, "unity/Assets/B.cs.meta": "0" * 32}
        self.assertIn("unity/Assets/B.cs.meta: unity-meta: guid " + "0" * 32 + " also used by unity/Assets/A.cs.meta",
                      problems(["unity/Assets/B.cs.meta"], indexed, guids))


if __name__ == "__main__":
    unittest.main()

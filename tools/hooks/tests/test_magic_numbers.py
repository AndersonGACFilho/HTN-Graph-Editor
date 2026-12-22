import unittest

import support

import magic_numbers

PATH = "unity/Assets/Demo/Scripts/Robots/RobotJumper.cs"


def in_class(line):
    return ("namespace HtnGraph.Demo\n"
            "{\n"
            "    internal sealed class RobotJumper\n"
            "    {\n"
            f"        {line}\n"
            "    }\n"
            "}\n")


def problems(line):
    return [finding.problem for finding in magic_numbers.check(PATH, in_class(line), {5})]


class MagicNumbersTests(unittest.TestCase):
    def test_LiteralInMethod_IsReported(self):
        self.assertEqual(len(problems("private float Speed() { return 3.5f; }")), 1)

    def test_ConstDeclaration_IsAllowed(self):
        self.assertEqual(problems("private const float JumpSpeed = 3.5f;"), [])

    def test_AttributeArgument_IsAllowed(self):
        self.assertEqual(problems("[Range(0.5f, 10f)] public float Height = 1f;"), [])

    def test_ZeroOneTwo_AreAllowed(self):
        self.assertEqual(problems("private float Mix(float x) { return x * 0 + 1.0f - -1 * 2d + 1L; }"), [])

    def test_AllowMarkerWithoutReason_IsReported(self):
        self.assertIn("hook-allow marker without a reason",
                      problems(f"private int Count() {{ return 7; }} // {support.ALLOW} magic-numbers"))


if __name__ == "__main__":
    unittest.main()

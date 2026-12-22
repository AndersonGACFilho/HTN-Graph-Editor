import unittest

import support  # noqa: F401

import hardcoded_ids

PATH = "unity/Assets/Demo/Scripts/Robots/RobotBrain.cs"


def source(type_name, statement):
    return ("namespace HtnGraph.Demo\n"
            "{\n"
            f"    internal static class {type_name}\n"
            "    {\n"
            f"        {statement}\n"
            "    }\n"
            "}\n")


def problems(text, added):
    return hardcoded_ids.check(PATH, text, added)


class HardcodedIdsTests(unittest.TestCase):
    def test_IdLiteralInDemo_IsReported(self):
        self.assertEqual(len(problems(source("RobotBrain", 'private static string Next() => "robot.patrol";'), {5})), 1)

    def test_IdLiteralInFactsClass_IsAllowed(self):
        self.assertEqual(problems(source("RobotFacts", 'public const string Battery = "robot_battery";'), {5}), [])

    def test_PlainWord_IsAllowed(self):
        self.assertEqual(problems(source("RobotBrain", 'private static string Next() => "patrol";'), {5}), [])

    def test_UnchangedLine_IsNotChecked(self):
        self.assertEqual(problems(source("RobotBrain", 'private static string Next() => "robot.patrol";'), {1}), [])


if __name__ == "__main__":
    unittest.main()

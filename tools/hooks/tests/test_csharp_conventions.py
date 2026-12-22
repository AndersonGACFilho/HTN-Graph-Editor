import unittest

import support  # noqa: F401

import csharp_conventions

CORE = "unity/Packages/com.andersongacfilho.htn-graph/Runtime/Core/World/Sample.cs"

CONVENTIONAL = """namespace HtnGraph.World
{
    using System.Collections.Generic;

    /// <summary>A conventional sample.</summary>
    public sealed class Sample
    {
        private static readonly List<int> Empty = new List<int>();
        private const int Limit = 4;
        private int _count;

        /// <summary>Counts one more.</summary>
        public void Add()
        {
            _count++;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return "sample";
        }
    }
}
"""


def problems(text, path=CORE):
    return [finding.problem for finding in csharp_conventions.check(path, text)]


def in_class(body):
    return ("namespace HtnGraph.World\n{\n    /// <summary>Sample.</summary>\n    public sealed class Sample\n"
            "    {\n" + body + "\n    }\n}\n")


class CSharpConventionsTests(unittest.TestCase):
    def test_Todo_IsReported(self):
        self.assertTrue(any(p.startswith("TODO") for p in problems(in_class("        // TODO: later"))))

    def test_UsingBeforeNamespace_IsReported(self):
        self.assertIn("using directive before the namespace (place it inside the namespace block)",
                      problems("using System;\n" + in_class("")))

    def test_FileScopedNamespace_IsReported(self):
        text = "namespace HtnGraph.World;\n\n/// <summary>Sample.</summary>\npublic sealed class Sample { }\n"
        self.assertIn("file-scoped namespace (use a block-scoped namespace)", problems(text))

    def test_TwoPublicTypes_IsReported(self):
        text = in_class("") + "namespace HtnGraph.World\n{\n    /// <summary>Other.</summary>\n    public sealed class Other { }\n}\n"
        self.assertIn("second public top-level type Other (one public type per file)", problems(text))

    def test_PublicMemberWithoutSummary_IsReported(self):
        self.assertIn("public or protected member without a /// <summary> (or <inheritdoc/>)",
                      problems(in_class("        public int Count { get; }")))

    def test_SortInCore_IsReported(self):
        body = "        /// <summary>Sorts.</summary>\n        public void Order(System.Collections.Generic.List<int> v)\n" \
               "        {\n            v.Sort();\n        }"
        self.assertIn("unstable .Sort( in Runtime/Core (use a stable sort)", problems(in_class(body)))

    def test_MutableStaticInCore_IsReported(self):
        self.assertIn("mutable static field in Runtime/Core (make it const or readonly)",
                      problems(in_class("        private static int _created;")))

    def test_ConventionalFile_HasNoFindings(self):
        self.assertEqual(problems(CONVENTIONAL), [])


if __name__ == "__main__":
    unittest.main()

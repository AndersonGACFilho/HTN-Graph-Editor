namespace HtnGraph.Tests.Hddl
{
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using HtnGraph.Effects;
    using HtnGraph.Hddl;
    using NUnit.Framework;
    using static HddlTestDomains;

    /// <summary>Tests of the "; @htn" comments.</summary>
    public class HddlStructuredCommentTests
    {
        /// <summary>The first line marks the format.</summary>
        [Test]
        public void ExportDomain_CommentsOn_FirstLineIsFormatMarker()
        {
            Assert.That(new HddlExporter().ExportDomain(Guideline()).Text.Split('\n')[0], Is.EqualTo("; @htn-graph format=1"));
        }

        /// <summary>Each element's digest is the SHA-256 of its text.</summary>
        [Test]
        public void ExportDomain_CommentsOn_DigestMatchesElementText()
        {
            var lines = new HddlExporter().ExportDomain(Guideline()).Text.Split('\n');
            var index = System.Array.FindIndex(lines, l => l.StartsWith("  (:method get_c-has_a_and_b"));
            var element = string.Join("\n", lines.Skip(index).Take(5)).Substring(2);
            var digest = lines[index - 1].Split(new[] { "\"digest\":\"" }, System.StringSplitOptions.None)[1].Substring(0, 64);

            Assert.That(digest, Is.EqualTo(Sha(element)));
        }

        /// <summary>A comment preserves the arithmetic effect.</summary>
        [Test]
        public void ExportDomain_CommentsOn_MarksArithmeticLossPreserved()
        {
            var domain = Single(effects: new EffectSet("Spend", EffectType.PlanOnly, new Effect("Ammo", EffectOperator.Add, -1)));

            Assert.That(new HddlExporter().ExportDomain(domain).Losses.Items.Single(i => i.Kind == HddlLossKind.ArithmeticEffect).PreservedInComments, Is.True);
        }

        /// <summary>With comments off nothing starts with a semicolon.</summary>
        [Test]
        public void ExportDomain_CommentsOff_WritesNoComment()
        {
            Assert.That(new HddlExporter(new HddlExportOptions(false)).ExportDomain(Guideline()).Text, Does.Not.Contain(";"));
        }

        private static string Sha(string text)
        {
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
            }
        }
    }
}

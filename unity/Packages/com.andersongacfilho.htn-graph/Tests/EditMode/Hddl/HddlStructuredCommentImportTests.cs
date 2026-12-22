namespace HtnGraph.Tests.Hddl
{
    using System.Linq;
    using HtnGraph.Effects;
    using HtnGraph.Hddl;
    using NUnit.Framework;
    using static HddlImporterTests;
    using static HddlTestDomains;

    /// <summary>Tests of the "; @htn" comments on import.</summary>
    public class HddlStructuredCommentImportTests
    {
        /// <summary>Invariants come back as invariants.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresInvariants()
        {
            Assert.That(HddlCommentJson.Constraint(Imported().GetMethod("patrol.armed").Invariants[0]), Is.EqualTo(HddlCommentJson.Constraint(Rich().GetMethod("patrol.armed").Invariants[0])));
        }

        /// <summary>The effect type comes back.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresEffectType()
        {
            Assert.That(Imported().GetPrimitive("shoot").Effects[0].Type, Is.EqualTo(EffectType.PlanAndExecute));
        }

        /// <summary>The arithmetic effect and its default come back.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresArithmeticEffect()
        {
            Assert.That(HddlCommentJson.EffectSet(Imported().GetPrimitive("shoot").Effects[0]), Is.EqualTo(HddlCommentJson.EffectSet(Rich().GetPrimitive("shoot").Effects[0])));
        }

        /// <summary>The display name comes back.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresDisplayName()
        {
            Assert.That(Imported().GetCompound("patrol").Name, Is.EqualTo("Patrol Area"));
        }

        /// <summary>The Behavior tag comes back.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresBehaviorTag()
        {
            Assert.That(Imported().GetCompound("patrol").IsBehavior, Is.True);
        }

        /// <summary>The action id comes back.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresActionId()
        {
            Assert.That(Imported().GetPrimitive("shoot").ActionId, Is.EqualTo("demo.shoot"));
        }

        /// <summary>Without element comments the predicates comment still restores the keys.</summary>
        [Test]
        public void ImportDomain_ValidComment_RestoresOriginalKeyNames()
        {
            var lines = Exported().Split('\n').Where(l => !l.TrimStart().StartsWith("; @htn {\"element\":\"action", System.StringComparison.Ordinal));
            var domain = new HddlImporter().ImportDomain(string.Join("\n", lines)).Domain;

            Assert.That(domain.GetPrimitive("sleep").Effects[0].Effects[0].Key, Is.EqualTo("IsReady"));
        }

        /// <summary>An element edited after export keeps its HDDL meaning and drops its comment.</summary>
        [Test]
        public void ImportDomain_DigestMismatch_IgnoresCommentWithHddlCommentIgnored()
        {
            var edited = Exported().Replace("(:task rest :parameters ())", "(:task rest  :parameters ())");

            Assert.That(Codes(new HddlImporter().ImportDomain(edited)), Does.Contain(HddlIssueCodes.CommentIgnored));
        }

        /// <summary>Another format version disables the comments.</summary>
        [Test]
        public void ImportDomain_UnknownFormatVersion_IgnoresCommentsWithHddlCommentIgnored()
        {
            var other = Exported().Replace("; @htn-graph format=1", "; @htn-graph format=2");

            Assert.That(Codes(new HddlImporter().ImportDomain(other)), Does.Contain(HddlIssueCodes.CommentIgnored));
        }

        /// <summary>With comments off the plain mapping applies.</summary>
        [Test]
        public void ImportDomain_CommentsDisabled_UsesPlainMapping()
        {
            var domain = new HddlImporter(new HddlImportOptions(readStructuredComments: false)).ImportDomain(Exported()).Domain;

            Assert.That(domain.GetCompound("patrol").Name, Is.EqualTo("patrol"));
        }

        internal static string Exported()
        {
            return new HddlExporter().ExportDomain(Rich()).Text;
        }

        private static HtnGraph.Domain.Domain Imported()
        {
            return new HddlImporter().ImportDomain(Exported()).Domain;
        }
    }
}

namespace HtnGraph.Tests.Hddl
{
    using HtnGraph.Hddl;
    using NUnit.Framework;

    /// <summary>Tests of the HDDL name mapping.</summary>
    public class HddlNameMapperTests
    {
        /// <summary>Mixed case is lowered.</summary>
        [Test]
        public void Map_MixedCaseKey_Lowercases()
        {
            Assert.That(new HddlNameMapper().Get("HasKey"), Is.EqualTo("haskey"));
        }

        /// <summary>A method id's dot becomes a hyphen.</summary>
        [Test]
        public void Map_MethodId_ReplacesDotWithHyphen()
        {
            Assert.That(new HddlNameMapper().Get("get_c.fetch"), Is.EqualTo("get_c-fetch"));
        }

        /// <summary>Other characters become underscores.</summary>
        [Test]
        public void Map_InvalidCharacter_ReplacedWithUnderscore()
        {
            Assert.That(new HddlNameMapper().Get("combat/aim now"), Is.EqualTo("combat_aim_now"));
        }

        /// <summary>A leading digit gets an x.</summary>
        [Test]
        public void Map_LeadingDigit_PrefixedWithX()
        {
            Assert.That(new HddlNameMapper().Get("2fast"), Is.EqualTo("x2fast"));
        }

        /// <summary>Keys HasA and hasa map to hasa and hasa-2.</summary>
        [Test]
        public void Map_CaseCollision_AppendsSuffixTwo()
        {
            var mapper = new HddlNameMapper();

            Assert.That((mapper.Get("HasA"), mapper.Get("hasa")), Is.EqualTo(("hasa", "hasa-2")));
        }
    }
}

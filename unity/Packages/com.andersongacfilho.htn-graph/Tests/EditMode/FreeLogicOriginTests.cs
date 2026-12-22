namespace HtnGraph.Tests
{
    using System;
    using NUnit.Framework;

    /// <summary>Tests of FreeLogicOrigin.</summary>
    public class FreeLogicOriginTests
    {
        /// <summary>A null file is stored as empty.</summary>
        [Test]
        public void ForLambda_NullFile_StoresEmptyString()
        {
            Assert.That(FreeLogicOrigin.ForLambda(null, 3).SourceFile, Is.EqualTo(string.Empty));
        }

        /// <summary>A negative line is rejected.</summary>
        [Test]
        public void ForLambda_NegativeLine_ThrowsArgumentOutOfRangeException()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => FreeLogicOrigin.ForLambda("a.cs", -1));
        }

        /// <summary>A null type is rejected.</summary>
        [Test]
        public void ForClass_NullType_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => FreeLogicOrigin.ForClass(null));
        }

        /// <summary>A file and a positive line are a location.</summary>
        [Test]
        public void HasSourceLocation_FileAndPositiveLine_IsTrue()
        {
            Assert.That(FreeLogicOrigin.ForLambda("a.cs", 1).HasSourceLocation, Is.True);
        }

        /// <summary>Line 0 is unknown.</summary>
        [Test]
        public void HasSourceLocation_LineZero_IsFalse()
        {
            Assert.That(FreeLogicOrigin.ForLambda("a.cs", 0).HasSourceLocation, Is.False);
        }

        /// <summary>Only the file name is printed.</summary>
        [Test]
        public void ToString_Lambda_UsesFileNameOnly()
        {
            Assert.That(FreeLogicOrigin.ForLambda("/home/dev/Game/Assets/Npc/Domain.cs", 42).ToString(), Is.EqualTo("lambda at Domain.cs:42")); // hook-allow: hardcoded-paths sample absolute path under test
        }

        /// <summary>An unknown location says so.</summary>
        [Test]
        public void ToString_UnknownLambda_SaysSourceUnknown()
        {
            Assert.That(FreeLogicOrigin.ForLambda(string.Empty, 0).ToString(), Is.EqualTo("lambda (source unknown)"));
        }

        /// <summary>A class prints its full name.</summary>
        [Test]
        public void ToString_Class_UsesFullTypeName()
        {
            Assert.That(FreeLogicOrigin.ForClass(typeof(LowHealth)).ToString(), Is.EqualTo("class HtnGraph.Tests.LowHealth"));
        }

        /// <summary>Different lines are different origins.</summary>
        [Test]
        public void Equals_SameFileDifferentLine_IsFalse()
        {
            Assert.That(FreeLogicOrigin.ForLambda("a.cs", 1).Equals(FreeLogicOrigin.ForLambda("a.cs", 2)), Is.False);
        }
    }
}

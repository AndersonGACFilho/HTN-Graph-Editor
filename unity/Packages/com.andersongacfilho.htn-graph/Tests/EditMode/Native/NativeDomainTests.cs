namespace HtnGraph.Tests.Native
{
    using System;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of building a domain in the native core and of its error translation.</summary>
    public class NativeDomainTests
    {
        /// <summary>An invalid task ID gives the C# core's exception and message.</summary>
        [Test]
        public void AddPrimitive_InvalidId_UsesTheCoreMessage()
        {
            using var domain = new NativeDomain();
            var expected = MessageOf(() => StableId.RequireTaskId("Go To"));

            Assert.That(() => domain.AddPrimitive("Go To"), Throws.TypeOf<DomainDefinitionException>().With.Message.EqualTo(expected));
        }

        /// <summary>An invalid method ID gives the C# core's exception and message.</summary>
        [Test]
        public void AddMethod_InvalidId_UsesTheCoreMessage()
        {
            using var domain = new NativeDomain();
            var compound = domain.AddCompound("escape");
            var expected = MessageOf(() => StableId.RequireMethodId("escape"));

            Assert.That(() => domain.AddMethod(compound, "escape"), Throws.TypeOf<DomainDefinitionException>().With.Message.EqualTo(expected));
        }

        /// <summary>A method ID whose compound part names another compound is invalid.</summary>
        [Test]
        public void AddMethod_IdOfAnotherCompound_ThrowsDomainDefinitionException()
        {
            using var domain = new NativeDomain();
            var compound = domain.AddCompound("escape");

            Assert.That(() => domain.AddMethod(compound, "other.way"), Throws.TypeOf<DomainDefinitionException>());
        }

        /// <summary>A duplicate compound ID gives the C# core's duplicate message.</summary>
        [Test]
        public void AddCompound_DuplicateId_UsesTheCoreMessage()
        {
            using var domain = new NativeDomain();
            domain.AddCompound("escape");
            var expected = new DomainDefinitionException(new[] { "Duplicate compound ID 'escape'" }).Message;

            Assert.That(() => domain.AddCompound("escape"), Throws.TypeOf<DomainDefinitionException>().With.Message.EqualTo(expected));
        }

        /// <summary>A change after a planner froze the domain gives the C# core's builder message.</summary>
        [Test]
        public void AddPrimitive_AfterPlannerCreated_ThrowsTheCoreFrozenMessage()
        {
            using var domain = new NativeDomain();
            using var planner = new NativePlanner(domain);

            Assert.That(() => domain.AddPrimitive("late"), Throws.InvalidOperationException.With.Message.EqualTo("The builder has already built its domain"));
        }

        /// <summary>Every effect operator of the C# core is accepted.</summary>
        [Test]
        public void AddPrimitiveEffect_EveryOperator_IsAccepted()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("gold");
            var task = domain.AddPrimitive("change_gold");

            Assert.That(
                () =>
                {
                    foreach (EffectOperator op in Enum.GetValues(typeof(EffectOperator)))
                    {
                        domain.AddPrimitiveEffect(task, key, op, WorldValue.FromInt(2));
                    }
                },
                Throws.Nothing);
        }

        /// <summary>Interning a String literal twice returns the same id.</summary>
        [Test]
        public void InternString_SameTextTwice_ReturnsTheSameId()
        {
            using var domain = new NativeDomain();
            var first = domain.InternString("guard");

            Assert.That(domain.InternString("guard"), Is.EqualTo(first));
        }

        /// <summary>Interning a key twice returns the same id.</summary>
        [Test]
        public void InternKey_SameNameTwice_ReturnsTheSameId()
        {
            using var domain = new NativeDomain();
            var first = domain.InternKey("gold");

            Assert.That(domain.InternKey("gold"), Is.EqualTo(first));
        }

        /// <summary>A domain with a live planner cannot be disposed.</summary>
        [Test]
        public void Dispose_WithLivePlanner_ThrowsInvalidOperationException()
        {
            var domain = new NativeDomain();
            var planner = new NativePlanner(domain);

            Assert.That(() => domain.Dispose(), Throws.InvalidOperationException);
            planner.Dispose();
            domain.Dispose();
        }

        /// <summary>A depth limit outside [1, 1024] is rejected before reaching native code.</summary>
        [Test]
        public void NativePlanner_DepthLimitAbove1024_ThrowsArgumentOutOfRange()
        {
            using var domain = new NativeDomain();

            Assert.That(() => new NativePlanner(domain, 1025), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        private static string MessageOf(Action call)
        {
            try
            {
                call();
            }
            catch (Exception exception)
            {
                return exception.Message;
            }

            return null;
        }
    }
}

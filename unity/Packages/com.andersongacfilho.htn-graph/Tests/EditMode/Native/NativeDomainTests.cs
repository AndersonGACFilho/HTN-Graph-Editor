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
        /// <summary>An invalid explicit task ID gives the C# core's exception and message.</summary>
        [Test]
        public void Build_InvalidTaskId_UsesTheCoreMessage()
        {
            var expected = MessageOf(() => new DomainBuilder("D").Compound("Go", "Go To").End().Build());
            using var builder = new NativeDomainBuilder("D");
            builder.Compound("Go", "Go To");

            Assert.That(() => builder.Build(), Throws.TypeOf<DomainDefinitionException>().With.Message.EqualTo(expected));
        }

        /// <summary>An invalid explicit method ID gives the C# core's exception and message.</summary>
        [Test]
        public void Build_InvalidMethodId_UsesTheCoreMessage()
        {
            var expected = MessageOf(() => new DomainBuilder("D").Compound("Escape").Method("Way", "escape").End().End().Build());
            using var builder = new NativeDomainBuilder("D");
            builder.Compound("Escape").Method("Way", "escape");

            Assert.That(() => builder.Build(), Throws.TypeOf<DomainDefinitionException>().With.Message.EqualTo(expected));
        }

        /// <summary>A method ID whose compound part names another compound builds (the validator warns).</summary>
        [Test]
        public void Build_MethodIdOfAnotherCompound_Builds()
        {
            using var builder = new NativeDomainBuilder("D");
            builder.Compound("Escape").Method("Way", "other.way");
            using var domain = builder.Build();

            Assert.That(domain.MethodId(0), Is.EqualTo("other.way"));
        }

        /// <summary>A duplicate compound ID gives the C# core's builder problem.</summary>
        [Test]
        public void Build_DuplicateCompoundId_UsesTheCoreMessage()
        {
            var expected = new DomainDefinitionException(new[] { "Compound ID 'escape' is declared twice" }).Message;
            using var builder = new NativeDomainBuilder("D");
            builder.Compound("Escape");
            builder.Compound("escape!");

            Assert.That(() => builder.Build(), Throws.TypeOf<DomainDefinitionException>().With.Message.EqualTo(expected));
        }

        /// <summary>A change after a planner built the domain gives the C# core's builder message.</summary>
        [Test]
        public void AddConstraint_AfterPlannerCreated_ThrowsTheCoreFrozenMessage()
        {
            using var domain = new NativeDomain();
            using var planner = new NativePlanner(domain);

            Assert.That(() => domain.AddConstraint("Late", c => { }), Throws.InvalidOperationException.With.Message.EqualTo("The builder has already built its domain"));
        }

        /// <summary>A parameterless domain is named "Domain", ID domain.</summary>
        [Test]
        public void Constructor_NoName_IsDomain()
        {
            using var domain = new NativeDomain();

            Assert.That(domain.Id + " " + domain.Name, Is.EqualTo("domain Domain"));
        }

        /// <summary>Every effect operator of the C# core is accepted.</summary>
        [Test]
        public void AddEffectSet_EveryOperator_IsAccepted()
        {
            using var domain = new NativeDomain();

            Assert.That(
                () => domain.AddEffectSet("Change gold", EffectType.PlanOnly, e =>
                {
                    foreach (EffectOperator op in Enum.GetValues(typeof(EffectOperator)))
                    {
                        e.AddEffect("gold", op, WorldValue.FromInt(2));
                    }
                }),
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

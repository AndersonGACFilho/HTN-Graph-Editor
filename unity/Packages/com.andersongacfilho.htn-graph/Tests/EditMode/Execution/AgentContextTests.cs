namespace HtnGraph.Tests.Execution
{
    using System;
    using HtnGraph.Execution;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of service lookup in the agent context.</summary>
    public class AgentContextTests
    {
        /// <summary>An explicitly registered service is returned.</summary>
        [Test]
        public void Get_ExplicitService_ReturnsIt()
        {
            var service = new Navigator();
            var context = Context(null);
            context.SetService(service);

            Assert.That(context.Get<Navigator>(), Is.SameAs(service));
        }

        /// <summary>Explicit registrations win over the fallback.</summary>
        [Test]
        public void Get_ExplicitAndFallback_PrefersExplicit()
        {
            var service = new Navigator();
            var context = Context(type => new Navigator());
            context.SetService(service);

            Assert.That(context.Get<Navigator>(), Is.SameAs(service));
        }

        /// <summary>The fallback resolves services not registered explicitly.</summary>
        [Test]
        public void Get_OnlyFallback_ReturnsFallbackResult()
        {
            var service = new Navigator();
            var context = Context(type => service);

            Assert.That(context.Get<Navigator>(), Is.SameAs(service));
        }

        /// <summary>A fallback result of the wrong type is rejected.</summary>
        [Test]
        public void TryGet_FallbackReturnsWrongType_ReturnsFalse()
        {
            var context = Context(type => "not a navigator");

            Assert.That(context.TryGet<Navigator>(out _), Is.False);
        }

        /// <summary>A missing service fails with the agent ID in the message.</summary>
        [Test]
        public void Get_Missing_ThrowsInvalidOperationException()
        {
            Assert.That(
                () => Context(null).Get<Navigator>(),
                Throws.InvalidOperationException.With.Message.EqualTo("Service Navigator is not available to agent 'guard'."));
        }

        private static AgentContext Context(Func<Type, object> fallback)
        {
            return new AgentContext("guard", new WorldState(), new Random(1), fallback);
        }

        /// <summary>Service used by the tests.</summary>
        public sealed class Navigator
        {
        }
    }
}

namespace HtnGraph.Tests.Execution
{
    using HtnGraph.Execution;
    using NUnit.Framework;

    /// <summary>Tests of per-agent action instance reuse.</summary>
    public class ActionInstancePoolTests
    {
        /// <summary>A returned instance is rented again.</summary>
        [Test]
        public void Rent_AfterReturn_ReusesInstance()
        {
            var pool = new ActionInstancePool(Registry());
            var first = pool.Rent("test.aim");
            pool.Return("test.aim", first);

            Assert.That(pool.Rent("test.aim"), Is.SameAs(first));
        }

        /// <summary>An empty pool creates an instance from the registry.</summary>
        [Test]
        public void Rent_EmptyPool_CreatesInstance()
        {
            var pool = new ActionInstancePool(Registry());

            Assert.That(pool.Rent("test.aim"), Is.InstanceOf<RecordingAction>());
        }

        /// <summary>Instances returned beyond the capacity are dropped.</summary>
        [Test]
        public void Return_BeyondCapacity_DropsInstance()
        {
            var pool = new ActionInstancePool(Registry(), 1);
            var kept = new RecordingAction();
            pool.Return("test.aim", kept);
            pool.Return("test.aim", new RecordingAction());
            pool.Rent("test.aim");

            Assert.That(pool.Rent("test.aim"), Is.Not.SameAs(kept));
        }

        /// <summary>Each ID has its own pool.</summary>
        [Test]
        public void Rent_DifferentIds_DoNotShareInstances()
        {
            var pool = new ActionInstancePool(Registry());
            var aim = pool.Rent("test.aim");
            pool.Return("test.aim", aim);

            Assert.That(pool.Rent("test.fire"), Is.Not.SameAs(aim));
        }

        private static ActionRegistry Registry()
        {
            var registry = new ActionRegistry();
            registry.Register("test.aim", () => new RecordingAction());
            registry.Register("test.fire", () => new RecordingAction());
            return registry;
        }
    }
}

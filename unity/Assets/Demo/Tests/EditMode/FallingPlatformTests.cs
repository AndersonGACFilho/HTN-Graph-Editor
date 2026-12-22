namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Mechanics;
    using NUnit.Framework;
    using global::Unity.AI.Navigation;

    /// <summary>Tests of the falling platform's states and links.</summary>
    public class FallingPlatformTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>Destabilizing makes the platform unstable.</summary>
        [Test]
        public void Destabilize_SetsIsStableFalse()
        {
            var platform = _objects.Add<FallingPlatform>("Platform");
            platform.Destabilize();

            Assert.That(platform.IsStable, Is.False);
        }

        /// <summary>Destabilizing disables the platform's links.</summary>
        [Test]
        public void Destabilize_DisablesLinks()
        {
            var platform = _objects.Add<FallingPlatform>("Platform");
            var link = _objects.Add<NavMeshLink>("Link");
            platform.Links.Add(link);
            platform.Destabilize();

            Assert.That(link.enabled, Is.False);
        }

        /// <summary>Restoring after a fall raises Restored.</summary>
        [Test]
        public void Restore_AfterDestabilize_RaisesRestored()
        {
            var platform = _objects.Add<FallingPlatform>("Platform");
            var restored = 0;
            platform.Restored += _ => restored++;
            platform.Destabilize();
            platform.Restore();

            Assert.That(restored, Is.EqualTo(1));
        }
    }
}

namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Mechanics;
    using NUnit.Framework;

    /// <summary>Tests of jump link usability.</summary>
    public class JumpLinkTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A link over stable platforms is usable.</summary>
        [Test]
        public void IsUsable_AllPlatformsStable_ReturnsTrue()
        {
            var link = _objects.Add<JumpLink>("Jump");
            link.AddPlatform(_objects.Add<FallingPlatform>("A"));
            link.AddPlatform(_objects.Add<FallingPlatform>("B"));

            Assert.That(link.IsUsable, Is.True);
        }

        /// <summary>A link with a falling platform is not usable.</summary>
        [Test]
        public void IsUsable_OnePlatformFalling_ReturnsFalse()
        {
            var link = _objects.Add<JumpLink>("Jump");
            var falling = _objects.Add<FallingPlatform>("A");
            link.AddPlatform(falling);
            falling.Destabilize();

            Assert.That(link.IsUsable, Is.False);
        }
    }
}

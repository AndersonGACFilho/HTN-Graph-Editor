namespace HtnGraph.Demo.Tests
{
    using System.Linq;
    using HtnGraph.Demo.Ui;
    using NUnit.Framework;

    /// <summary>Tests of the help box.</summary>
    public class DemoHelpOverlayTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>The full demo lists its debug keys.</summary>
        [Test]
        public void Controls_WithDebugKeys_ListsF7()
        {
            var help = _objects.Add<DemoHelpOverlay>("Camera");
            help.Configure("Demo", "Summary", true, null);

            Assert.That(help.Controls().Select(c => c.Key), Does.Contain("F7"));
        }

        /// <summary>Scenes without debug keys do not list them.</summary>
        [Test]
        public void Controls_WithoutDebugKeys_OmitsF1()
        {
            var help = _objects.Add<DemoHelpOverlay>("Camera");
            help.Configure("Demo", "Summary", false, null);

            Assert.That(help.Controls().Select(c => c.Key), Does.Not.Contain("F1"));
        }
    }
}

namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the island's ground area.</summary>
    public class IslandAreaTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A point over the area counts at any height.</summary>
        [Test]
        public void Contains_PointInsideHighAbove_IsTrue()
        {
            var island = Island(new Vector3(0f, 0f, 42f), new Vector2(16f, 12f));

            Assert.That(island.Contains(new Vector3(7f, 5f, 47f)), Is.True);
        }

        /// <summary>A point in front of the area does not count.</summary>
        [Test]
        public void Contains_PointBeforeTheArea_IsFalse()
        {
            var island = Island(new Vector3(0f, 0f, 42f), new Vector2(16f, 12f));

            Assert.That(island.Contains(new Vector3(0f, 0f, 35f)), Is.False);
        }

        /// <summary>A point beside the area, at the right depth, does not count.</summary>
        [Test]
        public void Contains_PointBesideTheArea_IsFalse()
        {
            var island = Island(new Vector3(0f, 0f, 42f), new Vector2(16f, 12f));

            Assert.That(island.Contains(new Vector3(18f, 0f, 42f)), Is.False);
        }

        private IslandArea Island(Vector3 center, Vector2 size)
        {
            var island = _objects.Add<IslandArea>("Island");
            island.transform.position = center;
            island.Size = size;
            return island;
        }
    }
}

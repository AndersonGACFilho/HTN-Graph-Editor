namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Mechanics;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;

    /// <summary>Tests of the enemy registry.</summary>
    public class EnemyRegistryTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A point inside the enemy's threat radius is threatened.</summary>
        [Test]
        public void IsThreatNear_InsideThreatRadius_IsTrue()
        {
            var registry = Registry(threatRadius: 3f);

            Assert.That(registry.IsThreatNear(new Vector3(2f, 0f, 0f)), Is.True);
        }

        /// <summary>The enemy's own radius decides, not a fixed distance.</summary>
        [Test]
        public void IsThreatNear_OutsideAShorterThreatRadius_IsFalse()
        {
            var registry = Registry(threatRadius: 3f);

            Assert.That(registry.IsThreatNear(new Vector3(4f, 0f, 0f)), Is.False);
        }

        private EnemyRegistry Registry(float threatRadius)
        {
            var enemy = _objects.Add<Enemy>("Enemy");
            var serialized = new SerializedObject(enemy);
            serialized.FindProperty("_threatRadius").floatValue = threatRadius;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var registry = _objects.Add<EnemyRegistry>("Enemies");
            registry.Enemies.Add(enemy);
            return registry;
        }
    }
}

namespace HtnGraph.Demo.Mechanics
{
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>Scene registry of enemies.</summary>
    public sealed class EnemyRegistry : MonoBehaviour
    {
        [SerializeField]
        private List<Enemy> _enemies = new List<Enemy>();

        /// <summary>Every enemy of the scene.</summary>
        public List<Enemy> Enemies => _enemies;

        /// <summary>Distance from <paramref name="point"/> to the nearest enemy, or +Infinity.</summary>
        /// <param name="point">The point.</param>
        /// <returns>The distance.</returns>
        public float DistanceToNearest(Vector3 point)
        {
            var nearest = float.PositiveInfinity;
            foreach (var enemy in _enemies)
            {
                if (enemy != null)
                {
                    nearest = Mathf.Min(nearest, Vector3.Distance(point, enemy.transform.position));
                }
            }

            return nearest;
        }
    }
}

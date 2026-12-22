namespace HtnGraph.Demo.World
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;

    /// <summary>Points of the level the robots flee to.</summary>
    public sealed class SafePoints : MonoBehaviour
    {
        [SerializeField]
        private List<Transform> _points = new List<Transform>();

        /// <summary>The points.</summary>
        public List<Transform> Points => _points;

        /// <summary>The safe point farthest from every enemy, by straight distance.</summary>
        /// <param name="enemies">The enemies.</param>
        /// <returns>The point, or this object's position when there is none.</returns>
        public Vector3 FarthestFromEnemies(EnemyRegistry enemies)
        {
            var best = transform.position;
            var bestDistance = float.NegativeInfinity;
            foreach (var point in _points)
            {
                if (point == null)
                {
                    continue;
                }

                var distance = enemies != null ? enemies.DistanceToNearest(point.position) : 0f;
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = point.position;
                }
            }

            return best;
        }
    }
}

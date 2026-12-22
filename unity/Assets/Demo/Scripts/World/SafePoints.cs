namespace HtnGraph.Demo.World
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Points of the level the robots flee to.</summary>
    public sealed class SafePoints : MonoBehaviour
    {
        [SerializeField]
        private List<Transform> _points = new List<Transform>();

        /// <summary>The points.</summary>
        public List<Transform> Points => _points;

        private NavMeshPath _path;

        /// <summary>
        /// The safe point farthest from every enemy, by straight distance, among the points with a complete NavMesh
        /// path from <paramref name="from"/> (a point the robot cannot walk to would make it fail and stall); when
        /// none is reachable, or <paramref name="from"/> is null, among all points.
        /// </summary>
        /// <param name="enemies">The enemies.</param>
        /// <param name="from">Where the robot stands, or null to skip the reachability check.</param>
        /// <returns>The point, or this object's position when there is none.</returns>
        public Vector3 FarthestFromEnemies(EnemyRegistry enemies, Vector3? from = null)
        {
            if (from.HasValue && TryFarthest(enemies, from, out var reachable))
            {
                return reachable;
            }

            return TryFarthest(enemies, null, out var any) ? any : transform.position;
        }

        private bool TryFarthest(EnemyRegistry enemies, Vector3? from, out Vector3 best)
        {
            best = transform.position;
            var found = false;
            var bestDistance = float.NegativeInfinity;
            foreach (var point in _points)
            {
                if (point == null || (from.HasValue && !Reachable(from.Value, point.position)))
                {
                    continue;
                }

                var distance = enemies != null ? enemies.DistanceToNearest(point.position) : 0f;
                if (distance > bestDistance)
                {
                    bestDistance = distance;
                    best = point.position;
                    found = true;
                }
            }

            return found;
        }

        private bool Reachable(Vector3 from, Vector3 to)
        {
            var path = _path ??= new NavMeshPath();
            return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }
    }
}

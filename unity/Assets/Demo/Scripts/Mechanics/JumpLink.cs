namespace HtnGraph.Demo.Mechanics
{
    using System.Collections.Generic;
    using global::Unity.AI.Navigation;
    using UnityEngine;

    /// <summary>A jump between two platforms, backed by a NavMeshLink.</summary>
    [RequireComponent(typeof(NavMeshLink))]
    public sealed class JumpLink : MonoBehaviour
    {
        [SerializeField]
        private List<FallingPlatform> _platforms = new List<FallingPlatform>();

        /// <summary>Take-off point.</summary>
        public Vector3 Start => transform.TransformPoint(Link.startPoint);

        /// <summary>Landing point.</summary>
        public Vector3 End => transform.TransformPoint(Link.endPoint);

        /// <summary>Platforms the jump lands on or departs from; the link is usable only when all are stable.</summary>
        public IReadOnlyList<FallingPlatform> Platforms => _platforms;

        /// <summary>True when every platform in Platforms is stable.</summary>
        public bool IsUsable
        {
            get
            {
                foreach (var platform in _platforms)
                {
                    if (platform != null && !platform.IsStable)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>The NavMesh link this jump owns.</summary>
        public NavMeshLink Link => GetComponent<NavMeshLink>();

        /// <summary>Adds a platform the jump depends on (used by the level builder and tests).</summary>
        /// <param name="platform">The platform.</param>
        public void AddPlatform(FallingPlatform platform)
        {
            if (platform != null && !_platforms.Contains(platform))
            {
                _platforms.Add(platform);
            }
        }
    }
}

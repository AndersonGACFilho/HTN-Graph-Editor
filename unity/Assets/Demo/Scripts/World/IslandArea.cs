namespace HtnGraph.Demo.World
{
    using UnityEngine;

    /// <summary>Ground area of the island, centred on this object; height is ignored.</summary>
    public sealed class IslandArea : MonoBehaviour
    {
        [SerializeField]
        private Vector2 _size = new Vector2(16f, 12f);

        /// <summary>Width (x) and depth (z) of the area.</summary>
        public Vector2 Size
        {
            get => _size;
            set => _size = value;
        }

        /// <summary>Whether a point lies over the island.</summary>
        /// <param name="point">The point.</param>
        /// <returns>True when its x and z fall inside the area.</returns>
        public bool Contains(Vector3 point)
        {
            var offset = point - transform.position;
            return Mathf.Abs(offset.x) <= _size.x / 2f && Mathf.Abs(offset.z) <= _size.y / 2f;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.DrawWireCube(transform.position, new Vector3(_size.x, 0.1f, _size.y));
        }
    }
}

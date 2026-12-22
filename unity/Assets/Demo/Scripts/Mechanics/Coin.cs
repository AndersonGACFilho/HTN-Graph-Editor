namespace HtnGraph.Demo.Mechanics
{
    using System;
    using UnityEngine;

    /// <summary>A collectible coin; disappears when collected and respawns with its wave.</summary>
    public sealed class Coin : MonoBehaviour
    {
        /// <summary>Distance within which a collector picks the coin up.</summary>
        public const float CollectDistance = 1.0f;

        [SerializeField]
        private float _spinDegreesPerSecond = 90f;

        /// <summary>Raised with the coin and its collector.</summary>
        public event Action<Coin, GameObject> Collected;

        /// <summary>Whether the coin can be collected now.</summary>
        public bool IsActive { get; private set; } = true;

        /// <summary>Collects the coin when active and within reach of <paramref name="collector"/>; returns whether it did.</summary>
        /// <param name="collector">The player or robot.</param>
        /// <returns>Whether the coin was collected.</returns>
        public bool TryCollect(GameObject collector)
        {
            if (!IsActive || collector == null || Vector3.Distance(collector.transform.position, transform.position) > CollectDistance)
            {
                return false;
            }

            SetActive(false);
            Collected?.Invoke(this, collector);
            return true;
        }

        /// <summary>Makes the coin collectable again; called by its CoinField.</summary>
        public void Respawn()
        {
            SetActive(true);
        }

        private void SetActive(bool active)
        {
            IsActive = active;
            foreach (var visual in GetComponentsInChildren<Renderer>())
            {
                visual.enabled = active;
            }
        }

        private void Update()
        {
            if (IsActive)
            {
                transform.Rotate(0f, _spinDegreesPerSecond * Time.deltaTime, 0f, Space.World);
            }
        }
    }
}

namespace HtnGraph.Demo
{
    using UnityEngine;

    /// <summary>A courier's links to its scene: sites, door A, and what it carries and delivered.</summary>
    public sealed class CourierServices : MonoBehaviour
    {
        [SerializeField]
        private CourierSites _sites;

        [SerializeField]
        private CourierDoor _door;

        [SerializeField]
        private GameObject _crateVisual;

        /// <summary>Named places of the scene.</summary>
        public CourierSites Sites => _sites;

        /// <summary>Door A of the scene.</summary>
        public CourierDoor Door => _door;

        /// <summary>Whether the courier carries a crate.</summary>
        public bool HasCrate { get; private set; }

        /// <summary>Crates delivered.</summary>
        public int Delivered { get; private set; }

        /// <summary>Sets the scene links; the scene builder calls it.</summary>
        /// <param name="sites">The sites.</param>
        /// <param name="door">Door A.</param>
        /// <param name="crateVisual">Object shown while carrying, or null.</param>
        public void Assign(CourierSites sites, CourierDoor door, GameObject crateVisual)
        {
            _sites = sites;
            _door = door;
            _crateVisual = crateVisual;
        }

        /// <summary>Takes the crate.</summary>
        public void PickCrate()
        {
            SetCarrying(true);
        }

        /// <summary>Drops the crate at the dropoff.</summary>
        public void DropCrate()
        {
            if (HasCrate)
            {
                Delivered++;
            }

            SetCarrying(false);
        }

        private void SetCarrying(bool carrying)
        {
            HasCrate = carrying;
            if (_crateVisual != null)
            {
                _crateVisual.SetActive(carrying);
            }
        }
    }
}

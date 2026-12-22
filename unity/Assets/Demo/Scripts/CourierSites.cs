namespace HtnGraph.Demo
{
    using UnityEngine;

    /// <summary>Named places of the courier scenes; the courier's navigation actions walk to them.</summary>
    public sealed class CourierSites : MonoBehaviour
    {
        [SerializeField]
        private Transform _crate;

        [SerializeField]
        private Transform _hazardGate;

        [SerializeField]
        private Transform _hazardExit;

        [SerializeField]
        private Transform _doorA;

        [SerializeField]
        private Transform _doorAExit;

        [SerializeField]
        private Transform _doorB;

        [SerializeField]
        private Transform _doorBExit;

        [SerializeField]
        private Transform _dropoff;

        /// <summary>Where the crate is picked up.</summary>
        public Transform Crate => _crate;

        /// <summary>Entrance of the hazard strip.</summary>
        public Transform HazardGate => _hazardGate;

        /// <summary>Far side of the hazard strip.</summary>
        public Transform HazardExit => _hazardExit;

        /// <summary>Near side of door A.</summary>
        public Transform DoorA => _doorA;

        /// <summary>Far side of door A.</summary>
        public Transform DoorAExit => _doorAExit;

        /// <summary>Near side of door B.</summary>
        public Transform DoorB => _doorB;

        /// <summary>Far side of door B.</summary>
        public Transform DoorBExit => _doorBExit;

        /// <summary>Where the crate is dropped.</summary>
        public Transform Dropoff => _dropoff;

        /// <summary>Sets every site; the scene builder calls it.</summary>
        /// <param name="sites">Crate, hazard gate, hazard exit, door A, door A exit, door B, door B exit, dropoff.</param>
        public void Assign(params Transform[] sites)
        {
            _crate = sites[0];
            _hazardGate = sites[1];
            _hazardExit = sites[2];
            _doorA = sites[3];
            _doorAExit = sites[4];
            _doorB = sites[5];
            _doorBExit = sites[6];
            _dropoff = sites[7];
        }
    }
}

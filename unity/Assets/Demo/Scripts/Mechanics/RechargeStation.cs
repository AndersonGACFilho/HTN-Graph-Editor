namespace HtnGraph.Demo.Mechanics
{
    using UnityEngine;

    /// <summary>Area where robots recharge.</summary>
    public sealed class RechargeStation : MonoBehaviour
    {
        /// <summary>Distance from the dock point within which a robot counts as docked.</summary>
        public const float DockRadius = 0.8f;

        [SerializeField]
        private Transform _dock;

        [SerializeField]
        private float _chargePerSecond = 0.2f;

        private Battery[] _batteries = new Battery[0];

        /// <summary>Where a robot stands to charge.</summary>
        public Vector3 DockPoint => _dock != null ? _dock.position : transform.position;

        /// <summary>Whether the robot is within 0.8 m of the dock point.</summary>
        /// <param name="robot">The robot.</param>
        /// <returns>Whether it is docked.</returns>
        public bool IsDocked(Transform robot)
        {
            return robot != null && Vector3.Distance(robot.position, DockPoint) <= DockRadius;
        }

        private void Start()
        {
            _batteries = FindObjectsByType<Battery>();
        }

        private void Update()
        {
            foreach (var battery in _batteries)
            {
                if (battery != null && IsDocked(battery.transform))
                {
                    battery.Charge(_chargePerSecond * Time.deltaTime);
                }
            }
        }
    }
}

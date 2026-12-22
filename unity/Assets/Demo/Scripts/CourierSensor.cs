namespace HtnGraph.Demo
{
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Unity;
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>Writes the courier's facts before each tick: battery, crate, deliveries, and zero cost counters once.</summary>
    public sealed class CourierSensor : HtnSensor
    {
        private Battery _battery;
        private CourierServices _services;
        private bool _seeded;

        /// <inheritdoc/>
        public override void Sense(WorldState blackboard)
        {
            _battery = _battery != null ? _battery : GetComponent<Battery>();
            _services = _services != null ? _services : GetComponent<CourierServices>();
            blackboard.Set(CourierFacts.Battery, _battery != null ? System.Math.Round(_battery.Level * 100.0, 1) : 100.0);
            blackboard.Set(CourierFacts.HasCrate, _services != null && _services.HasCrate);
            blackboard.Set(CourierFacts.Delivered, _services != null ? _services.Delivered : 0);
            if (!_seeded)
            {
                _seeded = true;
                blackboard.Set(CourierFacts.TimeSpent, 0);
                blackboard.Set(CourierFacts.RiskTaken, 0);
                blackboard.Set(CourierFacts.AreaCalm, true);
                blackboard.Set(CourierFacts.DoorAOpen, _services == null || _services.Door == null || _services.Door.IsOpen);
            }
        }
    }
}

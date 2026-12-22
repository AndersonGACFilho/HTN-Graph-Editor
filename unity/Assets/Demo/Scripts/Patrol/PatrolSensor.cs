namespace HtnGraph.Demo.Patrol
{
    using HtnGraph.Demo.Robots;
    using HtnGraph.Unity;
    using HtnGraph.World;

    /// <summary>Writes <see cref="RobotFacts.WaypointCount"/> (Int) into the blackboard.</summary>
    public sealed class PatrolSensor : HtnSensor
    {
        /// <inheritdoc/>
        public override void Sense(WorldState blackboard)
        {
            blackboard.Set(RobotFacts.WaypointCount, TryGetComponent<RobotServices>(out var services) ? services.Waypoints.Count : 0);
        }
    }
}

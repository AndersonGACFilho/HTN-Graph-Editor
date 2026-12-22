namespace HtnGraph.Tests.Support
{
    using HtnGraph.Unity;
    using HtnGraph.World;

    /// <summary>Sensor that counts its calls in "sensed".</summary>
    public sealed class TestSensor : HtnSensor
    {
        /// <inheritdoc/>
        public override void Sense(WorldState blackboard)
        {
            blackboard.Set("sensed", blackboard.TryGetValue("sensed", out var count) ? count.AsInt() + 1 : 1);
        }
    }
}

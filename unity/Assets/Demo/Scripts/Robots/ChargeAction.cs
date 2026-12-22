namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Execution;

    /// <summary>Charges at the station until the battery is full.</summary>
    [HtnAction(RobotActionIds.Charge)]
    public sealed class ChargeAction : HtnAction
    {
        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            if (!context.TryGet<RobotServices>(out var services) || services.Station == null || !context.TryGet<Battery>(out var battery)
                || !services.Station.IsDocked(services.transform))
            {
                return TaskStatus.Failure;
            }

            return battery.IsFull ? TaskStatus.Success : TaskStatus.Running;
        }
    }
}

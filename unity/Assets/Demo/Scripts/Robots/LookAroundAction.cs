namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Turns in place for three seconds.</summary>
    [HtnAction(RobotActionIds.LookAround)]
    public sealed class LookAroundAction : TimedAction
    {
        /// <summary>Duration of the search.</summary>
        public const float Seconds = 3f;

        /// <summary>Turn speed while searching.</summary>
        public const float DegreesPerSecond = 120f;

        /// <summary>Creates the action.</summary>
        public LookAroundAction()
            : base(Seconds)
        {
        }

        /// <inheritdoc/>
        protected override void Step(AgentContext context, float progress)
        {
            if (context.TryGet<Transform>(out var body))
            {
                body.Rotate(0f, DegreesPerSecond * (float)context.DeltaTime, 0f);
            }
        }
    }
}

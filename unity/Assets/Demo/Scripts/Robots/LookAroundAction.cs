namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Turns in place for three seconds.</summary>
    [HtnAction("demo.look_around")]
    public sealed class LookAroundAction : TimedAction
    {
        /// <summary>Creates the action.</summary>
        public LookAroundAction()
            : base(3f)
        {
        }

        /// <inheritdoc/>
        protected override void Step(AgentContext context, float progress)
        {
            if (context.TryGet<Transform>(out var body))
            {
                body.Rotate(0f, 120f * (float)context.DeltaTime, 0f);
            }
        }
    }
}

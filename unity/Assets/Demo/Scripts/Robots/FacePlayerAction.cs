namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Stops and turns toward the player for half a second.</summary>
    [HtnAction("demo.face_player")]
    public sealed class FacePlayerAction : TimedAction
    {
        /// <summary>Creates the action.</summary>
        public FacePlayerAction()
            : base(0.5f)
        {
        }

        /// <inheritdoc/>
        protected override void Begin(AgentContext context)
        {
            if (context.TryGet<IRobotNavigator>(out var navigator))
            {
                navigator.ResetPath();
            }
        }

        /// <inheritdoc/>
        protected override void Step(AgentContext context, float progress)
        {
            if (context.TryGet<RobotServices>(out var services) && services.Player != null && context.TryGet<Transform>(out var body))
            {
                RobotTurning.Face(body, services.Player.position, (float)context.DeltaTime);
            }
        }
    }
}

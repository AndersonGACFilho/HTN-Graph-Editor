namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Stops and turns toward the player for half a second.</summary>
    [HtnAction(RobotActionIds.FacePlayer)]
    public sealed class FacePlayerAction : TimedAction
    {
        /// <summary>Duration of the turn.</summary>
        public const float Seconds = 0.5f;

        /// <summary>Creates the action.</summary>
        public FacePlayerAction()
            : base(Seconds)
        {
        }

        /// <inheritdoc/>
        protected override void Begin(AgentContext context)
        {
            if (context.TryGet<IRobotNavigator>(out var navigator))
            {
                navigator.ResetPath();
            }

            // Greeting the player ends any robot greeting an interrupted plan left open, so the wave counts for the player.
            if (context.TryGet<RobotSocial>(out var social))
            {
                social.CancelGreeting();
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

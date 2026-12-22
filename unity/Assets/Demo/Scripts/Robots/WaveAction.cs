namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Waves (the jump clip) for one second, facing the partner or the player, and records the greeting.</summary>
    [HtnAction(RobotActionIds.Wave)]
    public sealed class WaveAction : TimedAction
    {
        /// <summary>Duration of the wave.</summary>
        public const float Seconds = 1f;

        /// <summary>Creates the action.</summary>
        public WaveAction()
            : base(Seconds)
        {
        }

        /// <inheritdoc/>
        protected override void Begin(AgentContext context)
        {
            if (context.TryGet<RobotAnimationDriver>(out var animation))
            {
                animation.Wave(Seconds);
            }

            if (context.TryGet<IRobotNavigator>(out var navigator))
            {
                navigator.ResetPath();
            }

            if (context.TryGet<RobotSocial>(out var social) && social.Partner == null)
            {
                social.GreetedPlayer(Time.time);
            }
        }

        /// <inheritdoc/>
        protected override void Step(AgentContext context, float progress)
        {
            if (!context.TryGet<Transform>(out var body) || !context.TryGet<RobotSocial>(out var social))
            {
                return;
            }

            if (social.Partner != null)
            {
                RobotTurning.Face(body, social.Partner.transform.position, (float)context.DeltaTime);
            }
            else if (context.TryGet<RobotServices>(out var services) && services.Player != null)
            {
                RobotTurning.Face(body, services.Player.position, (float)context.DeltaTime);
            }
        }
    }
}

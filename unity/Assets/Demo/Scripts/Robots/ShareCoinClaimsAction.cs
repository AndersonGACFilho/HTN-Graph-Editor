namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Ends a greeting by exchanging coin claims with the partner, so each avoids the coin the other walks to.</summary>
    [HtnAction(RobotActionIds.ShareCoinClaims)]
    public sealed class ShareCoinClaimsAction : HtnAction
    {
        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            if (!context.TryGet<RobotSocial>(out var social) || social.Partner == null)
            {
                return TaskStatus.Failure;
            }

            social.FinishGreeting(Time.time);
            return TaskStatus.Success;
        }

        /// <inheritdoc/>
        public override void OnAbort(AgentContext context)
        {
            if (context.TryGet<RobotSocial>(out var social))
            {
                social.FinishGreeting(Time.time);
            }
        }
    }
}

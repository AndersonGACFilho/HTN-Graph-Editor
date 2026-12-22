namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Execution;
    using UnityEngine;

    /// <summary>Picks the nearest coin within reach.</summary>
    [HtnAction(RobotActionIds.PickCoin)]
    public sealed class PickCoinAction : HtnAction
    {
        /// <inheritdoc/>
        public override TaskStatus Tick(AgentContext context)
        {
            if (!context.TryGet<RobotServices>(out var services) || services.Coins == null)
            {
                return TaskStatus.Failure;
            }

            foreach (var coin in services.Coins.Coins)
            {
                if (coin != null && coin.TryCollect(services.gameObject))
                {
                    if (context.TryGet<RobotSocial>(out var social))
                    {
                        social.Claim = null;
                    }

                    services.Coins.Release(services.gameObject);

                    return TaskStatus.Success;
                }
            }

            return TaskStatus.Failure;
        }
    }
}

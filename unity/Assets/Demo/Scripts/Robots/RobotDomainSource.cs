namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.Execution;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>
    /// Domain of the demo robots. Robots A plan the root <c>live</c>, which re-chooses by method priority after
    /// every coin; robots B get <c>collect_coins</c> (recursive), <c>recharge</c> or <c>patrol</c> from a Behavior Tree.
    /// </summary>
    [CreateAssetMenu(menuName = "HTN Demo/Robot Domain")]
    public sealed class RobotDomainSource : DomainSource
    {
        [SerializeField]
        private float _arriveDistance = NavigateAction.DefaultArriveDistance;

        [SerializeField]
        private float _dockArriveDistance = 0.5f;

        [SerializeField]
        private float _greetArriveDistance = 1.6f;

        [SerializeField]
        private float _alarmArriveDistance = 2.5f;

        [SerializeField]
        private float _stuckSeconds = NavigateAction.DefaultStuckSeconds;

        /// <inheritdoc/>
        public override void RegisterActions(ActionRegistry registry)
        {
            base.RegisterActions(registry);
            Register(registry, RobotActionIds.WalkToCoin, RobotTargets.ClaimedCoin, _arriveDistance);
            Register(registry, RobotActionIds.WalkToPlatforms, RobotTargets.PlatformRouteStart, _arriveDistance);
            Register(registry, RobotActionIds.WalkToBridge, RobotTargets.BridgeStart, _arriveDistance);
            Register(registry, RobotActionIds.CrossBridge, RobotTargets.BridgeEnd, _arriveDistance);
            Register(registry, RobotActionIds.FleeFromEnemy, RobotTargets.SafePoint, _arriveDistance);
            Register(registry, RobotActionIds.GoToAlarmPoint, RobotTargets.AlarmPoint, _alarmArriveDistance);
            Register(registry, RobotActionIds.GoToStation, RobotTargets.StationDock, _dockArriveDistance);
            Register(registry, RobotActionIds.WalkToRobot, RobotTargets.Partner, _greetArriveDistance, RobotTargets.StartGreeting);
            Register(registry, RobotActionIds.GoToNextWaypoint, RobotTargets.CurrentWaypoint, _arriveDistance, RobotTargets.AdvanceWaypoint);
            if (!registry.Contains(RobotActionIds.JumpToPlatform))
            {
                registry.Register(RobotActionIds.JumpToPlatform, () => new JumpAction(0));
                registry.Register(RobotActionIds.JumpToIsland, () => new JumpAction(1));
            }
        }

        /// <inheritdoc/>
        protected override Domain BuildDomain()
        {
            var enemyNear = Is("Enemy near", RobotFacts.EnemyNear, true);
            var enemyFar = Is("Enemy far", RobotFacts.EnemyNear, false);
            var alarm = Is("Alarm to check", RobotFacts.AlarmToCheck, true);
            var calm = Is("No alarm to check", RobotFacts.AlarmToCheck, false);
            var coinsLeft = Constraint.Named("Coins left", c => c.Greater(RobotFacts.CoinsRemaining, 0));
            var noCoins = Constraint.Named("No coins", c => c.Is(RobotFacts.CoinsRemaining, 0));
            var onIsland = Is("Coin on island", RobotFacts.TargetCoinOnIsland, true);
            var onGround = Is("Coin on ground", RobotFacts.TargetCoinOnIsland, false);
            var stable = Is("Platforms stable", RobotFacts.PlatformsStable, true);
            var full = Is("Battery full", RobotFacts.BatteryFull, true);
            var notFull = Is("Battery not full", RobotFacts.BatteryFull, false);

            var builder = CreateBuilder("demo_robot");
            var live = builder.Compound(RobotTaskIds.Live);
            live.Method("flee").Condition(enemyNear)
                .Action("flee_from_enemy").Do(RobotActionIds.FleeFromEnemy).Effect("Fled", EffectType.PlanOnly, e => e.Set(RobotFacts.EnemyNear, false)).End();
            live.Method("investigate").Condition(alarm)
                .Action("go_to_alarm_point").Do(RobotActionIds.GoToAlarmPoint).Condition(alarm).End()
                .Action("look_around").Do(RobotActionIds.LookAround).End();
            live.Method("recharge").Condition(Is("Battery low", RobotFacts.BatteryLow, true)).Call(RobotTaskIds.Recharge);
            live.Method("greet_player").Condition(Is("Player near", RobotFacts.PlayerNear, true))
                .Action("face_player").Do(RobotActionIds.FacePlayer).End()
                .Action("wave").Do(RobotActionIds.Wave).End();
            live.Method("greet_robot").Condition(Is("Robot near", RobotFacts.RobotNear, true))
                .Action("walk_to_robot").Do(RobotActionIds.WalkToRobot).End()
                .UsePrimitive("wave")
                .Action("share_coin_claims").Do(RobotActionIds.ShareCoinClaims).End();
            live.Method("collect_one").Condition(coinsLeft).Call(RobotTaskIds.GoToCoin).UsePrimitive("pick_coin");
            live.Method("patrol").Call(RobotTaskIds.Patrol);

            var collect = builder.Compound(RobotTaskIds.CollectCoins);
            collect.Method("investigate_alarm").Condition(alarm).UsePrimitive("go_to_alarm_point").UsePrimitive("look_around");
            collect.Method("evade").Condition(enemyNear).UsePrimitive("flee_from_enemy").Call(RobotTaskIds.CollectCoins);
            collect.Method("next").Condition(coinsLeft).Invariant(enemyFar).Invariant(calm)
                .Call(RobotTaskIds.GoToCoin)
                .Action("pick_coin").Do(RobotActionIds.PickCoin).Condition(coinsLeft)
                .Effect("Coin picked", EffectType.PlanOnly, e => e.Subtract(RobotFacts.CoinsRemaining, 1)).End()
                .Call(RobotTaskIds.CollectCoins);
            collect.Method("done").Condition(noCoins);

            var goToCoin = builder.Compound(RobotTaskIds.GoToCoin);
            goToCoin.Method("walk").Condition(onGround).Action("walk_to_coin").Do(RobotActionIds.WalkToCoin).Condition(coinsLeft).End();
            goToCoin.Method("platforms").Condition(onIsland).Invariant(stable)
                .Action("walk_to_platforms").Do(RobotActionIds.WalkToPlatforms).End()
                .Action("jump_to_platform").Do(RobotActionIds.JumpToPlatform).Condition(stable).End()
                .Action("jump_to_island").Do(RobotActionIds.JumpToIsland).Condition(stable).End()
                .UsePrimitive("walk_to_coin");
            goToCoin.Method("bridge").Condition(onIsland)
                .Action("walk_to_bridge").Do(RobotActionIds.WalkToBridge).End()
                .Action("cross_bridge").Do(RobotActionIds.CrossBridge).End()
                .UsePrimitive("walk_to_coin");

            var recharge = builder.Compound(RobotTaskIds.Recharge);
            recharge.Method("done").Condition(full);
            recharge.Method("go_charge").Condition(notFull)
                .Action("go_to_station").Do(RobotActionIds.GoToStation).Effect("Docked", EffectType.PlanOnly, e => e.Set(RobotFacts.Docked, true)).End()
                .Action("charge").Do(RobotActionIds.Charge).Condition(Is("Docked", RobotFacts.Docked, true))
                .Effect("Charged", EffectType.PlanOnly, e => e.Set(RobotFacts.BatteryFull, true).Set(RobotFacts.BatteryLow, false)).End();

            builder.Compound(RobotTaskIds.Patrol).Method("next_waypoint")
                .Condition(Constraint.Named("Has waypoints", c => c.Greater(RobotFacts.WaypointCount, 0)))
                .Action("go_to_next_waypoint").Do(RobotActionIds.GoToNextWaypoint).End();
            return builder.Build();
        }

        private static Constraint Is(string name, string key, bool value)
        {
            return Constraint.Named(name, c => c.Is(key, value));
        }

        private void Register(
            ActionRegistry registry, string id, System.Func<AgentContext, Vector3?> target, float arriveDistance, System.Action<AgentContext> onStart = null)
        {
            if (!registry.Contains(id))
            {
                var stuckSeconds = _stuckSeconds;
                registry.Register(id, () => new NavigateAction(target, arriveDistance, stuckSeconds, onStart));
            }
        }
    }
}

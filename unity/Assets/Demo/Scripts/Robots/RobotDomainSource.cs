namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Conditions;
    using HtnGraph.Demo.Patrol;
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
        /// <inheritdoc/>
        public override void RegisterActions(ActionRegistry registry)
        {
            base.RegisterActions(registry);
            Register(registry, "demo.walk_to_coin", RobotTargets.ClaimedCoin);
            Register(registry, "demo.walk_to_platforms", RobotTargets.PlatformRouteStart);
            Register(registry, "demo.walk_to_bridge", RobotTargets.BridgeStart);
            Register(registry, "demo.cross_bridge", RobotTargets.BridgeEnd);
            Register(registry, "demo.flee_from_enemy", RobotTargets.SafePoint);
            Register(registry, "demo.go_to_alarm_point", RobotTargets.AlarmPoint);
            Register(registry, "demo.go_to_station", RobotTargets.StationDock, arrive: 0.5f);
            Register(registry, "demo.walk_to_robot", RobotTargets.Partner, arrive: 1.6f, onStart: RobotTargets.StartGreeting);
            Register(registry, PatrolDomainSource.GoToNextWaypointId, RobotTargets.CurrentWaypoint, onStart: RobotTargets.AdvanceWaypoint);
            if (!registry.Contains("demo.jump_to_platform"))
            {
                registry.Register("demo.jump_to_platform", () => new JumpAction(0));
                registry.Register("demo.jump_to_island", () => new JumpAction(1));
            }
        }

        /// <inheritdoc/>
        protected override Domain BuildDomain()
        {
            var enemyNear = Is("Enemy near", "enemy_near", true);
            var enemyFar = Is("Enemy far", "enemy_near", false);
            var alarm = Is("Alarm raised", "alarm_raised", true);
            var calm = Is("No alarm", "alarm_raised", false);
            var coinsLeft = Constraint.Named("Coins left", c => c.Greater("coins_remaining", 0));
            var noCoins = Constraint.Named("No coins", c => c.Is("coins_remaining", 0));
            var onIsland = Is("Coin on island", "target_coin_on_island", true);
            var onGround = Is("Coin on ground", "target_coin_on_island", false);
            var stable = Is("Platforms stable", "platforms_stable", true);
            var full = Is("Battery full", "battery_full", true);
            var notFull = Is("Battery not full", "battery_full", false);

            var builder = CreateBuilder("demo_robot");
            var live = builder.Compound("live");
            live.Method("flee").Condition(enemyNear)
                .Action("flee_from_enemy").Do("demo.flee_from_enemy").Effect("Fled", EffectType.PlanOnly, e => e.Set("enemy_near", false)).End();
            live.Method("investigate").Condition(alarm)
                .Action("go_to_alarm_point").Do("demo.go_to_alarm_point").Condition(alarm).End()
                .Action("look_around").Do("demo.look_around").End();
            live.Method("recharge").Condition(Is("Battery low", "battery_low", true)).Call("recharge");
            live.Method("greet_player").Condition(Is("Player near", "player_near", true))
                .Action("face_player").Do("demo.face_player").End()
                .Action("wave").Do("demo.wave").End();
            live.Method("greet_robot").Condition(Is("Robot near", "robot_near", true))
                .Action("walk_to_robot").Do("demo.walk_to_robot").End()
                .UsePrimitive("wave")
                .Action("share_coin_claims").Do("demo.share_coin_claims").End();
            live.Method("collect_one").Condition(coinsLeft).Call("go_to_coin").UsePrimitive("pick_coin");
            live.Method("patrol").Call("patrol");

            var collect = builder.Compound("collect_coins");
            collect.Method("investigate_alarm").Condition(alarm).UsePrimitive("go_to_alarm_point").UsePrimitive("look_around");
            collect.Method("evade").Condition(enemyNear).UsePrimitive("flee_from_enemy").Call("collect_coins");
            collect.Method("next").Condition(coinsLeft).Invariant(enemyFar).Invariant(calm)
                .Call("go_to_coin")
                .Action("pick_coin").Do("demo.pick_coin").Condition(coinsLeft).Effect("Coin picked", EffectType.PlanOnly, e => e.Subtract("coins_remaining", 1)).End()
                .Call("collect_coins");
            collect.Method("done").Condition(noCoins);

            var goToCoin = builder.Compound("go_to_coin");
            goToCoin.Method("walk").Condition(onGround).Action("walk_to_coin").Do("demo.walk_to_coin").Condition(coinsLeft).End();
            goToCoin.Method("platforms").Condition(onIsland).Invariant(stable)
                .Action("walk_to_platforms").Do("demo.walk_to_platforms").End()
                .Action("jump_to_platform").Do("demo.jump_to_platform").Condition(stable).End()
                .Action("jump_to_island").Do("demo.jump_to_island").Condition(stable).End()
                .UsePrimitive("walk_to_coin");
            goToCoin.Method("bridge").Condition(onIsland)
                .Action("walk_to_bridge").Do("demo.walk_to_bridge").End()
                .Action("cross_bridge").Do("demo.cross_bridge").End()
                .UsePrimitive("walk_to_coin");

            var recharge = builder.Compound("recharge");
            recharge.Method("done").Condition(full);
            recharge.Method("go_charge").Condition(notFull)
                .Action("go_to_station").Do("demo.go_to_station").Effect("Docked", EffectType.PlanOnly, e => e.Set("docked", true)).End()
                .Action("charge").Do("demo.charge").Condition(Is("Docked", "docked", true))
                .Effect("Charged", EffectType.PlanOnly, e => e.Set("battery_full", true).Set("battery_low", false)).End();

            builder.Compound("patrol").Method("next_waypoint").Condition(Constraint.Named("Has waypoints", c => c.Greater("waypoint_count", 0)))
                .Action("go_to_next_waypoint").Do(PatrolDomainSource.GoToNextWaypointId).End();
            return builder.Build();
        }

        private static Constraint Is(string name, string key, bool value)
        {
            return Constraint.Named(name, c => c.Is(key, value));
        }

        private static void Register(
            ActionRegistry registry, string id, System.Func<AgentContext, Vector3?> target, float arrive = 0.6f, System.Action<AgentContext> onStart = null)
        {
            if (!registry.Contains(id))
            {
                registry.Register(id, () => new NavigateAction(target, arrive, 2f, onStart));
            }
        }
    }
}

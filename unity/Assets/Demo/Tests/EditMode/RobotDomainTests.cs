namespace HtnGraph.Demo.Tests
{
    using System.Linq;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Planning;
    using HtnGraph.World;
    using NUnit.Framework;
    using UnityEngine;

    /// <summary>Tests of the robot domain: #29 scenarios on blackboards built in code, plus the live compound.</summary>
    public class RobotDomainTests
    {
        private RobotDomainSource _source;

        /// <summary>Creates the domain source.</summary>
        [SetUp]
        public void SetUp()
        {
            _source = ScriptableObject.CreateInstance<RobotDomainSource>();
        }

        /// <summary>Destroys the domain source.</summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_source);
        }

        /// <summary>Rule 7: three ground coins give three walk and pick pairs.</summary>
        [Test]
        public void Plan_ThreeGroundCoins_PlansThreeWalkPickPairs()
        {
            Assert.That(Ids(Plan("collect_coins", State(coins: 3))), Is.EqualTo(Enumerable.Repeat(new[] { "walk_to_coin", "pick_coin" }, 3).SelectMany(x => x)));
        }

        /// <summary>Rule 7: the recursion nests collect_coins.next to depth n - 1.</summary>
        [Test]
        public void Plan_ThreeGroundCoins_NestsNextToDepthTwo()
        {
            Assert.That(Plan("collect_coins", State(coins: 3)).Decompositions.Where(d => d.Method.Id == "collect_coins.next").Max(d => d.Depth), Is.EqualTo(2));
        }

        /// <summary>Without coins the plan is empty.</summary>
        [Test]
        public void Plan_NoCoins_HasNoPlan()
        {
            Assert.That(Plan("collect_coins", State(coins: 0)).HasPlan, Is.False);
        }

        /// <summary>An enemy nearby starts the plan with fleeing.</summary>
        [Test]
        public void Plan_EnemyNear_StartsWithFleeFromEnemy()
        {
            var state = State(coins: 2);
            state.Set("enemy_near", true);

            Assert.That(Ids(Plan("collect_coins", state)).First(), Is.EqualTo("flee_from_enemy"));
        }

        /// <summary>An alarm to check is investigated first.</summary>
        [Test]
        public void Plan_AlarmRaised_InvestigatesAlarm()
        {
            var state = State(coins: 2);
            state.Set(RobotFacts.AlarmToCheck, true);

            Assert.That(Ids(Plan("collect_coins", state)), Is.EqualTo(new[] { "go_to_alarm_point", "look_around" }));
        }

        /// <summary>An island coin with stable platforms takes the platform route.</summary>
        [Test]
        public void Plan_IslandCoinPlatformsStable_UsesPlatformRoute()
        {
            var state = State(coins: 1);
            state.Set("target_coin_on_island", true);

            Assert.That(Ids(Plan("collect_coins", state)).Take(3), Is.EqualTo(new[] { "walk_to_platforms", "jump_to_platform", "jump_to_island" }));
        }

        /// <summary>An island coin with falling platforms takes the bridge.</summary>
        [Test]
        public void Plan_IslandCoinPlatformsFalling_UsesBridge()
        {
            var state = State(coins: 1);
            state.Set("target_coin_on_island", true);
            state.Set("platforms_stable", false);

            Assert.That(Ids(Plan("collect_coins", state)).First(), Is.EqualTo("walk_to_bridge"));
        }

        /// <summary>A battery that is not full goes to the station and charges.</summary>
        [Test]
        public void Plan_BatteryNotFull_GoesToStationAndCharges()
        {
            var state = State(coins: 0);
            state.Set("battery_full", false);

            Assert.That(Ids(Plan("recharge", state)), Is.EqualTo(new[] { "go_to_station", "charge" }));
        }

        /// <summary>A full battery needs nothing.</summary>
        [Test]
        public void Plan_BatteryFull_HasNoPlan()
        {
            Assert.That(Plan("recharge", State(coins: 0)).HasPlan, Is.False);
        }

        /// <summary>Scenario 2: an enemy approaching an opened coin plan unjustifies collect_coins.next.</summary>
        [Test]
        public void Validate_EnemyBecomesNear_ReportsUnjustifiedCollectNext()
        {
            Assert.That(ViolatedMethod(State(coins: 2), "enemy_near", true), Is.EqualTo("collect_coins.next"));
        }

        /// <summary>Scenario 3: a platform falling on an opened platform route unjustifies go_to_coin.platforms.</summary>
        [Test]
        public void Validate_PlatformFallsOnOpenedRoute_ReportsUnjustifiedPlatforms()
        {
            var state = State(coins: 1);
            state.Set("target_coin_on_island", true);

            Assert.That(ViolatedMethod(state, "platforms_stable", false), Is.EqualTo("go_to_coin.platforms"));
        }

        /// <summary>Scenario 5: an alarm to check on an opened plan unjustifies collect_coins.next.</summary>
        [Test]
        public void Validate_AlarmRaisedOnOpenedPlan_ReportsUnjustifiedCollectNext()
        {
            Assert.That(ViolatedMethod(State(coins: 2), RobotFacts.AlarmToCheck, true), Is.EqualTo("collect_coins.next"));
        }

        /// <summary>Live: an enemy nearby comes before everything else.</summary>
        [Test]
        public void Plan_LiveEnemyNear_Flees()
        {
            var state = State(coins: 3);
            state.Set("enemy_near", true);
            state.Set("robot_near", true);

            Assert.That(Ids(Plan("live", state)), Is.EqualTo(new[] { "flee_from_enemy" }));
        }

        /// <summary>Live: the player nearby is greeted.</summary>
        [Test]
        public void Plan_LivePlayerNear_GreetsPlayer()
        {
            var state = State(coins: 3);
            state.Set("player_near", true);

            Assert.That(Ids(Plan("live", state)), Is.EqualTo(new[] { "face_player", "wave" }));
        }

        /// <summary>Live: another robot nearby is greeted and claims are shared.</summary>
        [Test]
        public void Plan_LiveRobotNear_GreetsAndSharesClaims()
        {
            var state = State(coins: 3);
            state.Set("robot_near", true);

            Assert.That(Ids(Plan("live", state)), Is.EqualTo(new[] { "walk_to_robot", "wave", "share_coin_claims" }));
        }

        /// <summary>Live: with coins and nothing else to do, the robot collects one coin, then re-chooses.</summary>
        [Test]
        public void Plan_LiveCoinsLeft_CollectsOneCoin()
        {
            Assert.That(Ids(Plan("live", State(coins: 3))), Is.EqualTo(new[] { "walk_to_coin", "pick_coin" }));
        }

        /// <summary>Live: a low battery goes to recharge before coins.</summary>
        [Test]
        public void Plan_LiveBatteryLow_Recharges()
        {
            var state = State(coins: 3);
            state.Set("battery_low", true);
            state.Set("battery_full", false);

            Assert.That(Ids(Plan("live", state)), Is.EqualTo(new[] { "go_to_station", "charge" }));
        }

        private static WorldState State(int coins)
        {
            var state = new WorldState();
            state.Set("coins_remaining", coins);
            state.Set("target_coin_on_island", false);
            state.Set("platforms_stable", true);
            state.Set("enemy_near", false);
            state.Set("battery_low", false);
            state.Set("battery_full", true);
            state.Set("docked", false);
            state.Set("waypoint_count", 6);
            state.Set(RobotFacts.AlarmToCheck, false);
            state.Set("player_near", false);
            state.Set("robot_near", false);
            return state;
        }

        private static string[] Ids(PlanningResult result)
        {
            return result.Tasks.Select(t => t.Id).ToArray();
        }

        private PlanningResult Plan(string root, WorldState state)
        {
            return new Planner(_source.Domain, new DepthFirstStrategy()).Plan(new ITask[] { _source.FindCompoundTask(root) }, state);
        }

        private string ViolatedMethod(WorldState state, string key, bool value)
        {
            var plan = ExecutablePlan.FromResult(Plan("collect_coins", state)).StartCurrent();
            state.Set(key, value);
            return new PlanValidator().Validate(plan, state).Violation?.Method?.Id;
        }
    }
}

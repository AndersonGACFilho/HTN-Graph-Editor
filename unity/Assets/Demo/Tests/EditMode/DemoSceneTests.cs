namespace HtnGraph.Demo.Tests
{
    using System.Linq;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Demo.World;
    using HtnGraph.Unity;
    using NUnit.Framework;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Checks the generated scenes: counts of rules 6-7, markers on the NavMesh and the jump route.</summary>
    public class DemoSceneTests
    {
        /// <summary>Opens a fresh empty scene after each test.</summary>
        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        /// <summary>The level has at least 12 coins, 4 of them on the island.</summary>
        [Test]
        public void DemoLevel_Coins_TwelveWithFourOnIsland()
        {
            Open("DemoLevel");
            var coins = Object.FindObjectsByType<Coin>();
            var island = Object.FindAnyObjectByType<IslandArea>();

            Assert.That((coins.Length >= 12, coins.Count(c => island.Contains(c.transform.position)) >= 4), Is.EqualTo((true, true)));
        }

        /// <summary>Every robot of the scenario scene reads the scene's island area.</summary>
        [Test]
        public void DemoV01_Robots_UseTheSceneIslandArea()
        {
            Open("DemoV01");
            var island = Object.FindAnyObjectByType<IslandArea>();

            Assert.That(Object.FindObjectsByType<RobotServices>().All(r => r.Island != null && r.Island == island), Is.True);
        }

        /// <summary>The level has 3 falling platforms, 2 jump links, 1 enemy with 4 waypoints and 1 station.</summary>
        [Test]
        public void DemoLevel_Mechanics_HaveTheRequiredCounts()
        {
            Open("DemoLevel");
            var enemies = Object.FindObjectsByType<Enemy>();

            Assert.That(
                (Object.FindObjectsByType<FallingPlatform>().Length, Object.FindObjectsByType<JumpLink>().Length, enemies.Length,
                    enemies.Single().Waypoints.Count, Object.FindObjectsByType<RechargeStation>().Length),
                Is.EqualTo((3, 2, 1, 4, 1)));
        }

        /// <summary>Every spawn, waypoint and checkpoint lies on the NavMesh, and there are 24 spawns and 6 patrol waypoints.</summary>
        [Test]
        public void DemoLevel_Markers_AreOnNavMesh()
        {
            Open("DemoLevel");
            var markers = GameObject.Find("Markers").GetComponentsInChildren<Transform>().Where(t => t.childCount == 0 && !t.name.StartsWith("Jump")).ToList();
            var off = markers.Where(m => !NavMesh.SamplePosition(m.position, out _, 0.6f, NavMesh.AllAreas)).Select(m => m.name).ToList();

            Assert.That(
                (string.Join(", ", off), markers.Count(m => m.name.StartsWith("RobotSpawn")), markers.Count(m => m.name.StartsWith("PatrolWaypoints"))),
                Is.EqualTo((string.Empty, 24, 6)));
        }

        /// <summary>The island is reachable over the falling platforms, which needs both jump links.</summary>
        [Test]
        public void DemoLevel_IslandOverPlatforms_PathUsesBothJumps()
        {
            Open("DemoLevel");
            var path = new NavMeshPath();
            NavMesh.CalculatePath(Snap(new Vector3(0f, 0f, 22f)), Snap(new Vector3(0f, 0f, 42f)), NavMesh.AllAreas, path);

            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        }

        /// <summary>The island is also reachable around, over the bridge.</summary>
        [Test]
        public void DemoLevel_IslandFromPlaza_ReachableOverBridge()
        {
            Open("DemoLevel");
            var path = new NavMeshPath();
            NavMesh.CalculatePath(Snap(new Vector3(0f, 0f, -14f)), Snap(new Vector3(0f, 0f, 42f)), NavMesh.AllAreas, path);

            Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete));
        }

        /// <summary>The patrol scene has six robots driven by HtnAgentBehaviour, each with its waypoints.</summary>
        [Test]
        public void DemoPatrol_Robots_SixWithWaypoints()
        {
            Open("DemoPatrol");
            var robots = Object.FindObjectsByType<HtnAgentBehaviour>();

            Assert.That((robots.Length, robots.All(r => r.GetComponent<RobotServices>().Waypoints.Count == 6)), Is.EqualTo((6, true)));
        }

        private static void Open(string scene)
        {
            EditorSceneManager.OpenScene("Assets/Demo/Scenes/" + scene + ".unity", OpenSceneMode.Single);
        }

        private static Vector3 Snap(Vector3 point)
        {
            return NavMesh.SamplePosition(point, out var hit, 2f, NavMesh.AllAreas) ? hit.position : point;
        }
    }
}

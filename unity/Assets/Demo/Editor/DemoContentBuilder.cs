namespace HtnGraph.Demo.Editor
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using global::Unity.AI.Navigation;
    using HtnGraph.Demo.BehaviorTree;
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Patrol;
    using HtnGraph.Demo.Player;
    using HtnGraph.Demo.Robots;
    using HtnGraph.Demo.Ui;
    using HtnGraph.Demo.World;
    using HtnGraph.Diagnostics;
    using HtnGraph.Unity;
    using UnityEditor;
    using UnityEditor.Animations;
    using UnityEditor.SceneManagement;
    using UnityEngine;
    using UnityEngine.AI;
    using UnityEngine.InputSystem;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Builds the demo's materials, animator, prefabs and scenes from the Kenney models, so the content
    /// is reproducible: menu HTN Demo/Rebuild Content, or -executeMethod HtnGraph.Demo.Editor.DemoContentBuilder.BuildAll.
    /// </summary>
    public static class DemoContentBuilder
    {
        private const string Root = "Assets/Demo";
        private const string Platformer = Root + "/Art/Kenney/StarterKit3DPlatformer/Models/";
        private const string Fps = Root + "/Art/Kenney/StarterKitFPS/Models/";
        private const string Arena = Root + "/Art/Kenney/StarterKitBasicScene/Models/";
        private const float Tile = 4f;
        private const float RobotHeight = 1.2f;

        // Centres of the first and last island tiles; IslandArea covers the tiles' full extent.
        private const float IslandFirstX = -6f;
        private const float IslandLastX = 6f;
        private const float IslandFirstZ = 38f;
        private const float IslandLastZ = 46f;

        /// <summary>Rebuilds every generated asset and both scenes.</summary>
        [MenuItem("HTN Demo/Rebuild Content")]
        public static void BuildAll()
        {
            foreach (var folder in new[] { "Materials", "Animation", "Prefabs", "Scenes" })
            {
                Directory.CreateDirectory(Path.Combine(Root, folder));
            }

            AssetDatabase.Refresh();
            var materials = BuildMaterials();
            var controller = BuildAnimator();
            var domain = BuildDomainAsset<PatrolDomainSource>("PatrolDomain");
            var robotDomain = BuildDomainAsset<RobotDomainSource>("RobotDomain");
            var liveMaterial = Tint(materials.Robot, "RobotLiveTeal", new Color(0.35f, 0.85f, 0.8f));
            var prefabs = new Prefabs
            {
                Robot = BuildRobot("Robot", materials.Robot, controller, domain, RobotTaskIds.Patrol, brain: false, scenario: false),
                RobotLive = BuildRobot("RobotLive", liveMaterial, controller, robotDomain, RobotTaskIds.Live, brain: false, scenario: true),
                RobotBrain = BuildRobot("RobotBrain", materials.Robot, controller, robotDomain, RobotTaskIds.CollectCoins, brain: true, scenario: true),
                Player = BuildPlayer(materials.Player),
                Coin = BuildPrefab("Coin", Platformer + "coin.glb", 0.8f, go => go.AddComponent<Coin>()),
                FallingPlatform = BuildPrefab("FallingPlatform", Platformer + "platform-falling.glb", Tile, go =>
                {
                    var model = go.transform.GetChild(0);
                    model.position += Vector3.down * Bounds(model.gameObject).max.y;
                    var box = go.AddComponent<BoxCollider>();
                    box.size = new Vector3(Tile, 0.5f, Tile);
                    box.center = new Vector3(0f, -0.25f, 0f);
                    go.AddComponent<FallingPlatform>();
                }),
                Enemy = BuildEnemy(),
                Station = BuildStation(),
            };
            BuildScene("DemoLevel", prefabs, robots: 0, coins: true, materials.Highlight, scenario: false);
            BuildScene("DemoPatrol", prefabs, robots: 6, coins: false, materials.Highlight, scenario: false);
            BuildScene("DemoV01", prefabs, robots: 12, coins: true, materials.Highlight, scenario: true);
            AssetDatabase.SaveAssets();
            Debug.Log("[HTN Demo] Content rebuilt; character clips: "
                + string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(Platformer + "character.glb").OfType<AnimationClip>().Select(c => c.name)));
        }

        private static (Material Robot, Material Player, Material Highlight) BuildMaterials()
        {
            var source = LoadModel(Platformer + "character.glb").GetComponentInChildren<Renderer>().sharedMaterial;
            return (Tint(source, "RobotGrey", new Color(0.62f, 0.64f, 0.68f)),
                Tint(source, "PlayerOrange", new Color(1f, 0.58f, 0.2f)),
                Tint(source, "RobotHighlightBlue", new Color(0.3f, 0.55f, 1f)));
        }

        private static Material Tint(Material source, string name, Color color)
        {
            var material = new Material(source) { name = name };
            foreach (var property in new[] { "baseColorFactor", "_BaseColor", "_Color" })
            {
                if (material.HasProperty(property))
                {
                    material.SetColor(property, color);
                }
            }

            return Save(material, Root + "/Materials/" + name + ".mat");
        }

        private static AnimatorController BuildAnimator()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(Platformer + "character.glb").OfType<AnimationClip>().ToDictionary(c => c.name);
            var idle = LoopedCopy(clips["idle"], "Idle", true);
            var walk = LoopedCopy(clips["walk"], "Walk", true);
            var jump = LoopedCopy(clips["jump"], "Jump", false);
            var fall = LoopedCopy(clips["static"], "Fall", true);
            var path = Root + "/Animation/Robot.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Jumping", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Falling", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle");
            idleState.motion = idle;
            var walkState = controller.CreateBlendTreeInController("Walk", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 3.5f);
            var jumpState = machine.AddState("Jump");
            jumpState.motion = jump;
            var fallState = machine.AddState("Fall");
            fallState.motion = fall;
            machine.defaultState = idleState;
            Transition(idleState, walkState, AnimatorConditionMode.Greater, "Speed", 0.1f);
            Transition(walkState, idleState, AnimatorConditionMode.Less, "Speed", 0.1f);
            AnyTransition(machine, jumpState, "Jumping");
            AnyTransition(machine, fallState, "Falling");
            Transition(jumpState, idleState, AnimatorConditionMode.IfNot, "Jumping", 0f);
            Transition(fallState, idleState, AnimatorConditionMode.IfNot, "Falling", 0f);
            return controller;
        }

        private static AnimationClip LoopedCopy(AnimationClip source, string name, bool loop)
        {
            var copy = Object.Instantiate(source);
            copy.name = name;
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            return Save(copy, Root + "/Animation/" + name + ".anim");
        }

        private static void Transition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, string parameter, float threshold)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.1f;
            transition.AddCondition(mode, threshold, parameter);
        }

        private static void AnyTransition(AnimatorStateMachine machine, AnimatorState to, string parameter)
        {
            var transition = machine.AddAnyStateTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.05f;
            transition.canTransitionToSelf = false;
            transition.AddCondition(AnimatorConditionMode.If, 0f, parameter);
        }

        private static T BuildDomainAsset<T>(string name)
            where T : DomainSource
        {
            var path = Root + "/Prefabs/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            return existing != null ? existing : Save(ScriptableObject.CreateInstance<T>(), path);
        }

        private static GameObject BuildRobot(string name, Material material, AnimatorController controller, DomainSource domain, string rootTask, bool brain, bool scenario)
        {
            var root = new GameObject(name);
            var model = Place(Platformer + "character.glb", root.transform, Vector3.zero, RobotHeight, byHeight: true);
            Paint(model, material);
            var animator = model.GetComponent<Animator>() != null ? model.GetComponent<Animator>() : model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var agent = root.AddComponent<NavMeshAgent>();
            agent.agentTypeID = 0;
            agent.speed = 3.5f;
            agent.angularSpeed = 540f;
            agent.radius = 0.3f;
            agent.height = RobotHeight;
            agent.autoTraverseOffMeshLink = false;
            var body = root.AddComponent<CapsuleCollider>();
            body.isTrigger = true;
            body.radius = 0.3f;
            body.height = RobotHeight;
            body.center = new Vector3(0f, RobotHeight / 2f, 0f);
            root.AddComponent<RobotJumper>();
            root.AddComponent<RobotNavigator>();
            root.AddComponent<FallRecovery>();
            root.AddComponent<Battery>();
            root.AddComponent<RobotServices>();
            root.AddComponent<RobotAnimationDriver>();
            root.AddComponent<PatrolCursor>();
            root.AddComponent<RobotSocial>();
            root.AddComponent<RobotDebugRecorder>();
            if (scenario)
            {
                root.AddComponent<RobotSensor>();
                root.AddComponent<PlayerSpotter>();
            }
            else
            {
                root.AddComponent<PatrolSensor>();
            }

            if (brain)
            {
                root.AddComponent<RobotBrain>();
            }

            var behaviour = root.AddComponent<HtnAgentBehaviour>();
            var serialized = new SerializedObject(behaviour);
            serialized.FindProperty("_domain").objectReferenceValue = domain;
            var roots = serialized.FindProperty("_rootTaskIds");
            roots.arraySize = 1;
            roots.GetArrayElementAtIndex(0).stringValue = rootTask;
            serialized.FindProperty("_logLevel").enumValueIndex = (int)HtnLogLevel.Warning;
            if (scenario)
            {
                serialized.FindProperty("_tickMode").enumValueIndex = (int)AgentTickMode.FixedInterval;
                serialized.FindProperty("_tickInterval").floatValue = 0.1f;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root, name);
        }

        private static GameObject BuildPlayer(Material material)
        {
            var root = new GameObject("Player");
            Paint(Place(Platformer + "character.glb", root.transform, Vector3.zero, RobotHeight, byHeight: true), material);
            var controller = root.AddComponent<CharacterController>();
            controller.height = RobotHeight;
            controller.radius = 0.3f;
            controller.center = new Vector3(0f, RobotHeight / 2f, 0f);
            var player = root.AddComponent<PlayerController>();
            var serialized = new SerializedObject(player);
            serialized.FindProperty("_controls").objectReferenceValue = AssetDatabase.LoadAssetAtPath<InputActionAsset>(Root + "/Input/DemoControls.inputactions");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root, "Player");
        }

        private static GameObject BuildEnemy()
        {
            var root = new GameObject("Enemy");
            Place(Fps + "enemy-flying.glb", root.transform, new Vector3(0f, 1.2f, 0f), 1.2f, byHeight: false);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.agentTypeID = 0;
            agent.speed = 2f;
            agent.radius = 0.3f;
            agent.height = RobotHeight;
            root.AddComponent<Enemy>();
            return SavePrefab(root, "Enemy");
        }

        private static GameObject BuildStation()
        {
            var root = new GameObject("RechargeStation");
            Place(Arena + "statue.glb", root.transform, new Vector3(0f, 0f, 1.5f), 1.6f, byHeight: false);
            var dock = new GameObject("Dock").transform;
            dock.SetParent(root.transform, false);
            var station = root.AddComponent<RechargeStation>();
            var serialized = new SerializedObject(station);
            serialized.FindProperty("_dock").objectReferenceValue = dock;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return SavePrefab(root, "RechargeStation");
        }

        private static GameObject BuildPrefab(string name, string model, float size, System.Action<GameObject> setUp)
        {
            var root = new GameObject(name);
            Place(model, root.transform, Vector3.zero, size, byHeight: false);
            setUp(root);
            return SavePrefab(root, name);
        }

        private static void BuildScene(string name, Prefabs prefabs, int robots, bool coins, Material highlight, bool scenario)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.7f);

            var world = new GameObject("World").AddComponent<HtnWorldBehaviour>();
            if (scenario)
            {
                var worldSerialized = new SerializedObject(world);
                worldSerialized.FindProperty("_maxPlansPerFrame").intValue = 2;
                worldSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            var level = new GameObject("LevelGeometry").transform;
            var markers = new GameObject("Markers").transform;
            var platforms = BuildLayout(level, prefabs);
            var surface = level.gameObject.AddComponent<NavMeshSurface>();
            surface.agentTypeID = 0;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            var navMeshPath = Root + "/Scenes/" + name + "NavMesh.asset";
            AssetDatabase.DeleteAsset(navMeshPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navMeshPath);

            var links = new[]
            {
                Jump("Jump P1-P2", new Vector3(0f, 0f, 23.4f), new Vector3(0f, 0f, 26.6f), platforms[0], platforms[1], markers),
                Jump("Jump P2-P3", new Vector3(0f, 0f, 29.4f), new Vector3(0f, 0f, 32.6f), platforms[1], platforms[2], markers),
            };
            platforms[0].Links.Add(links[0].Link);
            platforms[1].Links.Add(links[0].Link);
            platforms[1].Links.Add(links[1].Link);
            platforms[2].Links.Add(links[1].Link);

            var coinField = new GameObject("Coins").AddComponent<CoinField>();
            if (coins)
            {
                foreach (var position in CoinSpots())
                {
                    var coin = Instantiate(prefabs.Coin, coinField.transform, position + (Vector3.up * 0.8f)).GetComponent<Coin>();
                    coinField.Add(coin);
                }
            }

            var enemyWaypoints = Markers("EnemyWaypoints", markers, new Vector3(8f, 0f, 2f), new Vector3(16f, 0f, 2f), new Vector3(16f, 0f, 12f), new Vector3(8f, 0f, 12f));
            var enemies = new GameObject("Enemies").AddComponent<EnemyRegistry>();
            var enemy = Instantiate(prefabs.Enemy, enemies.transform, enemyWaypoints[0].position).GetComponent<Enemy>();
            enemy.Waypoints.AddRange(enemyWaypoints);
            enemies.Enemies.Add(enemy);
            var station = Instantiate(prefabs.Station, null, new Vector3(10f, 0f, -14f)).GetComponent<RechargeStation>();
            var patrol = Markers("PatrolWaypoints", markers, new Vector3(-14f, 0f, -10f), new Vector3(-14f, 0f, 10f), new Vector3(-2f, 0f, 16f),
                new Vector3(4f, 0f, -2f), new Vector3(14f, 0f, -8f), new Vector3(0f, 0f, -8f));
            var checkpoints = Markers("Checkpoints", markers, new Vector3(0f, 0f, -14f), new Vector3(-12f, 0f, 0f), new Vector3(0f, 0f, 42f), new Vector3(18f, 0f, 30f));
            var spawns = new List<Transform>();
            for (var i = 0; i < 24; i++)
            {
                spawns.Add(Markers("Spawn", markers, new Vector3(-7.5f + ((i % 6) * 3f), 0f, -18f + ((i / 6) * 1.5f)))[0]);
                spawns[i].name = "RobotSpawn " + (i + 1).ToString("00");
            }

            var player = Instantiate(prefabs.Player, null, scenario ? new Vector3(-17f, 0.1f, -18f) : new Vector3(0f, 0.1f, -12f));
            enemy.Player = player.transform;
            AlarmService alarm = null;
            SafePoints safePoints = null;
            Transform bridgeStart = null;
            Transform bridgeEnd = null;
            var island = new GameObject("Island").AddComponent<IslandArea>();
            island.transform.position = new Vector3((IslandFirstX + IslandLastX) / 2f, 0f, (IslandFirstZ + IslandLastZ) / 2f);
            island.Size = new Vector2(IslandLastX - IslandFirstX + Tile, IslandLastZ - IslandFirstZ + Tile);
            if (scenario)
            {
                alarm = new GameObject("Alarm").AddComponent<AlarmService>();
                var alarmSerialized = new SerializedObject(alarm);
                alarmSerialized.FindProperty("_world").objectReferenceValue = world;
                alarmSerialized.ApplyModifiedPropertiesWithoutUndo();
                safePoints = new GameObject("SafePoints").AddComponent<SafePoints>();
                safePoints.Points.AddRange(Markers("SafePoint", markers, new Vector3(-16f, 0f, -16f), new Vector3(-16f, 0f, 16f), new Vector3(16f, 0f, -16f), new Vector3(0f, 0f, 44f)));
                bridgeStart = Markers("Bridge", markers, new Vector3(18f, 0f, 18f))[0];
                bridgeEnd = Markers("Bridge", markers, new Vector3(6f, 0f, 46f))[0];
            }

            for (var i = 0; i < robots; i++)
            {
                var prefab = !scenario ? prefabs.Robot : i % 2 == 0 ? prefabs.RobotLive : prefabs.RobotBrain;
                var robot = Instantiate(prefab, null, spawns[i].position);
                robot.name = "Robot " + (i + 1).ToString("00") + (!scenario ? string.Empty : i % 2 == 0 ? " A" : " B");
                robot.GetComponent<RobotServices>().Assign(coinField, enemies, station, patrol.Skip(i % patrol.Count).Concat(patrol.Take(i % patrol.Count)));
                robot.GetComponent<RobotServices>().AssignScenario(links, bridgeStart, bridgeEnd, alarm, safePoints, player.transform, island);
                robot.GetComponent<FallRecovery>().Checkpoints.AddRange(checkpoints);
            }

            var playerSerialized = new SerializedObject(player.GetComponent<PlayerController>());
            playerSerialized.FindProperty("_coins").objectReferenceValue = coinField;
            playerSerialized.ApplyModifiedPropertiesWithoutUndo();
            var camera = new GameObject("Main Camera") { tag = "MainCamera" };
            camera.AddComponent<Camera>().nearClipPlane = 0.05f;
            camera.transform.position = new Vector3(0f, 7f, -20f);
            camera.AddComponent<DemoHelpOverlay>().Configure(SceneTitle(name), SceneSummary(name), scenario);
            camera.AddComponent<DemoHud>().Configure(coins ? coinField : null, alarm);
            var follow = camera.AddComponent<FollowCamera>();
            var cameraSerialized = new SerializedObject(follow);
            cameraSerialized.FindProperty("_player").objectReferenceValue = player.transform;
            cameraSerialized.FindProperty("_highlight").objectReferenceValue = highlight;
            cameraSerialized.ApplyModifiedPropertiesWithoutUndo();
            if (scenario)
            {
                var panel = camera.AddComponent<RobotDebugPanel>();
                var panelSerialized = new SerializedObject(panel);
                panelSerialized.FindProperty("_camera").objectReferenceValue = follow;
                panelSerialized.FindProperty("_world").objectReferenceValue = world;
                panelSerialized.ApplyModifiedPropertiesWithoutUndo();
                var controls = camera.AddComponent<DemoDebugControls>();
                var controlsSerialized = new SerializedObject(controls);
                controlsSerialized.FindProperty("_panel").objectReferenceValue = panel;
                controlsSerialized.FindProperty("_camera").objectReferenceValue = follow;
                controlsSerialized.FindProperty("_coins").objectReferenceValue = coinField;
                controlsSerialized.FindProperty("_alarm").objectReferenceValue = alarm;
                controlsSerialized.FindProperty("_spawns").objectReferenceValue = markers.Find("Spawn");
                controlsSerialized.FindProperty("_island").objectReferenceValue = island;
                controlsSerialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.SaveScene(scene, Root + "/Scenes/" + name + ".unity");
        }

        private static string SceneTitle(string scene)
        {
            switch (scene)
            {
                case "DemoV01":
                    return "HTN Graph demo: robots that live";
                case "DemoPatrol":
                    return "HTN Graph demo: patrol pipeline";
                default:
                    return "HTN Graph demo: the level";
            }
        }

        private static string SceneSummary(string scene)
        {
            switch (scene)
            {
                case "DemoV01":
                    return "Teal robots (A) plan the root task live: flee the enemy, check an alarm, recharge, greet you or another robot, "
                        + "collect a coin, or patrol, chosen by method priority. Grey robots (B) get collect_coins, recharge or patrol "
                        + "from a Behavior Tree. A robot that sees you raises an alarm; nearby robots check that spot once and move on. "
                        + "The flying enemy chases whoever comes close, and robots flee from it.";
                case "DemoPatrol":
                    return "The smallest domain: six robots plan patrol, walk to the next waypoint and replan. It proves the "
                        + "planner, actions and NavMesh work together. The full demo is the DemoV01 scene.";
                default:
                    return "The level alone: coins, falling platforms, the bridge, the recharge station and the enemy, with no robots. "
                        + "The full demo is the DemoV01 scene.";
            }
        }

        private static FallingPlatform[] BuildLayout(Transform level, Prefabs prefabs)
        {
            for (var x = -18f; x <= 18f; x += Tile)
            {
                for (var z = -18f; z <= 18f; z += Tile)
                {
                    Ground(Platformer + "platform-large.glb", level, new Vector3(x, 0f, z));
                }
            }

            for (var x = IslandFirstX; x <= IslandLastX; x += Tile)
            {
                for (var z = IslandFirstZ; z <= IslandLastZ; z += Tile)
                {
                    Ground(Platformer + "platform-large.glb", level, new Vector3(x, 0f, z));
                }
            }

            for (var z = 22f; z <= 46f; z += Tile)
            {
                Ground(Platformer + "platform-medium.glb", level, new Vector3(18f, 0f, z));
            }

            for (var x = 10f; x <= 14f; x += Tile)
            {
                Ground(Platformer + "platform-medium.glb", level, new Vector3(x, 0f, 46f));
            }

            var falling = new[] { 22f, 28f, 34f }.Select(z =>
            {
                var platform = Instantiate(prefabs.FallingPlatform, level, new Vector3(0f, 0f, z));
                return platform.GetComponent<FallingPlatform>();
            }).ToArray();

            foreach (var position in new[] { new Vector3(-16f, 0f, -16f), new Vector3(-17f, 0f, 14f), new Vector3(4f, 0f, 44f), new Vector3(-16f, 0f, 2f) })
            {
                Place(Arena + "tree.glb", level, position, 2.5f, byHeight: true);
            }

            foreach (var position in new[] { new Vector3(7f, 0f, -14f), new Vector3(13f, 0f, -14f) })
            {
                Place(Arena + "column.glb", level, position, 2.2f, byHeight: true);
            }

            for (var x = 7f; x <= 17f; x += 2f)
            {
                if (x < 11f || x > 13f)
                {
                    Place(Fps + "wall-low.glb", level, new Vector3(x, 0f, 15f), 2f, byHeight: false);
                }
            }

            foreach (var position in new[] { new Vector3(-6f, 0f, 41f), new Vector3(5f, 0f, 43f), new Vector3(-2f, 0f, 47f) })
            {
                Place(Platformer + "grass.glb", level, position, 1f, byHeight: false);
            }

            Place(Platformer + "flag.glb", level, new Vector3(0f, 0f, 46f), 1.5f, byHeight: true);
            Place(Platformer + "cloud.glb", null, new Vector3(-10f, 10f, 30f), 4f, byHeight: false);
            Place(Platformer + "cloud.glb", null, new Vector3(14f, 12f, 4f), 5f, byHeight: false);
            return falling;
        }

        private static IEnumerable<Vector3> CoinSpots()
        {
            for (var i = 0; i < 6; i++)
            {
                yield return new Vector3(-16f + ((i % 3) * 4f), 0f, -6f + ((i / 3) * 6f));
            }

            yield return new Vector3(-4f, 0f, 40f);
            yield return new Vector3(4f, 0f, 40f);
            yield return new Vector3(-4f, 0f, 45f);
            yield return new Vector3(2f, 0f, 45f);
            yield return new Vector3(18f, 0f, 34f);
            yield return new Vector3(-8f, 0f, 12f);
            yield return new Vector3(4f, 0f, 6f);
            yield return new Vector3(-2f, 0f, -2f);
        }

        private static JumpLink Jump(string name, Vector3 start, Vector3 end, FallingPlatform from, FallingPlatform to, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var link = go.AddComponent<NavMeshLink>();
            link.agentTypeID = 0;
            link.startPoint = start;
            link.endPoint = end;
            link.width = 1f;
            link.bidirectional = false;
            var jump = go.AddComponent<JumpLink>();
            jump.AddPlatform(from);
            jump.AddPlatform(to);
            return jump;
        }

        private static List<Transform> Markers(string group, Transform parent, params Vector3[] positions)
        {
            var container = parent.Find(group) ?? new GameObject(group).transform;
            container.SetParent(parent, false);
            return positions.Select((position, i) =>
            {
                var marker = new GameObject(group + " " + (container.childCount + 1)).transform;
                marker.SetParent(container, false);
                marker.position = position;
                return marker;
            }).ToList();
        }

        private static void Ground(string model, Transform level, Vector3 position)
        {
            var tile = Place(model, level, position, Tile, byHeight: false);
            var top = Bounds(tile).max.y;
            tile.transform.position += Vector3.down * top;
        }

        private static GameObject Place(string modelPath, Transform parent, Vector3 position, float size, bool byHeight)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(modelPath));
            instance.transform.SetParent(parent, false);
            var bounds = Bounds(instance);
            var extent = byHeight ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.z);
            if (extent > 0.0001f)
            {
                instance.transform.localScale = Vector3.one * (size / extent);
            }

            instance.transform.position = position;
            foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.GetComponent<Collider>() == null)
                {
                    filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                }
            }

            return instance;
        }

        private static GameObject Instantiate(GameObject prefab, Transform parent, Vector3 position)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.SetParent(parent, false);
            instance.transform.position = position;
            return instance;
        }

        private static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return new Bounds(go.transform.position, Vector3.zero);
            }

            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers.Skip(1))
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }

        private static void Paint(GameObject model, Material material)
        {
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            }
        }

        private static GameObject LoadModel(string path)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                throw new FileNotFoundException("Model not imported: " + path);
            }

            return model;
        }

        private static T Save<T>(T asset, string path)
            where T : Object
        {
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private sealed class Prefabs
        {
            public GameObject Robot { get; set; }

            public GameObject RobotLive { get; set; }

            public GameObject RobotBrain { get; set; }

            public GameObject Player { get; set; }

            public GameObject Coin { get; set; }

            public GameObject FallingPlatform { get; set; }

            public GameObject Enemy { get; set; }

            public GameObject Station { get; set; }
        }
    }
}

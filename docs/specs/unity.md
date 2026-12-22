# Unity integration

> **Engine: Unity.** This spec is engine-specific; the semantics it relies on live in the
> engine-agnostic files (execution.md, networking.md, diagnostics.md).

## Scope

How the core runs in Unity (#26): a per-scene world component, the agent component on each NPC,
sensors, strategy selection in the inspector, the console logger and action discovery. Domains are
written in code through a `DomainSource` asset; the serialized `DomainAsset` arrives with the editor
(#42).

## Concepts

- **Domain source**: a ScriptableObject that builds a code-defined domain once and shares it with
  every agent referencing the asset. The domain is shared data; each NPC holds its own execution
  state.
- **World**: `HtnWorldBehaviour`, owning the shared-fact channel, the planning queue and the action
  registry of one scene's agents.
- **Agent component**: `HtnAgentBehaviour`, which creates one `HtnAgent`, reaches its GameObject's
  components and ticks in `Update`.
- **Sensor**: an `HtnSensor` component that keeps the blackboard derived from the game.

## Behavior

### Domain source

1. `Domain` builds on first access and is cached until the asset's `OnDisable`, so a domain reload in
   the editor rebuilds it.
2. Builders made with `CreateBuilder(name)` are remembered; the base `RegisterActions` registers their
   lambda actions (`.Do(ctx => ...)`), building the domain first. A world's registry receives the same
   domain's actions from every agent, so overrides call the base and check `Contains` before
   registering.
3. `FindCompoundTask(id)` returns the compound task or throws `KeyNotFoundException` with
   `Domain '<domainName>' has no compound task '<taskId>'.`

### World

4. Inspector: use a planning queue (default on), plans per frame (default 4, at least 1) and
   milliseconds per frame (default 0, no limit).
5. On `Awake` (or first use) it creates the channel, the queue when enabled and the registry, filled
   with every discovered action class. `Update` runs at execution order -1000, before the agents, and
   processes the queue.
6. One world per scene is the norm; several are allowed and independent.

### Action discovery

7. In the editor it uses `TypeCache.GetTypesWithAttribute<HtnActionAttribute>()`; in players it scans
   the loaded assemblies once per call, skipping those named `System*`, `Mono*`, `Unity*` and
   `mscorlib`. It keeps concrete `HtnAction` subclasses carrying the attribute, ordered by full name,
   and caches nothing.

### Agent component

8. Inspector fields: world (optional), domain source (required), root compound task ids, strategy
   (dropdown, default Depth First), seed, maximum depth (default 64, 1-1024), stall limit (default 5),
   validate only when changed (default on), replan mode (`Partial` by default, or `Full`), replan hold
   ticks (default 1: the immediate policy; above 1 a `PersistenceReplanPolicy` of that many ticks),
   tick mode (`EveryFrame` or `FixedInterval`), tick interval (default 0.1 s, at least 0.01), listen to
   shared facts (default on) with accepted keys (empty = all), log level (default Info) and logging on
   or off. `ReplanMode` and `ReplanHoldTicks` (at least 1) are also properties; a change applies when
   the agent is created or restarted. `Restart()` recreates the agent with the current settings and
   copies the old blackboard into the new one; the running action is aborted and the next tick plans.
9. `Reset` sets the seed to an FNV-1a hash of the scene path and the GameObject's hierarchy path: each
   new agent gets a different but reproducible seed.
10. `Start` creates, in order: the world (the assigned one, else the first in the scene's root
    objects, else none); the registry (the world's, else a private one with the discovered actions),
    then the domain's own actions; the context (`<name>#<seed>`, a new blackboard, a generator seeded
    with the seed, the GameObject, its Transform and the component as services, and a fallback that
    returns any other component found with `TryGetComponent`); the planner with the chosen strategy and
    maximum depth; the authority (an `IAuthority` component on the GameObject, else
    `LocalAuthority.Instance`); the agent with the world's queue; the subscription to the world's facts;
    and logging to the console.
11. Sensors are the `HtnSensor` components on the GameObject and its children, collected in `Start`.
12. `Update` ticks when due: every frame, or in `FixedInterval` when the accumulated frame time reaches
    the interval (subtracting it once), at most one tick per frame.
13. `TickNow` sets the context's delta time to the seconds since the previous tick, runs every sensor
    in order, then ticks the agent. Sensing before each tick gives the spec's sense-then-tick order.
14. An exception thrown while ticking in `Update` is logged with `Debug.LogException` and disables the
    component; enabling it again resumes ticking.
15. `OnDestroy` disposes logging and the agent, which aborts the running action and leaves the channel
    and the queue. `OnDisable` only pauses ticking. In Play Mode, changing the log level or switching
    logging attaches the logger again.
16. A missing domain source, an unknown root id or an unregistered action logs one `Debug.LogError` on
    the component and disables it; nothing escapes `Start`.
17. `SetRootTasks(ids)` replaces the roots by compound task id; before `Start` it only changes this
    instance's list.

### Strategy options

18. `DepthFirstOption` builds a `DepthFirstStrategy`; `RandomOption` a `RandomStrategy` seeded with the
    agent's seed or a fixed seed; `DeclaredHeuristicOption` a `DeclaredHeuristicStrategy` with a
    constant score per method id (a duplicate id keeps the last score and logs a warning).
    `SerializedStrategyOption` wraps a `[Serializable]` strategy and returns a JSON deep copy per agent,
    so agents never share an instance.
19. The dropdown lists every concrete `MethodSelectionOption` except the wrapper, Depth First first,
    then every concrete `[Serializable]` `IMethodSelectionStrategy` with a public parameterless
    constructor, wrapped when chosen. Labels drop the `Option` or `Strategy` suffix ("Depth First",
    "Random", "Declared Heuristic"). An empty field shows "Depth First (default)" and runs depth-first.
    For a declared heuristic, method ids missing from the agent's domain show as a warning.

### Console logger

20. `UnityHtnLogger` writes `[HTN] <line>` with `Debug.Log` for Debug and Info, `Debug.LogWarning` for
    Warning and `Debug.LogError` for Error, with the NPC as context so the console selects it on click.
    A null context is accepted.

## Errors

- No exception escapes `Start` or `Update` (rules 14 and 16).
- `FindCompoundTask` and `SetRootTasks` after `Start` throw `KeyNotFoundException` for an unknown id.
- `TickNow` on a component whose agent could not be created throws `InvalidOperationException`.

## Divergences

- None in planning semantics.

## Engine notes

### Unity

- Checked against the Unity 6000.6 scripting reference: `TypeCache.GetTypesWithAttribute<T>()` and
  `GetTypesDerivedFrom<T>()` (unordered, hence the explicit sort), `[SerializeReference]` on an
  abstract-class field, `SerializedProperty.managedReferenceValue` (get and set),
  `PropertyDrawer.CreatePropertyGUI`, `CustomPropertyDrawer(Type, bool useForChildren)`,
  `DefaultExecutionOrder`, `Scene.GetRootGameObjects()` and `JsonUtility.FromJson(string, Type)`.
- Components are looked up with `TryGetComponent` instead of `GetComponent`: in the editor
  `GetComponent` returns a "fake null" object for a missing component, which would pass a plain null
  check. `TryGetComponent<T>` has no `Component` constraint, so it also finds an `IAuthority`.
- The drawer also implements `OnGUI` for IMGUI inspectors, drawing the option's children so the
  drawer is not entered again.
- Unity 6000.6 warns (UAC0005) about `AppDomain.GetAssemblies()`; the player path of discovery uses
  it as specified and may move to `CurrentAssemblies.GetLoadedAssemblies()` later.
- Test MonoBehaviours live in `Tests/Support` (assembly `HtnGraph.Tests.Support`, compiled only with
  `UNITY_INCLUDE_TESTS`), because Unity cannot add components from an editor-only assembly.

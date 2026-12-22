# Demo

> **Engine: Unity.** Demo content, not plugin API; #29 extends this file with the HTN scenarios and #40 with
> the v0.2 scenarios.

## Scope

The v0.1 demo stage (#28): a small 3D level, its mechanics, robot NPCs that navigate with a NavMesh
and animate, a controllable player, and one minimal HTN domain (patrol) that proves the pipeline
from `HtnAgentBehaviour` to movement on screen. The v0.2 scenarios (#40) show vector cost and
preferences, partial replanning, the replan policy and the HDDL round trip in the same level.

## Concepts

- **Robot**: the Kenney character driven by `HtnAgentBehaviour`; its actions reach the scene through
  `RobotServices` and move through `IRobotNavigator`.
- **NavigateAction**: the navigation primitive every demo domain uses; it re-routes every tick and
  stops at once when aborted.

## Behavior

### Level

1. Areas (about 60 × 60 m): a start plaza with the player spawn and 24 robot spawns, a coin meadow, an
   island reachable over a chain of three falling platforms with two jumps or over a longer bridge
   path around the gap, an enemy yard on the enemy's patrol loop, and a recharge station near the
   plaza. A robot below y = −6 counts as fallen. An `IslandArea` covers the island's tiles; a coin
   is on the island when its x and z fall inside it.
2. Counts: 14 coins (4 on the island), 3 falling platforms, 2 jump links, 1 enemy with 4 waypoints,
   1 recharge station, 6 robot patrol waypoints, 4 checkpoints, 24 robot spawns.
3. Navigation: one NavMesh baked for the robot agent type (radius 0.3, height 1.2, step 0.3, max slope
   40); each jump is a one-way `NavMeshLink` owned by a `JumpLink`; robots never traverse links
   automatically, so `RobotJumper` performs every jump.

### Mechanics

4. Coins spin, are collected within 1.0 m, and all respawn 8 s after the last one of a wave is
   collected. The nearest coin is measured by NavMesh path length; coins without a complete path are
   skipped. A collector heading for a coin holds an exclusive reservation on it (a 10 s lease, renewed every
   tick while it walks, dropped when the coin is collected or the collector picks another); others skip
   reserved coins, and `coins_remaining` counts only the coins free for the robot, so two robots never
   race for one coin.
5. A falling platform that a player, robot or enemy stands on for 0.4 s becomes unstable, shakes for
   0.8 s, falls, disables its links, and after 4 s returns to its pose with its links enabled.
6. A jump link is usable when every platform it touches is stable.
7. A jump is a parabolic arc of 0.6 s with a 1.2 m apex. At landing, an unstable platform or no
   NavMesh within 0.5 m of the end makes the robot fall; otherwise it lands and completes the link. A
   fallen robot returns to the nearest checkpoint after 1 s below the fall height.
8. The enemy patrols its waypoints at 2 m/s; robots consider it near within its threat radius (6 m by
   default, set per enemy). It chases the nearest robot or the player within 7 m at 3.2 m/s (slower than
   both). It gives up when the prey is beyond 12 m, after 6 s of chase, when it strays more than 14 m from its
   closest waypoint, or after a catch (1.1 m, then it rests 4 s); it then ignores that prey for 10 s and
   returns to the closest waypoint.
9. A battery drains 0.02 per second while the robot moves faster than 0.1 m/s and 0.005 per second
   otherwise; the station charges a robot within 0.8 m of its dock by 0.2 per second. A level at or
   below 0.25 is low.
10. The player plays in first person: a click locks the cursor for mouse look (Esc frees it), WASD or the
    left stick moves relative to the view, Space or the south button jumps; the player collects coins by
    touching them and sets off falling platforms by standing on them. In first person the body only casts
    a shadow. Tab possesses the next robot: an orthographic isometric view (35.264°, 45°) follows it; dragging
    with the right button rotates it and tilts it (15° to 75°), A/D or the arrows rotate it at 90° per
    second, the mouse wheel zooms, the cursor is free for the panel and the player stands still (its body visible);
    past the last robot, or with Q or Esc, the camera returns to the player's eyes.
11. Every scene shows a help card at the top left (what the scene shows, its controls and debug keys);
    H hides it and leaves key prompts at the bottom right. A top counter shows the coins left and, in
    `DemoV01`, whether the alarm is raised. The UI is IMGUI with generated textures (`DemoUiSkin`):
    translucent navy panels, a cyan rim with cut corners, upper-case section strips, yellow highlights.

### Navigation action

12. On start the action sets its destination. Every tick it recomputes the target and resets the
    destination when the target moved more than 0.25 m. It succeeds within its arrive distance
    (0.6 m) and fails when there is no target, no complete path, the robot fell, or the robot covered
    less than 0.1 m during its stuck time (2 s, measured with the agent's delta time). On a jump link it
    starts the jump and keeps running while in the air. Ending or aborting clears the path, so an
    aborted walk stops at once.

### Patrol pipeline

13. The patrol domain has the compound `patrol` with the method `patrol.next_waypoint` (requires
    `waypoint_count > 0`) whose only subtask is `go_to_next_waypoint` (action
    `demo.go_to_next_waypoint`, no effects). The action advances the robot's patrol cursor when it
    starts and walks to that waypoint. A sensor writes `waypoint_count`.
14. With `patrol` as the only root, each completed plan replans with trigger `PlanCompleted`, so the
    robot walks the loop forever. `DemoPatrol` shows six robots doing it.

### v0.1 scenarios (#29)

15. `DemoV01` has 12 robots in two groups. Robots A (teal, suffix `A`) plan the root `live`, whose methods are
    tried in priority order: `flee` (enemy within 6 m; the robot runs to the safe point farthest from the enemies among those it can walk to) > `investigate` (alarm to check) > `recharge` (battery low)
    > `greet_player` (player within 3 m, not greeted for 20 s) > `greet_robot` (another robot within 4 m, not
    greeted for 20 s) > `collect_one` (one coin) > `patrol`. Each plan is short, so priorities are re-evaluated
    after every coin or greeting; a stopped robot A (stalled, for example during a fall) resumes after 1.5 s
    (`StopRecovery`). Robots B (grey, suffix `B`) get their root from a Behavior Tree above the
    HTN (`RobotBrain`, every 0.25 s): `recharge` while the battery is low and until it is full, else
    `collect_coins` while coins remain, else `patrol`.
16. `collect_coins` follows #29: `investigate_alarm`, `evade` (flee, then recurse), `next` (`go_to_coin`,
    `pick_coin`, recurse; invariants no enemy and no alarm) and `done`. With `n` coins the plan has `n` walk and
    pick pairs with `collect_coins.next` nested to depth `n − 1`. `go_to_coin` walks, takes the platform route
    (invariant: platforms stable, two jumps) or the bridge. All effects are `PlanOnly`.
17. Interactions: greeting robots walk to each other, face each other and wave (the jump clip), then exchange
    the coin each is heading to, so each avoids the other's coin (`known_claims` counts what a robot learned).
    A robot near the player stops, turns to the player and waves; greeting the player drops any robot
    greeting an interrupted plan left open, and an open robot greeting expires after 10 s.
18. A robot that sees the player (12 m, 60°, line of sight) raises `alarm_raised` on the world's channel.
    The alarm keeps the position of the first sighting; further sightings only keep it raised, and it
    clears 12 s after the last one. The sensor writes `alarm_to_check` (alarm raised, robot within 14 m of
    that position, sighting not checked yet); robots investigate on it, stop within 2.5 m of the point,
    look around and mark the sighting checked, so they check it once instead of following the player. The world's
    planning queue serves 2 plans per frame.
19. Real-time debugging: a label above every robot shows its current task (or its stop reason). The side panel
    opens for the possessed robot (Tab) or the nearest robot within 5 m of the player, and shows the
    group, roots, current task and status, the plan with its cursor, the method choice of each decomposition
    (chosen method, tried ones, and for the others the facts they need now), the blackboard, the last 8
    replans (trigger, scope, violation) and the planning cost; plus the queue's pending count.
20. Debug keys: F1 panel and labels, F2 add 12 extra robots or remove the ones it added, F3 drop the falling platforms, F4 battery to
    0.2 on the selected robot, F5 alarm at the player, F6 island wave, F7 jump trap (the landing platform of the
    next jump falls 0.3 s after take-off).

Scripts per scenario (open `DemoV01`, press Play): coins: watch robots B plan the whole wave and robots A one
coin at a time; enemy: walk a robot near the yard and watch `flee`; platform: press F6, then F3 while a robot
heads for the island, and watch it switch to the bridge; failed jump: F6, F7, and watch the fall, recovery and
`ActionFailed` replan; alarm: step in front of a robot or press F5; battery: select a robot B and press F4.

### v0.2 scenarios (#40)

24. **Courier domain** (`CourierDomainSource`, asset `Domains/Courier Domain.asset`, domain `courier`). Root
    `deliver` has `deliver.standard = [get_crate, reach_dropoff, drop_crate]`. `reach_dropoff`, in port order:
    `via_hazard = [move_to_hazard_gate, cross_hazard, move_to_dropoff]`; `via_door_a = [move_to_door_a,
    pass_door_a, move_to_dropoff]` with precondition `door_a_open = true` and invariant `area_calm = true`
    (`pass_door_a` also requires the door open); `via_door_b = [move_to_door_b, pass_door_b, move_to_dropoff]`.
    Root `recharge`: `recharge.already_charged` (no subtasks, `battery >= 80`) and `recharge.go_charger =
    [move_to_charger, charge]`. Couriers plan the roots `[recharge, deliver]`.
25. Predicted (`PlanOnly`) effects of a leg of `n` steps: `time_spent += n`, `battery -= n × 1` (default 100); the
    hazard crossing also adds `risk_taken += 3`. Steps: crate 4, hazard gate 3, hazard crossing 2, door A 6, door
    B 10, through a door 1, to the dropoff 4, to the charger 5. Routes: hazard 9 steps and 3 risk, door A 11 steps,
    door B 15 steps. `charge` predicts `battery = 100`. Objectives `CourierObjectives.Create()`: time
    (`CounterObjective` on `time_spent`), risk (`CounterObjective` on `risk_taken`), battery (`DeltaObjective`
    on `battery`, cost per unit −1, so a drop costs). The couriers use `CourierStrategyOption`: a
    `CostOrderedStrategy` over a weighted-sum `CostModel` whose preference `CourierBrain` points at the robot's
    `PreferenceTracker`, refreshed on `BlackboardChanged`.
26. Preferences (`CourierPreferences`): Aggressive is the fixed profile `{time 3, risk 1}`; Cautious has the
    rules `Low battery` (battery < 30 → `{risk 4, battery 2, time 1}`) and `Danger` (signal `danger >= 0.5` →
    `{risk 5, time 1}`) with the fallback `Cautious` `{risk 3, time 1}`. With normalized weights the aggressive
    route costs are hazard 7.5 and door A 8.25 (hazard wins); the cautious fallback gives hazard 4.5 and door
    A 2.75 (door A wins), and the other cautious profiles keep door A.
27. **`V02_Preferences`**: an orange Aggressive courier and a blue Cautious courier spawn side by side.
    Aggressive takes `reach_dropoff.via_hazard` across the red strip; Cautious takes `reach_dropoff.via_door_a`.
    Labels show the profile reason (`Aggressive`, `fallback 'Cautious'`), the chosen route and the last replan.
    The danger slider changes only the cautious profile reason (`rule 'Danger'`); a weight change never replans,
    so it affects the next plan. B sets the cautious battery to 20: its reason becomes `rule 'Low battery'` and
    its next plan starts with `recharge.go_charger`.
28. **`V02_PartialReplan`**: one cautious courier (replan hold ticks 3) delivers through door A. D closes the
    door: once the courier walks to it, `pass_door_a` is infeasible and the agent repairs partially, target
    `reach_dropoff`, `via_door_a` excluded; `get_crate` stays done and the courier reroutes (door B or the
    hazard, whichever its preference ranks first). The label and the Console show the record. M toggles every
    courier between `Partial` and `Full` (`HtnAgentBehaviour.Restart` keeps the blackboard); closing the door
    again in `Full` replans from the roots. F drops `area_calm` for one tick: the persistence policy needs 3
    consecutive ticks, so the flicker does not replan and the label shows the policy's reason. I swaps in a
    courier whose domain is `Domains/Imported Courier Domain.asset` (`ImportedDomainSource`, the exported HDDL
    imported back), which plans and acts the same with its actions bound by their restored ids.
29. **HDDL round trip** (`Tools/HTN Graph Demo/HDDL Round Trip`, also run by the content builder): exports the
    courier domain with structured comments to `Assets/Demo/Hddl/courier.hddl` and a problem with roots
    `[deliver]` and the scenes' initial facts to `courier-problem.hddl`, logs the loss report, imports both,
    logs the import report and compares compound ids, Method order, action ids and effect sets, logging
    `Round trip OK` or the first difference with `Debug.LogError` (it never throws to the editor).

## Errors

- A robot without `RobotServices`, a patrol cursor or a waypoint logs an error naming the robot, and
  the patrol action fails. Mechanics never throw into the player loop.

## Divergences

- None (demo content).

## Engine notes

### Unity

- Scripts in `unity/Assets/Demo/Scripts/` (assembly `HtnGraph.Demo`), generated content from
  `Editor/DemoContentBuilder.cs`, tests in `Tests/EditMode/` (assembly `HtnGraph.Demo.Tests`).
- Blackboard keys, action IDs and compound IDs are constants in `RobotFacts`, `RobotActionIds` and
  `RobotTaskIds`; sensors, domains, the Behavior Tree and the builder use them, never string literals.
- Tuning values are serialized fields with the defaults above: arrive and stuck distances on the
  `RobotDomain` asset, threat radius on `Enemy`, eye heights on `PlayerSpotter`, and the debug keys'
  extra robot count, low battery level and trap delay on `DemoDebugControls`.
- Models are imported with glTFast 6.14.1 (Mecanim clips) and navigation uses AI Navigation 2.0.14,
  the versions the Unity 6000.6 editor manifest recommends.

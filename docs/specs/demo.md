# Demo

> **Engine: Unity.** Demo content, not plugin API; #29 extends this file with the HTN scenarios.

## Scope

The v0.1 demo stage (#28): a small 3D level, its mechanics, robot NPCs that navigate with a NavMesh
and animate, a controllable player, and one minimal HTN domain (patrol) that proves the pipeline
from `HtnAgentBehaviour` to movement on screen.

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
   plaza. A robot below y = −6 counts as fallen.
2. Counts: 14 coins (4 on the island), 3 falling platforms, 2 jump links, 1 enemy with 4 waypoints,
   1 recharge station, 6 robot patrol waypoints, 4 checkpoints, 24 robot spawns.
3. Navigation: one NavMesh baked for the robot agent type (radius 0.3, height 1.2, step 0.3, max slope
   40); each jump is a one-way `NavMeshLink` owned by a `JumpLink`; robots never traverse links
   automatically, so `RobotJumper` performs every jump.

### Mechanics

4. Coins spin, are collected within 1.0 m, and all respawn 8 s after the last one of a wave is
   collected. The nearest coin is measured by NavMesh path length; coins without a complete path are
   skipped.
5. A falling platform that a player, robot or enemy stands on for 0.4 s becomes unstable, shakes for
   0.8 s, falls, disables its links, and after 4 s returns to its pose with its links enabled.
6. A jump link is usable when every platform it touches is stable.
7. A jump is a parabolic arc of 0.6 s with a 1.2 m apex. At landing, an unstable platform or no
   NavMesh within 0.5 m of the end makes the robot fall; otherwise it lands and completes the link. A
   fallen robot returns to the nearest checkpoint after 1 s below the fall height.
8. The enemy patrols its waypoints at 2 m/s; robots consider it near within 6 m.
9. A battery drains 0.02 per second while the robot moves faster than 0.1 m/s and 0.005 per second
   otherwise; the station charges a robot within 0.8 m of its dock by 0.2 per second. A level at or
   below 0.25 is low.
10. The player moves with WASD or the left stick, jumps with Space or the south button, collects coins
    by touching them and sets off falling platforms by standing on them. The camera follows the
    player; Tab cycles through the robots, highlighting the followed one in blue, and Esc returns.

### Navigation action

11. On start the action sets its destination. Every tick it recomputes the target and resets the
    destination when the target moved more than 0.25 m. It succeeds within its arrive distance
    (0.6 m) and fails when there is no target, no complete path, the robot fell, or the robot covered
    less than 0.1 m during its stuck time (2 s, measured with the agent's delta time). On a jump link it
    starts the jump and keeps running while in the air. Ending or aborting clears the path, so an
    aborted walk stops at once.

### Patrol pipeline

12. The patrol domain has the compound `patrol` with the method `patrol.next_waypoint` (requires
    `waypoint_count > 0`) whose only subtask is `go_to_next_waypoint` (action
    `demo.go_to_next_waypoint`, no effects). The action advances the robot's patrol cursor when it
    starts and walks to that waypoint. A sensor writes `waypoint_count`.
13. With `patrol` as the only root, each completed plan replans with trigger `PlanCompleted`, so the
    robot walks the loop forever. `DemoPatrol` shows six robots doing it.

## Errors

- A robot without `RobotServices`, a patrol cursor or a waypoint logs an error naming the robot, and
  the patrol action fails. Mechanics never throw into the player loop.

## Divergences

- None (demo content).

## Engine notes

### Unity

- Scripts in `unity/Assets/Demo/Scripts/` (assembly `HtnGraph.Demo`), generated content from
  `Editor/DemoContentBuilder.cs`, tests in `Tests/EditMode/` (assembly `HtnGraph.Demo.Tests`).
- Models are imported with glTFast 6.14.1 (Mecanim clips) and navigation uses AI Navigation 2.0.14,
  the versions the Unity 6000.6 editor manifest recommends.

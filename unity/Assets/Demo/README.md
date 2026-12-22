# HTN Graph demo

A small 3D level where robot NPCs are driven by the HTN planner through `HtnAgentBehaviour`.

## Open and play

1. Open `unity/` in Unity Hub (Unity 6000.6.2f1).
2. Open a scene from `Assets/Demo/Scenes/` and press Play.

| Scene | What it shows |
|---|---|
| `DemoV01` (**start here**) | 12 robots: A plan the compound `live` (flee, investigate, recharge, greet, coins, patrol), B get their roots from a Behavior Tree; side panel with the planning data of the nearest or followed robot |
| `DemoPatrol` | Six robots looping over their patrol waypoints with the minimal patrol domain (pipeline check) |
| `DemoLevel` | The level alone: coins, falling platforms, jumps, the enemy, the recharge station, no robots |

Each scene opens with a help card (H hides it) that explains what it shows and lists the controls.

## Controls

| Action | Keyboard | Gamepad |
|---|---|---|
| Look around (first person) | Click to lock the mouse, Esc frees it | |
| Move | WASD | Left stick |
| Jump | Space | South button |
| Possess the next robot (isometric view) | Tab | |
| Rotate and tilt the isometric view | Right-drag, or A/D and arrows to rotate | |
| Zoom the isometric view | Mouse wheel | |
| Back to your own body | Q or Esc | |
| Help card | H | |
| Debug panel and labels | F1 | |
| Add 12 extra robots, or remove them | F2 | |
| Drop the falling platforms | F3 | |
| Low battery on the selected robot | F4 | |
| Alarm at the player | F5 | |
| Island coin wave | F6 | |
| Jump trap | F7 | |

## Packages

- `com.unity.cloud.gltfast` 6.14.1 imports the `.glb` models (animations as Mecanim clips).
- `com.unity.ai.navigation` 2.0.14 provides `NavMeshSurface` and `NavMeshLink`.
- `com.unity.inputsystem` drives the player.

## Rebuilding the content

Materials, the animator, the prefabs and both scenes are generated from the models by
`Editor/DemoContentBuilder.cs`: menu **HTN Demo > Rebuild Content**. **HTN Demo > Capture
Screenshots** renders review images to `docs/images/demo/`, and **HTN Demo > Run Smoke Check** plays
`DemoPatrol`, checks that the robots walk and measures the frame rate with 24 robots.

## Credits

Models by [Kenney](https://kenney.nl), CC0: Starter Kit 3D Platformer, Starter Kit FPS and the Mini
Arena pack of Starter Kit Basic Scene. See `Art/Kenney/*/SOURCE.md` for files, revisions and roles.

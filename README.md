# Unity-HTN-Plugin

[![Project Status: Concept – Minimal or no implementation has been done yet, or the repository is only intended to be a limited example, demo, or proof-of-concept.](https://www.repostatus.org/badges/latest/concept.svg)](https://www.repostatus.org/#concept)
[![Unity 6](https://img.shields.io/badge/Unity-6000.x-000000.svg?logo=unity&logoColor=white)](https://unity.com/)
[![Planned: Unreal](https://img.shields.io/badge/planned-Unreal%20Engine-0E1128.svg?logo=unrealengine&logoColor=white)](https://www.unrealengine.com/)
[![HTN Planning](https://img.shields.io/badge/technique-HTN%20Planning-6A5ACD.svg)](https://github.com/AndersonGACFilho/htn-morl-agent)
[![MORL](https://img.shields.io/badge/technique-Multi--Objective%20RL-2A6DB2.svg)](https://github.com/AndersonGACFilho/htn-morl-agent)
[![Research: Game AI](https://img.shields.io/badge/research-Game%20AI-8A2BE2.svg)](https://andersongacfilho.github.io/research)

Planned engine plugin that packages the HTN method-selection work from
[htn-morl-agent](https://github.com/AndersonGACFilho/htn-morl-agent) into
reusable NPC behaviour, for Unity first and Unreal afterwards.

## Status

**Nothing is implemented yet.** The repository currently holds an empty
Unity project: `ProjectSettings` and nothing else, no scripts and no
packages of its own. It exists to reserve the shape of the work, not to be
cloned and used.

The planning and learning side lives in the research prototype and is the
part that has to settle first; this repository only starts once there is a
method-selection policy worth packaging.

## What it is meant to do

A Hierarchical Task Network decomposes a task into methods, and when more
than one method is semantically valid, something has to choose. Behaviour
trees answer that with priority order, which is fixed at design time.

The intent here is to expose that choice as a plugin seam: the HTN filters
the methods that are applicable, and a Multi-Objective Reinforcement
Learning policy picks among them under a preference vector that can shift
with the goal, the state and the NPC's profile. The designer authors tasks
and methods; the policy decides which decomposition the NPC commits to.

| Piece               | Responsibility                                                     |
|---------------------|---------------------------------------------------------------------|
| Domain authoring    | Tasks, methods, preconditions and effects, editable in the engine.  |
| Planner             | Decomposes only the method that was selected.                       |
| Selection policy    | Ranks applicable methods under the current preference vector.       |
| Runtime             | Executes primitive tasks and feeds outcomes back to the policy.     |

## Related

- [htn-morl-agent](https://github.com/AndersonGACFilho/htn-morl-agent) — the
  research prototype: HTN framework, GridWorld example and the MORL
  architecture this plugin is meant to package.
- [Research notes](https://andersongacfilho.github.io/research) — the wider
  context and where the work is heading.

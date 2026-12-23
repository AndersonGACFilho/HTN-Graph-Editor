# Networking

## Scope

What makes the core network-ready from v0.1 (#24): the authority each agent consults before
planning and executing, the absence of static mutable state, a blackboard that game code can always
rebuild, and worlds that never leak into each other. Replication, ownership transfer and network
libraries come with multiplayer (v2.1).

## Concepts

- **Authority**: whether this instance may plan and execute for an NPC now. Without networking the
  answer is always yes (`LocalAuthority`).
- **World**: a set of agents with one shared-fact channel and one planning queue. A domain may be
  shared read-only between worlds.

## Behavior

### Authority

1. Each tick of a running agent reads its authority once, right after counting the tick and before
   observing the blackboard. A stopped agent's tick does not read it.
2. Without authority the agent aborts its running action, empties its plan, leaves its planning queue
   and drops any stored plan, all without raising `PlanChanged`. It neither validates, plans,
   executes nor counts stalls, and reports `SkippedWithoutAuthority`.
3. Shared facts keep being written while the agent lacks authority, so the blackboard stays current
   for when authority returns. Raising facts is game code that runs on the authority instance only.
4. When authority returns, the agent starts without a plan: the next replan has the trigger
   `AuthorityGained`, after the goal check.
5. Losing authority neither stops the agent nor changes its stop reason; a stopped agent stays
   stopped whatever its authority.
6. `ProcessFrame` drops a waiting agent without authority without counting it.

### No static state

7. Every static field of the core is `const`, or `static readonly` holding an immutable value
   (strings, primitives, `Regex`, and immutable instances such as `LocalAuthority.Instance`,
   `ExecutablePlan.Empty` and `PlanValidation.Valid`). A reflection test enforces it, and another
   checks that the core references no `UnityEngine` assembly.

### Reconstructible blackboard

8. The core never stores the only copy of a fact: it writes the blackboard only from shared facts,
   `PlanAndExecute` effects and actions. Game code follows the same rule: sensors must be able to
   rebuild the blackboard from replicated game state, so a new owner starts from facts, not from a
   transferred plan.

### Worlds

9. Two worlds in one process, ticked in any interleaving, give the same results as each world run
   alone. A fact raised in one world never reaches another's blackboards, and one world's queue never
   serves another's agents.

## Errors

- An authority that throws propagates out of `Tick` or `ProcessFrame`.

## Divergences

- [D-C18-1](divergences.md): agents consult an authority before planning and executing.

## Engine notes

### Unity

- `IAuthority` (`HasAuthority`), `LocalAuthority.Instance`, `HtnAgentOptions.Authority` (default
  `LocalAuthority.Instance`), `HtnAgent.HadAuthority`, `AgentTickResult.SkippedWithoutAuthority` and
  `ReplanTrigger.AuthorityGained`. The component that picks an authority from the GameObject comes
  with #26; an authority backed by Netcode for GameObjects comes with v2.1.

### Native

The native core's agent ([execution](execution.md) "Native agent", #68) keeps rules 1 to 9. Authority is
a plain value the engine writes before ticks (`htn::Agent::set_authority`, true until written: the C#
`LocalAuthority`), or an `htn::AuthorityCallback` read once per tick right after the counter and once per
dequeued agent in `process_frame`, exactly where the C# agent and queue read `IAuthority.HasAuthority`; a
negative answer is `Status::Callback` (rule "an authority that throws"). The core has no mutable static or
global state (native rule 3; the Unreal copy is checked by `check_no_mutable_statics.sh`): a world is an
`htn::SharedFactChannel`, an `htn::PlanningQueue` and the agents an engine creates over them, so two worlds
never share anything (`TwoWorlds_*` native cases). The blackboard is the engine's `htn::WorldState`; the
core writes it only from shared facts and `PlanAndExecute` effects, and actions write it through the engine
(rule 8). C ABI 8: `htn_agent_set_authority`, `htn_agent_options.authority`.

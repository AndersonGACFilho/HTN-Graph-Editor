# Preferences

## Scope

Where an agent's preference weights come from (#32): sources that map context, meaning the agent's
blackboard plus external signals, to normalized weights over an objective set. v0.2 ships a
fixed profile and an ordered rule list; the per-agent tracker exposes the current weights to every
cost consumer through `ICurrentPreference` (cost.md).

## Concepts

- **Profile**: raw weights by objective name, such as "Cautious" `{risk: 3, time: 1}`. Names keep a
  profile valid when objectives are reordered or added.
- **External signals**: named numbers from outside the blackboard, such as difficulty or a designer
  dial.
- **Source**: maps a context to weights and a reason. Sources are pure and may be shared between
  agents; `IPreferenceSource` is a public extension point.
- **Tracker**: the per-agent current preference, re-evaluated from a swappable source.

## Behavior

1. Resolving a profile builds the raw vector in the objective set's order (names the profile does
   not give get 0) and normalizes it. Example: objectives (time, risk, energy) and "Cautious"
   `{risk: 3, time: 1}` give `[0.25, 0.75, 0]`.
2. A profile naming an objective the set lacks fails at resolution, so a typo never becomes weight 0.
3. The fixed source returns its profile, with the profile name as reason, whatever the context.
4. The rule source returns the profile of the first rule, in declaration order, whose conditions all
   hold, with reason `rule '<name>'`; with none it returns the fallback, with reason
   `fallback '<profile>'`. A rule without conditions always matches, so the rules after it are
   unreachable; validation does not reject this.
5. Fact conditions follow condition semantics (conditions.md): a missing key fails, and a value the
   operator cannot compare throws out of evaluation.
6. A signal condition fails when the signal is absent; equality compares exactly and the ordering
   operators compare numerically.
7. Validation resolves every profile a source can return (the fixed profile; every rule profile and
   the fallback). The tracker validates in its constructor and when its source is swapped, so
   configuration errors surface at setup, not at the first matching tick.
8. Evaluation reads only its arguments: equal contexts give equal decisions.
9. The tracker evaluates on construction, on `Refresh`, on `SetSource` and when its signals change.
   The owner calls `Refresh` when the blackboard changes, for example
   `agent.BlackboardChanged.Subscribe(_ => tracker.Refresh())`.
10. When an evaluation changes the weights, the tracker updates them and its reason and raises
    `PreferenceChanged` once with the previous and current weights, the source name and the reason.
    Equal weights update only the reason. No change object is built without subscribers.
11. A preference change never touches the plan in progress; the game decides whether to request a
    replan, for example from `PreferenceChanged`.
12. Swapping the source changes what the cost model, the strategy and the replan policy read, without
    rebuilding them.
13. Every public source carries `[PreferenceSource("<display name>")]`, so tools can list sources by
    type; any assembly can add one by implementing the interface and the attribute.

## Errors

- A profile without a name or weights: `A preference profile requires a name and at least one
  weight.`
- A negative or non-finite raw weight: `Profile '<profile>' gives '<objective>' the invalid weight
  <value>.`
- An unknown objective: `Profile '<profile>' names unknown objective '<objective>'; known: <names>.`
- Zero weight on every objective: `Profile '<profile>' gives zero weight to every objective in the
  set.` A profile whose names are all known and that has a positive weight cannot resolve to all
  zeros, so in practice the constructor raises this.
- Duplicate rule names: `Rule names must be unique; repeated: <names>.`
- A non-finite signal value: `Signal '<name>' must be finite, got <value>.`
- A fact condition type error: the condition's `WorldValueException`.

## Divergences

None. The spec passes preference weights directly to its learner; context-driven sources come from
the design guideline.

## Engine notes

### Unity

- `HtnGraph.Preferences`: `PreferenceProfile`, `ExternalSignals`, `PreferenceContext`,
  `PreferenceDecision`, `IPreferenceSource`, `PreferenceSourceAttribute`, `FixedProfileSource`,
  `SignalCondition`, `PreferenceRule`, `RulePreferenceSource`, `PreferenceChange` and
  `PreferenceTracker` (also `IDisposable`, releasing its signal subscription).
- No inspector authoring yet (#77). Editor tools list sources with
  `UnityEditor.TypeCache.GetTypesWithAttribute<PreferenceSourceAttribute>()` (present in the Unity
  6000.6 scripting reference); the core never calls Unity APIs.

# Domain

## Scope

The task model: primitive tasks, compound tasks, methods and the immutable domain that holds them,
with stable IDs (#11). The fluent builder (#12) and the validator (#13) extend this file.

## Concepts

- **Domain**: the whole graph: compound tasks, their methods, primitive tasks, and the named
  constraints and effect sets they use. Immutable once built and shared read-only by every agent.
- **Compound task**: an abstract task decomposed by one of its methods, listed in port order. A
  Behavior tag only orders tool lists; the planner ignores it.
- **Method**: one way to decompose a compound: preconditions (may it start?), invariants (does it
  still make sense to continue?) and an ordered list of subtasks, the numbered output ports.
- **Primitive task**: a leaf bound to an action ID, with preconditions and effect sets.
- **Stable ID**: the name-independent identifier every reference uses, so renaming breaks nothing
  and plans can be sent over a network later.

## Behavior

### The type and namespace named Domain

1. The type `Domain` lives in the namespace `HtnGraph.Domain`. Code inside any `HtnGraph.*`
   namespace places its `using` directives inside the namespace block, so the simple name
   `Domain` binds to the type (CONTRIBUTING.md).

### Task model

#### Stable IDs and names

2. A segment is `[a-z][a-z0-9_]*`. A task ID (compound or primitive) is one or more segments
   separated by `/` (`attack`, `combat/attack`). A method ID is a task ID, `.`, a segment
   (`attack.shoot`, `combat/attack.shoot`). A domain ID is one segment. Matching is ordinal ASCII.
3. The spec's `namespace.method` format is the unqualified case; qualification with `/` exists for
   included domains (#12) (D-C5-1).
4. IDs and names are trimmed. An ID that does not match its grammar, or a blank name, is rejected
   when the element is created. Names are free text ("Já tem A e B") (D-C5-2).
5. A segment can be derived from a display name: decompose (Unicode FormD), drop non-spacing marks,
   lowercase, replace each run of characters outside `[a-z0-9]` with one `_`, trim `_` at both
   ends; a result that is empty or starts with a digit is rejected. `"Get C"` gives `get_c`,
   `"Já tem A e B"` gives `ja_tem_a_e_b`, `"Atacar!"` gives `atacar`, `"Ensure  door-open"` gives
   `ensure_door_open`; `"2nd try"` and `"!!!"` are rejected.
6. Qualifying prefixes a task or method ID with a task ID and `/`.

#### Primitive task

7. A primitive has no action (null, reported by the validator, #13) or a non-blank, trimmed action
   ID, checked by the action layer (#21). Its preconditions hold when every constraint holds
   (conditions.md rule 10).
8. Planning applies every effect set in order; execution applies, in order, only the
   plan-and-execute sets (effects.md rule 11). Neither is atomic; errors propagate (spec
   `apply_effects`).

#### Method

9. A method is feasible when its preconditions and then its invariants all hold, stopping at the
   first failure. The spec merges the two dictionaries and keeps the invariant for a shared key;
   the plugin evaluates both (D-C5-4; the validator warns, #13). The invariant test alone checks
   only invariants and holds when there are none.
10. Each subtask is a primitive or a compound; any other task type is rejected when the method is
    created (D-C5-5). A method may have no subtasks (for example `already_has_key`), and the same
    task may appear several times.

#### Compound task and recursion

11. Methods are attached after the compound is created, so a method can call its own compound
    (recursion, the way to make loops) or a compound defined later:

```text
attack = compound "attack" (Behavior)
attack.fire   [Has Ammo]    -> aim, shoot, attack
attack.reload [Has No Ammo] -> reload
domain "combat" from [attack]
```

    A compound rejects a second method with the same ID (spec: `CompoundTask` refuses duplicate
    method IDs) and any new method once a domain has frozen it. Collecting the feasible methods
    clears the destination and appends every feasible method in port order (spec
    `get_feasible_methods`); it allocates nothing, and condition errors propagate.

#### Building a domain

12. Building a domain:
    1. Validates the ID (one segment) and the name.
    2. Discovers elements breadth-first: the compounds start with the declared ones in order (a
       compound declared twice is kept once); then, for each compound in that list, each method in
       port order and each subtask in port order, an unseen compound is appended to the compounds
       and an unseen primitive to the primitives. "Seen" means the same object. The methods are
       those of the compounds, in that order.
    3. Collects every problem instead of stopping at the first:
       - two different compounds with the same ID: `Duplicate compound ID '<id>'`;
       - two different primitives with the same ID: `Duplicate primitive ID '<id>'`;
       - a method ID appearing more than once in the domain, including one method attached to two
         compounds: `Duplicate method ID '<id>'` (D-C5-3). Compounds and primitives have separate
         ID spaces, so a compound `get_c` and a primitive `get_c` may coexist;
       - constraints: starting from the given library, then every constraint used by methods
         (preconditions, then invariants, in method order) and primitives (preconditions, in
         primitive order); a name already present with the same or an equal constraint is skipped;
         a different definition under the same name is `Two different constraints named '<name>'`;
       - effect sets: the same with the primitives' effect sets:
         `Two different effect sets named '<name>'`.
    4. Fails with all problems at once, if any.
    5. Freezes every compound. A compound frozen by another domain can belong to this one too.
13. A domain with no compounds is valid (an HDDL import may produce one; the validator reports what
    is missing).
14. Lookups by ID use ordinal maps built once; finding a method's compound uses a map built during
    discovery.
15. After building, nothing in the domain can change, so it is safe to share between agents and
    threads for reading. No static mutable state.

## Errors

- Invalid IDs and blank names, a duplicate method ID in one compound, and the problems of rule 12:
  `Domain definition is invalid:` followed by one `- <problem>` line per problem, for example
  `- Invalid method ID 'Attack.Fire': expected compound.method in lowercase letters, digits and
  underscores`.
- An unsupported subtask type:
  `Task '<id>' has unsupported type <full type name>; use PrimitiveTask or CompoundTask`.
- Adding a method to a frozen compound: `Compound '<id>' belongs to a built domain and cannot change`.
- An unknown ID in a lookup: `Domain '<id>' has no <compound|primitive|method> '<id>'`.
- A name that yields no segment, an invalid qualifier, and asking for the compound of a method
  outside the domain are argument errors; missing collections, elements, states or destinations
  are programming errors.

## Divergences

- [D-C5-1](divergences.md): IDs may be qualified with `/`.
- [D-C5-2](divergences.md): tasks have a stable ID and a display name.
- [D-C5-3](divergences.md): method IDs are unique across the domain; task IDs per kind.
- [D-C5-4](divergences.md): a precondition and an invariant on the same key are both evaluated.
- [D-C5-5](divergences.md): an unsupported subtask type is rejected at creation.

## Engine notes

### Unity

- Types live in `HtnGraph.Domain`: `ITask`, `PrimitiveTask`, `Method`, `CompoundTask`, `Domain` and
  `StableId`. The errors are `HtnGraph.DomainDefinitionException` (with `Problems`) and
  `HtnGraph.UnknownTaskTypeException` (with `TaskType`).
- A frozen compound throws `InvalidOperationException`; an unknown ID throws
  `KeyNotFoundException`; `StableId.FromName`, `StableId.Qualify` and `Domain.GetOwner` throw
  `ArgumentException`; null arguments throw `ArgumentNullException`.
- The task types are sealed in v0.1.

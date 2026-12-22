# Conditions

## Scope

Conditions (a world state key, an operator and an expected value), named constraints that group
them, their evaluation over a world state, and the report of the conditions that failed (#9).
Only the data forms are covered here; free-logic constraints belong to #59, preconditions versus
invariants to #11, and constraints declared inside the builder to #12.

## Concepts

- **Condition**: an immutable test `key op expected` with a condition operator (#7).
- **Constraint**: an immutable, named group of conditions that must all hold (logical AND). The
  name is free text ("Has A and B"), shown on graph wires and in logs; it is not a stable ID.
- **Constraint library**: an immutable set of constraints addressed by name, so a method can
  reference "Has A and B" and every use changes with the definition.
- **Unsatisfied condition**: a report entry naming the failed condition, its constraint and the
  value the state held (or that the key was missing).

## Behavior

### Condition

1. A condition holds when its key is present and `current op expected` holds (#7). A missing key
   fails the condition without an error. A present key whose value the operator cannot compare
   (for example `>` on a Bool) raises an error that names the condition. Spec:
   `are_preconditions_satisfied` checks `has_state`, then `check_condition`.
2. Creation validates what it can without a state: the key must not be null, the operator must
   be defined, and an ordering operator (`>`, `<`, `>=`, `<=`) needs a numeric expected value
   (D-C3-2). `=` and `!=` accept any kind.
3. Two conditions are equal when they have the same key (ordinal), the same operator and
   strictly equal expected values. Text uses the spec's symbol and quotes strings: `Ammo > 0`,
   `HasA = true`, `Name = "Bob"`, `Speed <= 2.5`.

### Constraint

4. The name is trimmed and must not be empty or blank. Names are free text, not stable IDs.
5. A constraint may have no conditions; it then always holds. Several conditions may test the
   same key, such as the range `Health > 20` and `Health < 50` (D-C3-1).
6. Evaluating a constraint checks its conditions in declaration order and stops at the first
   that fails, so an error in a later condition is not raised (the spec's loop short-circuits
   the same way).
7. The report of a constraint evaluates every condition, without short-circuit, and lists the
   failing ones in declaration order; an error in any condition is raised, as in the spec's
   `unsatisfied_conditions`. The report is empty, never missing, when everything holds.
8. The builder form `Named(name, define)` creates a builder, calls `define` once and builds the
   constraint from what it added; errors raised by `define` propagate unchanged.

### Condition list builder

9. One method per operator: `Is` (=), `IsNot` (!=), `Greater` (>), `Less` (<),
   `GreaterOrEqual` (>=), `LessOrEqual` (<=), plus adding an existing condition. Each call
   creates its condition at once, so a validation error surfaces at the faulty call, and returns
   the same builder. A snapshot of the list does not change with later additions.

### Evaluating constraint lists

10. A list of constraints holds when every condition of every constraint holds, walking
    constraints and conditions in order and stopping at the first failure. An empty list holds.
    It allocates nothing.
11. The report of a list concatenates the reports of its constraints, in order.
12. The key report maps that list to keys, keeping the first occurrence of each: it is the
    plugin's equivalent of the spec's `unsatisfied_conditions` and what plan violations report
    (#20). Example: constraints `[A: {x = 1, y = 2}, B: {x = 3}]` with state `{y: 2}` give
    `["x"]`; with state `{x: 5, y: 0}` they give `["x", "y"]`.
13. Missing arguments and missing elements are errors, raised when reached.

### Library

14. A library is immutable, compares names ordinally and keeps the order given. Two constraints
    with the same name are rejected even when equal: a library entry is a definition, and
    deduplication happens in the domain (#11). The empty library is a shared immutable instance.

### Performance

15. Evaluating a condition, a constraint and a list of constraints allocates no managed memory;
    the reports allocate their result lists.

### Free logic (forms 5 and 6)

Free logic covers what data cannot express ("has A or has B"). It is plugin-only (no spec counterpart).

16. `Constraint.Custom(name, check)` wraps a lambda `Func<IReadOnlyWorldState, bool>` (form 5); the
   compiler fills `[CallerFilePath]` and `[CallerLineNumber]`, recorded in
   `FreeLogicOrigin.ForLambda(file, line)`. `Constraint.FromClass(logic)` wraps a `ConstraintBase`
   subclass (form 6), reading `logic.Name` once (later changes do not rename it); its origin is
   `FreeLogicOrigin.ForClass(type)`.
17. A free-logic constraint has `IsOpaque = true`, a non-null `Origin` and no conditions; a data
   constraint has `IsOpaque = false`, `Origin = null`, and every other rule here applies unchanged.
18. `FreeLogicOrigin` keeps a null file as `""` and any other path verbatim; `HasSourceLocation` needs a
   file and a positive line. Its text uses only the file name: `lambda at Domain.cs:42`, `lambda
   (source unknown)`, `class Game.Npc.LowHealth`. A negative line is rejected.
19. Evaluation reads `state.Version`, calls the logic with the same state, and reads it again; a change
   means the logic wrote through a cast and throws `InvalidOperationException`. Otherwise the logic's
   result is returned. The logic's own exceptions propagate unchanged.
20. Missing keys are the logic's responsibility: use `TryGetValue` (the indexer throws on a missing
   key), so a missing key fails as data conditions do.
21. List evaluation calls free logic in order and stops at the first failure, adding no allocation of
   its own. A failing free-logic constraint gives exactly one report entry with a null `Condition`,
   `IsOpaque = true` and `IsKeyMissing = false`, printed
   `"<name>: free logic not satisfied (<origin>)"`; it adds no key to `FindUnsatisfiedKeys`. Example:
   `[A: {x = 1}, Has A or B: false]` with `{x: 1}` gives no key and one entry, so a violation caused
   only by free logic has empty `FailedConditionKeys` and non-empty `FailedConditions`.
22. The report entry accepts a null condition only for a free-logic constraint. Every consumer prints
   an opaque entry with its text and never dereferences its condition (log formatting included).
23. Equality: free logic never equals data. Two lambda constraints are equal with equal names, the same
   delegate (same method and target) and equal origins; two class constraints with equal names and
   equal instances (`ConstraintBase.Equals`: same type and name, overridable). So one class used in two
   methods is one library entry, one non-capturing lambda reused is one entry, and two capturing
   lambdas under one name conflict (`Two different constraints named 'Health Below'`): use two names
   or one object. A subclass with configuration fields overrides `Equals` and `GetHashCode`.
24. The builder takes classes directly (`.Condition(new LowHealth())`, `.Invariant(...)`); lambdas use
   the existing `Condition(Constraint)` overload and capture the line of the `Custom` call. A free-logic
   constraint registered with `AddConstraint` resolves by name. `Include` clones it under the qualified
   name with the same logic and origin; keys inside the logic are never rewritten.
25. Free logic has no symbolic form. The graph shows its name, a read-only code preview and an "Open in
    IDE" shortcut (#47); HDDL export drops it and reports a `FreeLogic` loss; the learning features never
    encode it (neither keys nor truth value); the serialized `DomainAsset` (#42) cannot store it.

| Form | Graph | HDDL | Learning |
|---|---|---|---|
| 5 lambda, 6 class | name, code preview, IDE shortcut | no (reported lost) | no |

26. A `Domain` is shared read-only by every agent, so the wrapped delegates and instances are shared:
    they hold no mutable state and never reach the actor, its components or the scene; they see only
    the state passed in. Rule 19 enforces the part that can be checked.

## Errors

- A blank constraint name: `Constraint name must not be empty`.
- A repeated name in a library: `Duplicate constraint name '<name>'`.
- An ordering operator with a non-numeric expected value, at creation:
  `Operator '<sym>' requires a numeric expected value for key '<key>'. Got <Kind>.`
- A value the operator cannot compare, at evaluation: the world value error (#7) prefixed with
  `Condition '<condition>': `.
- An unknown name in a library: `No constraint named '<name>'`.
- Free logic: a null check or class instance; a class with a blank name: `Constraint class '<full type
  name>' has an empty Name`; a negative source line; a constraint that writes the state: `Free-logic
  constraint '<name>' (<origin>) changed the world state; constraints must only read it.`; two
  different free-logic constraints under one name: `Two different constraints named '<name>'`.
- Missing keys, conditions, constraints, definitions or states, and undefined operators, are
  programming errors.

## Divergences

- [D-C3-1](divergences.md): several conditions may test the same key.
- [D-C3-2](divergences.md): an ordering operator with a non-numeric expected value is rejected at
  creation.
- [D-C24-1](divergences.md): constraints may be free logic.
- [D-C24-2](divergences.md): a failing free-logic constraint is reported without a key.

## Engine notes

### Unity

- Types live in `HtnGraph.Conditions`: `Condition`, `Constraint` (with `Constraint.Named`),
  `ConditionListBuilder`, `UnsatisfiedCondition` (a struct; `Actual` is `WorldValue?`, null when
  the key was missing), `ConstraintEvaluation` (`AreSatisfied`, `FindUnsatisfied`,
  `FindUnsatisfiedKeys`) and `ConstraintLibrary` (`Empty`, `TryGet`, `Get`).
- Kind errors throw `HtnGraph.WorldValueException`; a blank name or a duplicate library name
  throws `ArgumentException`; an unknown library name throws `KeyNotFoundException`; null
  arguments throw `ArgumentNullException`; an undefined operator throws
  `ArgumentOutOfRangeException`.

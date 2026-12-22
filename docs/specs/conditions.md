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

## Errors

- A blank constraint name: `Constraint name must not be empty`.
- A repeated name in a library: `Duplicate constraint name '<name>'`.
- An ordering operator with a non-numeric expected value, at creation:
  `Operator '<sym>' requires a numeric expected value for key '<key>'. Got <Kind>.`
- A value the operator cannot compare, at evaluation: the world value error (#7) prefixed with
  `Condition '<condition>': `.
- An unknown name in a library: `No constraint named '<name>'`.
- Missing keys, conditions, constraints, definitions or states, and undefined operators, are
  programming errors.

## Divergences

- [D-C3-1](divergences.md): several conditions may test the same key.
- [D-C3-2](divergences.md): an ordering operator with a non-numeric expected value is rejected at
  creation.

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

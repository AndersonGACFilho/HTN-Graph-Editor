# Effects

## Scope

Effects (a world state key, an operator and a value), the `Default` used when the key is missing,
named effect sets and when they apply, and the library that addresses them by name (#10). Only
the data forms are covered; free-logic effects belong to #59, choosing the sets of a primitive to
#11, and applying them to the blackboard on success to #22.

## Concepts

- **Effect**: an immutable change of one key with an effect operator (#7), an operand and an
  optional `Default`.
- **Default**: the value an effect starts from when its key is missing (D-C4-1).
- **Effect set**: an immutable, named group of effects applied in order, with a type: plan-only
  (the planner's simulated state) or plan-and-execute (also the agent's blackboard when the action
  succeeds) (D-C4-4).
- **Effect library**: an immutable set of effect sets addressed by name.

## Behavior

### Creating an effect

1. The key must not be null and the operator must be defined.
2. `=` accepts an operand of any kind and takes no Default (it never reads the current value).
3. Arithmetic operators (`+`, `-`, `*`, `/`, `%`, `**`, `//`) need a numeric operand and, when
   given, a numeric Default. `/`, `%` and `//` with a zero operand are rejected: every application
   would fail.
4. `not` ignores its operand; a Default, when given, must be a Bool.
5. Rules 2–4 report at creation what the spec reports only when the effect is applied (D-C4-2).

### Applying an effect

6. `=` writes the operand, whether or not the key exists. Every other operator reads the current
   value when the key is present, otherwise the Default when declared, otherwise fails with a
   missing-key error; the new value is `current op operand` (#7), written with the state's only
   write operation. If the operation fails, nothing is written.
7. A present key always wins over the Default:
   - `Ammo + -1 (default 10)` on `{}` gives `{Ammo: 9}`; on `{Ammo: 3}` gives `{Ammo: 2}`.
   - `Ammo + -1` without a Default on `{}` fails (spec: `ValueError`).
   - `not WeaponReady (default true)` on `{}` gives `{WeaponReady: false}`.
   - `Ammo + 1` on `{Ammo: true}` fails (a Bool is not a number).
8. Writing goes through the state's single write operation, so an effect applied inside a trial
   (#8) is rolled back with it.

### Effect sets

9. A set applies its effects in declaration order, each reading the state the previous one left.
   It is not atomic: if the second effect fails, the first stays written, as in the spec. Callers
   that need atomicity apply it inside a trial (the planner does, #16).
10. Several effects may target the same key and apply in sequence (`x + 1` then `x * 2` on
    `{x: 1}` gives `{x: 4}`) (D-C4-3).
11. The name is trimmed and must not be blank; a set may have no effects. A plan-and-execute set
    applies at execution; a plan-only set does not.
12. The builder form `Named(name, type, define)` creates a builder, calls `define` once and builds
    the set from what it added; errors raised by `define` propagate.

### Effect list builder

13. One method per operator: `Set`, `Add`, `Subtract`, `Multiply`, `Divide`, `Modulo`, `Power`,
    `FloorDivide` (each with an optional Default except `Set`) and `Not` (optional Default), plus
    adding an existing effect. Each call creates its effect at once, so a creation error surfaces
    at the faulty call; a snapshot does not change with later additions. The design's shorthand
    (`Effects.Named`, `Sub`, `Mul`, `Div`, `Mod`, `Pow`, `FloorDiv`) is spelled out to avoid an
    ambiguous `Effects` class and to match the operator names.

### Library

14. An effect library mirrors the constraint library (conditions.md rule 14): immutable, ordinal
    names, order kept, repeated names rejected even when equal, a shared immutable empty library.

### Text and performance

15. Text: `HasC = true`, `Ammo - 1`, `Ammo - 1 (default 10)`, `not WeaponReady`, `Gold // 2`, with
    the spec's symbols and strings in double quotes.
16. Applying an effect to an existing numeric or Bool key allocates no managed memory.

### Free logic (forms 5 and 6)

17. `EffectSet.Custom(name, type, apply)` wraps a lambda `Action<WorldState>` (form 5) with the caller's
   file and line; `EffectSet.FromClass(logic)` wraps an `EffectBase` subclass (form 6), reading its
   `Name` and `Type` once. An undefined type is rejected.
18. A free-logic set has `IsOpaque = true`, a non-null `Origin` and no effects.
19. Application reads `state.TrialDepth`, calls the logic with the same state and reads it again; a
   change throws `InvalidOperationException` ("changed the trial depth from <before> to <after>").
   Writes go through `WorldState.Set`, so they are logged in an open trial and roll back with it, as
   data effects do. Application is not atomic: writes before an exception stay until the caller's
   trial rolls back, and the exception propagates unchanged.
20. Primitives apply free-logic sets with the data sets in declaration order when planning, and those
   of type `PlanAndExecute` at execution, so the vector cost (#30) measures them with no extra work.
21. Equality, builder (`.Effect(new Heal())`), `Include` cloning, sharing and the consumers that encode
   data follow the constraint rules of [conditions.md](conditions.md) ("Free logic"), with `Type` also
   compared.

## Errors

- A missing key without a Default:
  `Cannot apply operator '<sym>' to missing world state key '<key>' without a Default.`
- At creation: `Operator '<sym>' requires a numeric value for key '<key>'. Got <Kind>.`,
  `Operator 'not' requires a Bool default for key '<key>'. Got <Kind>.`,
  `Operator '=' does not use a Default (key '<key>').`,
  `Operator '<sym>' on key '<key>' would divide by zero.`
- At application: the world value error (#7) prefixed with `Effect '<effect>': `; division by
  zero and overflow propagate from the operation.
- A blank set name: `Effect set name must not be empty`; a repeated name in a library:
  `Duplicate effect set name '<name>'`; an unknown name: `No effect set named '<name>'`.
- Missing arguments and undefined operators or types are programming errors.
- Free logic: a null apply or class instance; a class with a blank name: `Effect set class '<full type
  name>' has an empty Name`; an undefined type (argument or `logic.Type`); a set that opens or closes a
  trial: `Free-logic effect set '<name>' (<origin>) changed the trial depth from <before> to <after>;
  effects must not open or close trials.` User exceptions propagate unchanged.

## Divergences

- [D-C4-1](divergences.md): an effect may declare a Default for a missing key.
- [D-C4-2](divergences.md): kind errors, `=` with a Default and division by a constant zero are
  rejected at creation.
- [D-C4-3](divergences.md): several effects may target the same key.
- [D-C4-4](divergences.md): effect sets have a type (plan-only or plan-and-execute).
- [D-C24-1](divergences.md): effect sets may be free logic.

## Engine notes

### Unity

- Types live in `HtnGraph.Effects`: `EffectType`, `Effect` (`Default` is `WorldValue?`),
  `EffectSet` (with `EffectSet.Named` and `AppliesAtExecution`), `EffectListBuilder` and
  `EffectLibrary`. The missing-key error is `HtnGraph.MissingWorldKeyException` (with `Key` and
  `Operator`).
- Creation errors throw `HtnGraph.WorldValueException` or `ArgumentException`; application kind
  errors throw `WorldValueException`; division by zero and overflow throw
  `DivideByZeroException` and `OverflowException`; an unknown library name throws
  `KeyNotFoundException`; null arguments throw `ArgumentNullException`; undefined enums throw
  `ArgumentOutOfRangeException`.
- The builder's Default parameter is named `@default`:
  `EffectSet.Named("Shoot", EffectType.PlanAndExecute, e => e.Add("Ammo", -1, @default: 10))`.

# World

## Scope

World values: the tagged value stored under each world state key, and the two operations every
condition and effect reduces to, comparing a value with an expected one and combining a value
with an operand (#7). The world state: each agent's map from keys to values, with an undo log
for the nested trials the planner simulates in (#8).

## Concepts

- **World value**: an immutable value of one of four kinds: Bool, Int (64-bit signed integer),
  Float (IEEE 754 double) or String (non-null, compared ordinally). Bool is never a number.
- **Condition operators**: `=`, `!=`, `>`, `<`, `>=`, `<=`.
- **Effect operators**: `=` (set), `+`, `-`, `*`, `/`, `%`, `**`, `//`, `not`.
- **Compare**: evaluates `current op expected` (spec `check_condition`).
- **Apply**: returns the result of `current op operand` (spec `apply_effect`).
- **World state**: a map from string keys to world values, written only through `Set`.
- **Trial**: a nested scope over a world state whose writes are rolled back when it closes
  uncommitted (spec `WorldState.trial`).
- **Version**: a counter of changes, the cheap dirty flag an agent checks before revalidating.

## Behavior

### Representation

1. A world value holds a kind and one payload, without boxing. The default value is Bool
   `false`.
2. A single-precision float converts to Float through widening, so `0.1f` becomes
   `0.10000000149011612`; the double `0.1` must be written as such.
3. There is no null value; a missing key is expressed by absence (#8). See D-C1-4.

### Symbols

4. Operators map exactly to the spec's symbols: conditions `=` `!=` `>` `<` `>=` `<=`; effects
   `=` `+` `-` `*` `/` `%` `**` `//` `not`. Mapping an operator outside the enum fails; parsing
   anything else, `null` included, returns false.

### Compare

5. `=`: Bool vs Bool compares booleans; Int vs Int compares integers; Float vs Float uses IEEE
   equality (NaN equals nothing, `0.0` equals `-0.0`); Int vs Float compares exactly (rule 8),
   never by converting the integer to a double; String vs String compares ordinally. Every
   other pair is false without an error (D-C1-1).
6. `!=` is the negation of `=`, so NaN `!=` NaN is true, as in the spec.
7. `>`, `<`, `>=`, `<=` require two numbers (Int or Float) and fail otherwise. Int vs Int
   compares integers, Float vs Float uses IEEE ordering (any comparison with NaN is false), Int
   vs Float uses rule 8.
8. Exact ordering of an integer `a` against a double `b`:
   1. `b` is NaN: unordered (every ordering operator false, `=` false).
   2. `b >= 2^63` (includes +infinity): `a` is less.
   3. `b < -2^63` (includes -infinity): `a` is greater.
   4. Otherwise with `f = floor(b)`: `a < f` is less; `a > f` is greater; when `a == f`, `a` is
      less if `b > f`, else equal.

   `9007199254740993 = 9007199254740992.0` is false, as in Python. Float vs Int reverses the
   result.
9. An operator outside the enum fails.

### Apply

10. `=` returns the operand unchanged, of any kind.
11. `not` requires a Bool current value and returns its negation; the operand is ignored.
12. Arithmetic operators (`+`, `-`, `*`, `/`, `%`, `**`, `//`) require two numbers; Bool and
    String fail, and this check comes before any zero check. The result is Int when both values
    are Int and the operator is not `/` (and, for `**`, the exponent is non-negative); otherwise
    Float. A mixed Int and Float converts the Int to a double.
13. `+`, `-`, `*` on two Ints fail on 64-bit overflow (D-C1-2). On Floats they follow IEEE
    without errors (`1e308 * 10` is +infinity).
14. `/` fails on a zero operand (`0`, `0.0` or `-0.0`). The result is always Float: `7 / 2` is
    `3.5`, `4 / 2` is `2.0`. Ints beyond 2^53 may differ from Python in the last bit (D-C1-5).
15. `%` fails on a zero operand; the result takes the sign of the divisor, as in Python:
    `-7 % 3 = 2`, `7 % -3 = -2`, `-7.5 % 2 = 0.5`, `7.5 % -2 = -0.5`, `0.0 % -2.0 = -0.0`.
    An Int modulo `-1` is `0`.
16. `//` fails on a zero operand and rounds down: `7 // 2 = 3`, `-7 // 2 = -4`,
    `7 // -2 = -4`; the smallest Int `// -1` overflows. On Floats it follows CPython's
    `float_floor_div`: `7.5 // 2 = 3.0`, `-7.5 // 2 = -4.0`, `7 // 2.0 = 3.0`.
17. `**`:
    - Int base and non-negative Int exponent: Int, failing on overflow; `0 ** 0 = 1`.
    - Int base and negative Int exponent: computed as Float (`2 ** -1 = 0.5`).
    - With any Float, in this order: exponent `0` gives `1.0` (even for a NaN base); base `1`
      gives `1.0` (even for a NaN exponent); base `-1` with an infinite exponent gives `1.0`;
      base `0` with a negative exponent fails (division by zero); a negative finite base with a
      finite non-integral exponent fails (D-C1-3); otherwise the IEEE power, failing when it is
      infinite for finite inputs.
18. An operator outside the enum fails.

### Equality, hashing, text

19. Strict equality (used by collections and tests, distinct from `=`): same kind and same
    payload; Float payloads are equal when both are NaN or both are zero of either sign. `1`
    and `1.0` are not strictly equal although `1 = 1.0` holds.
20. The hash is consistent with strict equality: both zeros hash alike, and every NaN hashes
    alike.
21. Reading a payload of the wrong kind fails with `Expected <Kind> but the value is <Kind>.`
22. Text is culture-invariant: `true`/`false`; Int digits; the raw string; Float in round-trip
    form with `.0` appended to integral values (`2.0`, `0.5`), and `NaN`, `Infinity`,
    `-Infinity`.

### Performance and determinism

23. Compare and Apply allocate no managed memory for Bool, Int and Float values, nor for `=` with
    any value; only error paths allocate.
24. Results do not depend on the thread culture or the platform.

### World state and trials

25. Keys are compared ordinally (case-sensitive, culture-independent). Any non-null string is a
    valid key, the empty string included, as in the spec.
26. Values are world values; absent always means the key is not in the map. "Contains" is the
    spec's `has_state`; "try get" replaces `get_state` returning `None`.
27. There is no remove operation, as in the spec: a key disappears only when a trial rolls back
    the write that created it.
28. Beginning a trial pushes a frame (id, checkpoint at the current log length, not committed)
    and returns a handle bound to the state and the frame id. Ids are never reused, so a stale
    handle is recognized.
29. While a trial is open, every write first logs (key, previous value, whether the key
    existed), even when the value is unchanged. With no open trial, writes are not logged.
30. Commit marks a frame committed; it works on any open trial, not only the innermost, and may
    be repeated. Committing a closed trial or an empty handle fails.
31. Closing a trial: on a closed trial or an empty handle, nothing happens; on an open trial
    that is not the innermost, it fails and changes nothing; on the innermost trial, the frame is
    popped and, unless committed, the log entries above its checkpoint are undone newest first
    (restoring the previous value, or removing a key that did not exist). When no trial remains
    open, the log is cleared.
32. A committed trial keeps its log entries, so an enclosing trial that rolls back undoes them
    too:

```text
state {a: 1}
outer = begin trial
  set a = 2
  inner = begin trial
    set b = true
    commit inner; close inner        -> {a: 2, b: true}
  close outer (not committed)        -> {a: 1}   (b removed, a restored)
```

    Writing the same key twice inside a trial and rolling back restores the value from before
    the trial.
33. An error raised inside a trial scope rolls the trial back when the scope unwinds (spec:
    rollback "including when an exception is raised").
34. Version starts at 0. Every write increments it by 1, logged or not, even with an unchanged
    value. A rollback that undoes at least one entry increments it by 1 (once per rollback).
    Commit, begin and a rollback with nothing to undo leave it unchanged.
35. A copy has the same entries, no open trial, an empty log and Version 0. A copy taken during a
    trial holds the current, uncommitted contents. Later writes to either never affect the other.
36. Listing the entries returns a new list ordered by key (ordinal); it is meant for logs, tools
    and tests, not hot paths.
37. Content equality: the same count, and every key present in the other state with a strictly
    equal value (rule 19). Comparing with nothing is false.
38. Text is `WorldState(a: 1, b: true)` with keys in ordinal order and values as in rule 22; an
    empty state is `WorldState()`.
39. Creating a state from entries writes them in order with no trial open, so nothing is logged
    and Version equals the number of entries; a repeated key fails.
40. After warm-up, beginning a trial, writing an existing key, committing and closing allocate no
    managed memory; the open and committed flags live in the state's frame stack, so copies of a
    handle behave identically.
41. A world state is not thread-safe; each instance belongs to one agent or one planning call.
42. No static mutable state.

## Errors

- Kind errors, modeled on the spec's messages:
  - ordering and arithmetic: `Operator '<sym>' requires numeric values. Got <KindA> and <KindB>.`
  - not: `Operator 'not' requires a Bool value. Got <Kind>.`
  - complex power: `Operator '**' has no real result for base <a> and exponent <b>.`
- Division by zero: `Cannot divide by zero`, `Cannot modulo by zero`,
  `Cannot floor-divide by zero`, `Cannot raise zero to a negative power`.
- Overflow: `Operator '<sym>' overflows a 64-bit integer: <a> <sym> <b>.` or
  `Operator '**' overflows a double: <a> ** <b>.`
- A null string value, an operator outside its enum, and reading a payload of the wrong kind
  are programming errors.

The spec raises `ValueError` for kind errors and division by zero and `ZeroDivisionError` for
`0 ** -1`; the plugin fails in the same cases with the errors above.

- Reading an absent key directly: `World state has no key '<key>'`.
- A repeated key when creating a state from entries: `Duplicate world state key '<key>'`.
- Committing a closed trial: `The trial is not open`.
- Closing a trial that is not the innermost: `Trials must be disposed in reverse order of
  creation`.
- A null key is a programming error.

## Divergences

- [D-C1-1](divergences.md): a Bool never equals a number.
- [D-C1-2](divergences.md): Int is 64-bit and overflows.
- [D-C1-3](divergences.md): no complex result for a negative base with a fractional exponent.
- [D-C1-4](divergences.md): no null value.
- [D-C1-5](divergences.md): Int division beyond 2^53 may differ in the last bit.
- [D-U4-1](divergences.md): in Unreal, keys are `FName` and compare case-insensitively.
- [D-U4-2](divergences.md): in Unreal, the empty key is not representable.

## Engine notes

### Unity

- `HtnGraph.World.WorldValue` is a `readonly struct` with a `WorldValueKind`, a `long` payload
  (Bool as 0/1, Int as the value, Float through `BitConverter.DoubleToInt64Bits`) and a `string`
  field; `WorldValue.Compare` and `WorldValue.Apply` are its static entry points.
- `ConditionOperator` lives in `HtnGraph.Conditions`, `EffectOperator` in `HtnGraph.Effects`,
  `OperatorSymbols` in `HtnGraph.World`.
- Kind errors throw `HtnGraph.WorldValueException`; division by zero throws
  `System.DivideByZeroException`; overflow throws `System.OverflowException`; a null string
  throws `ArgumentNullException`; an operator outside its enum throws
  `ArgumentOutOfRangeException`; a wrong-kind accessor throws `InvalidOperationException`.
- No `==` or `!=` operators are declared, so strict equality (`Equals`) and the `=` operator
  (`Compare`) are never confused.
- The no-allocation rule is checked with `Is.Not.AllocatingGCMemory()` from
  `UnityEngine.TestTools.Constraints`.
- `IReadOnlyWorldState` is the read interface; `WorldState` is the mutable state. A trial is a
  `TrialScope` struct from `WorldState.BeginTrial()`, used with `using`; `Commit()` keeps its
  writes and `Dispose()` closes it. `WorldState.TrialDepth` counts the open trials.
- An absent key read through the indexer throws `KeyNotFoundException`; a duplicate key in the
  entries constructor throws `ArgumentException`; trial misuse throws
  `InvalidOperationException`; a null key throws `ArgumentNullException`.
- `GetEntries` and `ToString` list keys in ordinal order where the spec prints insertion order,
  which affects text only.

### Native

The native core (`native/core`, namespace `htn`, [native](native.md)) implements rules 1 to 42 with
the same results and messages as the C# core (#60); `HtnGraph.Tests.Native.WorldValueParityTests`
evaluates every worked example of rules 8 and 12 to 17, and the Float texts of rule 22, in both
cores through the Unity adapter.

- **Types.** `htn::Value` (kind `htn::ValueKind`, one 64-bit payload: Bool 0/1, Int, the Float's
  bits, a String's interned id), `htn::ConditionOp`, `htn::EffectOp`, `htn::to_symbol` /
  `htn::try_parse_condition` / `htn::try_parse_effect` (rule 4; an operator outside the enum has an
  empty symbol), `htn::compare_values` and `htn::apply_operator` (Compare and Apply),
  `Value::strict_equals` and `Value::hash` (rules 19 and 20), `htn::WorldState` and the RAII
  `htn::Trial`.
- **Errors.** Nothing throws: a failure is an `htn::Status` (`Type` for the kind errors and the
  complex power, `DivideByZero`, `Overflow`, `Argument` for a repeated entry key or an operator
  outside the enum, `InvalidOperation` for trial misuse) plus an `ErrorInfo` whose `message` the
  core formats with the exact text of Errors above. Adapters map the status to their error type and
  keep the message. Trial misuse (rules 30 and 31) is reported, not a programming error: committing
  a closed trial or trial id 0 returns `InvalidOperation` (`The trial is not open`), closing a trial
  that is not the innermost returns `InvalidOperation` (`Trials must be disposed in reverse order of
  creation`) and changes nothing. A `Trial` closed out of order by its destructor stays open.
- **Keys.** A key is interned once, while the domain is built, as a dense id; a state has one slot
  per domain key. Any UTF-8 text is a key, the empty one included, and keys compare byte for byte, so
  keys differing in case are distinct (rule 25). Entries and text order keys as C#'s ordinal
  comparison does (UTF-16 code units: characters above U+FFFF sort before U+E000 to U+FFFF).
- **Strings.** A domain interns its String literals while it is built (ids `0..N-1`). A state
  interns any other text it receives into its own append-only overflow pool (ids `N` and up),
  looking in the domain first, so equal text has equal id within a state and String `=` is id
  equality; content equality and text compare overflow strings by text. Text is UTF-8, compared
  byte for byte, which gives the same equality as C#'s ordinal comparison.
- **Copies.** `WorldState::assign` copies values and the overflow pool into an existing state of
  the same domain, reusing its capacity, so the planner's per-plan copy does not allocate after
  warm-up (native tests count `operator new`); the copy has no open trial, an empty log and version
  0 (rule 35).
- **Float text (rule 22).** The C# core's `ToString("R", InvariantCulture)` on Unity's runtime
  (Mono class libraries) writes 15 significant digits when they read back as the same double, else
  17, rounding half away from zero, with an exponent form (`1E+15`, `1E-05`, at least two exponent
  digits) when the decimal point falls after the precision or four or more places before the first
  digit; both zeros print `0`. The native core reproduces that rule with exact arithmetic
  (`std::to_chars`), independent of the process locale, so `1.0 / 3.0` prints
  `0.33333333333333331` in both cores. Mono's own formatting and parsing are not correctly
  rounded: for about 1 double in 2,800 (145 of 399,953 sampled across all magnitudes, among them
  `822.20711`) Mono decides that the 15-digit text does not read back and prints 17 digits
  (`822.20710999999994`) where the native core prints 15 (`822.20711`), or the reverse; both texts
  read back as the same double. This affects text only (messages of `**` errors and state text),
  never a value or a comparison.
- **Allocation.** Compare and Apply on numbers, `begin_trial`, `set` on an existing key,
  `commit_trial` and `close_trial` allocate nothing after warm-up (rules 23 and 40), checked by
  counting `operator new` in the native test binary. Error paths allocate their message.

### Unreal

The Unreal adapter (`HtnGraphCore`, #150, [unreal](unreal.md) rules 10 to 18) runs these rules in the
native core; only the types and the error form are Unreal's.

- `FHtnWorldValue` (`EHtnWorldValueKind`) holds Bool, Int (`int64`), Float (`double`) or String
  (`FString`); `Compare`, `Apply`, `StrictEquals` and `ToString` call the native core, so results,
  messages and Float texts equal the C# core's. `EHtnConditionOperator`, `EHtnEffectOperator` and
  `FHtnOperatorSymbols` mirror the core's operators.
- Failures return `FHtnError` in `THtnResult<T>` (`WorldValue`, `DivideByZero`, `Overflow`,
  `InvalidArgument`, `InvalidOperation` for trial misuse) with the core's message; a wrong-kind
  accessor and a `NAME_None` key are `checkf`.
- `FHtnNativeWorldState` is move-only (`Copy()` copies); a trial is an `FHtnNativeTrialScope` whose
  destructor closes it, and `Commit`/`Close` return the core's trial errors.
- Keys are `FName`: they compare case-insensitively, so `HasA` and `hasa` are one key
  ([D-U4-1](divergences.md)), and the empty key is not representable ([D-U4-2](divergences.md)).
  `ToString` orders keys by the text the core holds (the spelling interned first).

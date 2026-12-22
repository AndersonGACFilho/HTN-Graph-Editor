# World

## Scope

World values: the tagged value stored under each world state key, and the two operations every
condition and effect reduces to, comparing a value with an expected one and combining a value
with an operand (#7). World state storage, missing keys and trials are added by #8.

## Concepts

- **World value**: an immutable value of one of four kinds: Bool, Int (64-bit signed integer),
  Float (IEEE 754 double) or String (non-null, compared ordinally). Bool is never a number.
- **Condition operators**: `=`, `!=`, `>`, `<`, `>=`, `<=`.
- **Effect operators**: `=` (set), `+`, `-`, `*`, `/`, `%`, `**`, `//`, `not`.
- **Compare**: evaluates `current op expected` (spec `check_condition`).
- **Apply**: returns the result of `current op operand` (spec `apply_effect`).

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

## Divergences

- [D-C1-1](divergences.md): a Bool never equals a number.
- [D-C1-2](divergences.md): Int is 64-bit and overflows.
- [D-C1-3](divergences.md): no complex result for a negative base with a fractional exponent.
- [D-C1-4](divergences.md): no null value.
- [D-C1-5](divergences.md): Int division beyond 2^53 may differ in the last bit.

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

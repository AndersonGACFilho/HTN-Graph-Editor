# Divergences from the executable spec

Every row is a deliberate difference between the plugin and the executable spec (the Python
planner of htn-morl-agent). A row is added by the pull request that implements the divergence.

IDs are `D-<track><n>-<k>`: track `C` for the C# plugin (Unity and Godot) or `U` for the Unreal
port; `<n>` is the ordinal of the spec in that track (`C1` is #7, `C2` is #8, ..., `C24` is #59;
`U1` is #56, `U4` is #60, see #5 for the full `U` table); `<k>` numbers the divergences within
that spec, starting at 1. The issue that introduces a divergence assigns its ID; IDs are never
renumbered or reused. A divergence that applies to both tracks is listed once, under the track
that introduced it.

| ID | Area | Spec behavior | Plugin behavior | Reason | Issue |
|---|---|---|---|---|---|
| D-C1-1 | World | `True == 1` and `False == 0.0` are true. | A Bool never equals an Int or Float; `=` is false. | A boolean flag compared with a number is a domain bug. | [#7](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/7) |
| D-C1-2 | World | Ints are unbounded. | Int is 64-bit; `+`, `-`, `*`, `**` and `//` overflow throws. | Game state values never approach 2^63. | [#7](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/7) |
| D-C1-3 | World | A negative base with a fractional exponent gives a complex number. | It fails with a kind error. | No later operation accepts a complex number. | [#7](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/7) |
| D-C1-4 | World | `None` can be stored and comparing it raises. | There is no null value; missing keys are absent. | Absence already expresses a missing fact (#8). | [#7](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/7) |
| D-C1-5 | World | Int `/` Int is correctly rounded. | Ints beyond 2^53 are converted to doubles first and may differ in the last bit. | Exact division of huge integers is out of scope for game state. | [#7](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/7) |
| D-C3-1 | Conditions | A dictionary holds at most one condition per key. | A constraint may hold several conditions on the same key (for example a range). | Ranges such as 20 < Health < 50 are common in game rules; conformance fixtures never use it. | [#9](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/9) |
| D-C3-2 | Conditions | An ordering operator with a non-numeric expected value raises only when evaluated against a present key. | It is rejected when the condition is created. | The error is known without a state; failing early points at the faulty definition. | [#9](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/9) |
| D-C4-1 | Effects | No Default: every operator but `=` on a missing key raises. | An effect may declare a Default used as the current value of a missing key; without one, the plugin raises as the spec does. | Counters such as Ammo can start without seeding every key. Whether a missing Default should be a validator error is an open design decision. | [#10](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/10) |
| D-C4-2 | Effects | Kind errors of the operand, `=` with a default (not representable) and division by a constant zero fail only when applied. | They are rejected when the effect is created. | The errors are known without a state; failing early points at the faulty definition. | [#10](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/10) |
| D-C4-3 | Effects | A dictionary holds at most one effect per key. | An effect set may hold several effects on the same key, applied in order. | Sequences such as add then multiply are natural in data; conformance fixtures never use it. | [#10](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/10) |
| D-C4-4 | Effects | Every effect is plan-only; the blackboard changes only through sensors. | Effect sets are PlanOnly or PlanAndExecute; PlanAndExecute sets also apply to the blackboard when the action succeeds. | Games without sensors for every fact need actions to update the blackboard; conformance fixtures use PlanOnly everywhere. | [#10](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/10) |
| D-C5-1 | Domain | Method IDs are `namespace.method` only. | Task and method IDs may be qualified with `/` (`combat/attack.shoot`). | Included domains (#12) need qualified names to avoid clashes. | [#11](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/11) |
| D-C5-2 | Domain | Compound and primitive tasks are identified by name only. | Tasks have a stable ID and a display name. | Renaming must not break references; conformance fixtures use the spec's names as IDs. | [#11](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/11) |
| D-C5-3 | Domain | Duplicate method IDs are refused only within one compound. | Method IDs are unique across the domain; compound and primitive IDs are unique per kind. | Plans, records and the debugger address methods by ID alone. | [#11](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/11) |
| D-C5-4 | Domain | A precondition and an invariant on the same key are merged and the invariant wins. | Both are evaluated. | A list cannot merge by key without losing conditions; the validator warns about the case (#13). | [#11](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/11) |
| D-C5-5 | Domain | The planner silently fails a branch with an unknown task type. | A subtask of an unsupported type is rejected when the method is created. | A silent failure hides a programming error. | [#11](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/11) |
| D-C7-1 | Domain | Validation checks only the method ID format and duplicate method IDs within one compound. | A validator reports primitives without or with unregistered actions, method ID prefixes, keys shared by preconditions and invariants, methods without subtasks, invariants written in their own subtree and unguarded recursion. | The design's graph validation table; designers need these findings before running the game. | [#13](https://github.com/AndersonGACFilho/HTN-Graph-Editor/issues/13) |

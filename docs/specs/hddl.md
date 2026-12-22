# HDDL

## Scope

Export of a Domain, and of a problem (roots and initial state), as HDDL (#37): the exchange format
between the plugin's engines and research planners. The format follows Höller et al., "HDDL – A
Language to Describe Hierarchical Planning Problems" (arXiv:1911.05499). HDDL carries only the
symbolic part of a domain, so an export reports what it lost and can preserve it in structured
comments for the plugin's importer. Import comes with #38.

## Concepts

- **Fragment**: the STRIPS part of HDDL (language level 1): no types, no parameters (every
  `:parameters ()` is empty), no numeric fluents.
- **Name map**: plugin ids and world-state keys mapped to valid HDDL names.
- **Loss**: one item an export could not express, with its kind, the element id or key, a
  human-readable detail and whether a structured comment preserves it.
- **Structured comment**: a `; @htn {json}` line before an element, read back by the plugin's
  importer; other HDDL tools ignore it as a comment.
- **Digest**: the lowercase hex SHA-256 of an element's S-expression as written, so the importer can
  tell an element edited by hand after export.

## Behavior

### Validation

1. `ExportDomain` runs the domain validator first. Any Error other than an action binding
   (Primitive without action, unregistered action id) fails the export: `Succeeded` is false, the
   text is empty and the validation report is returned. Action-binding errors do not block export,
   because actions never travel in HDDL.

### Names

2. World-state keys become predicates, Compound ids task names, Primitive ids action names: lower
   case (invariant culture), `.` becomes `-`, any other character outside `[a-z0-9_-]` becomes `_`,
   and `x` is prefixed when the first character is not a letter. Method ids `compound.method` become
   `compound-method` by the same rules.
3. Names that collide after mapping (keys `HasA` and `hasa`) get `-2`, `-3`… in first-appearance
   order. Every changed name adds a `Renamed` loss; every Compound, Method or Primitive whose display
   name differs from its id adds a `DisplayName` loss. The domain name maps by the same rules.

### Domain text

4. Order: `(define (domain …)`, `:requirements`, `:predicates` (one per line, sorted ordinally by
   HDDL name; `(:predicates)` when there is none), the `:task` declarations in the Domain's Compound
   order, every Compound's Methods in Compound order and port order, then the `:action` definitions
   sorted ordinally by HDDL name (see Divergences).
5. Requirements: `:htn` always; `:htn-method-prec` when a Method has a precondition;
   `:negative-preconditions` when a written precondition contains `not`.
6. Conditions: on a `Bool` value, `Equal true` and `NotEqual false` write `(k)`, `Equal false` and
   `NotEqual true` write `(not (k))`. Any other condition is omitted and adds a
   `NonBooleanCondition` loss. A Method's precondition is its preconditions followed by its
   invariants, in declaration order, inside `(and …)` even for one literal; each invariant adds an
   `InvariantAsPrecondition` loss. No literal left: no `:precondition` clause. Each named constraint
   used adds one `Grouping` loss.
7. Effects: `Set true` writes `(k)`, `Set false` writes `(not (k))`; a `Set` of another kind adds
   `NonBooleanEffect`, an arithmetic operator `ArithmeticEffect`, `Not` `NotEffect`, all omitted.
   The effects of every set, both types, are written in declaration order inside `(and …)`; each
   set adds an `EffectType` loss and a `Grouping` loss. No literal left: no `:effect` clause.
8. `(:task {name} :parameters ())`. `(:method {name} :parameters () :task ({compound})
   [:precondition …] :ordered-subtasks (and ({subtask}) …))`: Methods are totally ordered, so the
   export always uses `:ordered-subtasks` without subtask ids, and a Method without subtasks has no
   task-network clause. A Compound subtask references its task, a Primitive its action. The Behavior
   tag adds a `BehaviorTag` loss; every Primitive adds an `ActionBinding` loss.
9. Formatting: two-space indentation, one clause per line, LF endings, final newline. Equal inputs
   give byte-identical text.

### Structured comments

10. With `WriteStructuredComments` (the default):
    - the first line is `; @htn-graph format=1`;
    - before `(:predicates`: `; @htn {"element":"predicates","keys":{"{hddl}":"{key}",…}}`;
    - before each `:task`, `:method` and `:action`, one line `; @htn {json}` with `element`
      (`task`, `method`, `action`), `hddl`, `id`, `name` and `digest`; tasks add `behavior`;
      methods add `preconditions` and `invariants` as arrays of constraints
      `{"name":…,"conditions":[{"key":…,"op":"GreaterOrEqual","value":{"kind":"Int","value":3}}]}`;
      actions add `actionId` (null when none), `preconditions` and `effectSets`
      `{"name":…,"type":"PlanOnly","effects":[{"key":…,"op":"Add","value":{…},"default":{…}|null}]}`.
11. `digest` hashes the element from its opening parenthesis to its closing one, LF endings, as
    written. Every loss a comment carries is marked `PreservedInComments`. An inline (lambda) action
    is recorded by its id only.

### Problem text

12. `(define (problem {name}) (:domain {domain}) (:htn :parameters () :ordered-subtasks (and
    ({root}) …)) (:init {literal}*))`, with names from the domain's name map. `:init` lists `(k)` for
    every key whose value is `Bool true`, sorted by HDDL name; false facts are omitted (HDDL is
    closed-world); each non-boolean fact adds a `NonBooleanFact` loss, preserved in a
    `; @htn {"element":"init","facts":[…]}` comment before `(:init` when comments are on. No `:goal`.

### Missing keys

13. In the plugin a missing key fails every condition; in HDDL an absent fact is false. So `(not (k))`
    also holds in HDDL where the plugin would fail. Problem import (#38) sets every declared predicate
    absent from `:init` to `false` to align the two.

### Example

The guideline's builder example (Compound `get_c` with Methods `has_a_and_b` and `fetch_a_and_b`,
Primitives `acquire_a`, `acquire_b`, `acquire_c`), comments off:

```lisp
(define (domain mydomain)
  (:requirements :htn :htn-method-prec :negative-preconditions)
  (:predicates
    (hasa)
    (hasb)
    (hasc))
  (:task get_c :parameters ())
  (:method get_c-has_a_and_b
    :parameters ()
    :task (get_c)
    :precondition (and (hasa) (hasb) (not (hasc)))
    :ordered-subtasks (and (acquire_c)))
  (:method get_c-fetch_a_and_b
    :parameters ()
    :task (get_c)
    :precondition (and (not (hasa)) (not (hasb)))
    :ordered-subtasks (and (acquire_a) (acquire_b)))
  (:action acquire_a
    :parameters ()
    :effect (and (hasa)))
  (:action acquire_b
    :parameters ()
    :effect (and (hasb)))
  (:action acquire_c
    :parameters ()
    :effect (and (hasc))))
```

### Losses

| Kind | Lost item |
|---|---|
| `InvariantAsPrecondition` | A Method invariant, written as a precondition |
| `EffectType` | The `PlanOnly` / `PlanAndExecute` type of an effect set |
| `NonBooleanCondition` | A condition on a non-boolean value or with an ordering operator |
| `NonBooleanEffect` | A `Set` effect with a non-boolean value |
| `ArithmeticEffect` | An arithmetic effect (`Add`, `Subtract`, `Multiply`, `Divide`, `Modulo`, `Power`, `FloorDivide`) |
| `NotEffect` | A `Not` effect |
| `ActionBinding` | The action bound to a Primitive |
| `BehaviorTag` | The Behavior tag of a Compound |
| `Grouping` | Names of constraints and effect sets |
| `Renamed` | An id or key renamed to a valid HDDL name |
| `DisplayName` | The display name of a Compound, Method or Primitive |
| `NonBooleanFact` | A non-boolean fact of the initial state |

`HddlLossReport.ToText()` writes one line per item: `{Kind} {ElementId}: {Detail}` plus
` (preserved)` when a comment carries it.

## Errors

| Error | When | Message |
|---|---|---|
| Argument null | Null domain, roots or state | standard |
| Argument | Empty or whitespace problem name | `A problem name is required.` |
| Argument | A root not in the domain | `Root '{id}' is not a Compound of domain '{domain}'.` |

Structural validation failures are reported through `Succeeded = false`, never thrown.

## Divergences

None from the executable spec, which has no HDDL support. Within #37, rule 4 lists actions "in the
Domain's Primitive order" while the rule 11 example, required byte for byte, lists `acquire_a`,
`acquire_b`, `acquire_c`. The Domain discovers Primitives depth-first from its Methods, which gives
`acquire_c` first. The export sorts actions ordinally by HDDL name, like predicates, which matches the
example and stays deterministic in every engine.

## Engine notes

### Unity

`HtnGraph.Hddl` in `Runtime/Core/Hddl/`: `HddlExporter`, `HddlExportOptions`, `HddlExportResult`,
`HddlLossReport`, `HddlLoss`, `HddlLossKind`; internal helpers `HddlNameMapper`, `HddlWriter`,
`HddlCommentJson` (minimal RFC 8259 writer and reader, shared with the importer) and
`HddlElementDigest`. `HddlExporter` has an internal constructor taking a `DomainValidator` for tests.

### Unreal

Not ported yet; the port implements this file with `FHtnHddlExporter` and `THtnResult` errors.

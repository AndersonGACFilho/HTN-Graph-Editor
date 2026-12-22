# HDDL

## Scope

Export of a Domain, and of a problem (roots and initial state), as HDDL (#37), and import of ground
HDDL back into a Domain, an initial state and roots (#38): the exchange format between the plugin's
engines and research planners. The format follows Höller et al., "HDDL – A Language to Describe
Hierarchical Planning Problems" (arXiv:1911.05499). HDDL carries only the symbolic part of a
domain, so an export reports what it lost and can preserve it in structured comments, which the
importer reads back.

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
- **Import issue**: every problem an import finds is a validation issue with an `hddl-…` code; the
  importer never throws for malformed input.
- **Unbound Primitive**: an imported Primitive without action; the import lists them as what is left
  to bind.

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

### Import: reading

14. Lexing is case-insensitive: names are stored lower case. `;` starts a comment to the end of the
    line. Positions are 1-based lines and columns. CRLF is read as LF.
15. Accepted domain sections, in any order: `:requirements`, `:types` (ignored: nothing can use a
    type without parameters), `:constants` (non-empty is `hddl-parameters`), `:predicates` (zero
    arity), `:task`, `:method`, `:action`. Every `:parameters` must be empty, else `hddl-parameters`
    ("lifted elements are not supported; ground the domain first"). Any other section is
    `hddl-unsupported-construct`.
16. Requirements `:htn`, `:htn-method-prec`, `:negative-preconditions`, `:typing`, `:strips`,
    `:hierarchy` and `:method-preconditions` (the last two are the spellings many published domains use
    for `:htn` and `:htn-method-prec`) are accepted; other flags are a Warning
    `hddl-unsupported-requirement` and ignored. A Method precondition without `:htn-method-prec` (or
    `:method-preconditions`) is an Info `hddl-method-prec-undeclared`.
17. Goal descriptions: `()`, `(p)`, `(not (p))` and `(and …)` of those. `or`, `imply`, `exists`,
    `forall`, `=` and `not` around anything but an atom are `hddl-unsupported-construct`, with the
    line and column of the construct. Effects take the same literals inside `and`; `when` and
    `forall` effects are `hddl-unsupported-construct`. `:effects` is read as `:effect` with an Info
    `hddl-effects-keyword`.
18. Plain mapping (no comment): predicate `p` is key `p`; `(:task t)` is a Compound with display name
    `t`; `(:action a)` is a Primitive with display name `a`, no action, its preconditions in one
    constraint named `a` and its effects in one effect set named `a` of the import's default effect
    type; `(p)` is `Equal true` / `Set true`, `(not (p))` `Equal false` / `Set false`; `(:method m)` is a
    Method of the Compound its `:task` names, id `{compoundId}.{id of m}`, display name `m`,
    preconditions in one constraint named `m`, no invariants. Methods join their Compound in file
    order, which is port order. Elements without literals get no constraint or effect set.
19. Ids: lower case, `-` and every character outside `[a-z0-9_]` become `_`, `t_` is prefixed when the
    first character is not a letter; a changed name is an Info `hddl-id-sanitized`. Two elements of one
    kind with the same HDDL name or id are `hddl-duplicate`. The domain id is the id of the domain
    name; the domain's display name is the HDDL name.
20. Task networks: `:ordered-subtasks` and `:ordered-tasks` keep written order; `:subtasks` and
    `:tasks` with one subtask are taken as is. With two or more, the Method is partially ordered: a
    Warning `hddl-partial-order` names the order it is linearized to, a topological order of the
    `:ordering` constraints (`(id1 < id2)`, also `(< id1 id2)`) by Kahn's algorithm that always takes
    the earliest written subtask among those ready (no constraints: written order). A cycle is
    `hddl-ordering-cycle`. `:constraints` other than `()` is `hddl-method-constraints`. Subtask ids
    are read and discarded. A subtask or `:task` naming no task or action is `hddl-unknown-task`.
21. A predicate used without declaration is declared with a Warning `hddl-undeclared-predicate`.

### Import: structured comments

22. Comments are read when the import allows it and the first non-blank line is
    `; @htn-graph format=1`. Another format version is a Warning `hddl-comment-ignored` and no comment
    is read; no marker means no comment is read.
23. A `; @htn {json}` line applies to the definition right after it. It is ignored with a Warning
    `hddl-comment-ignored` when the JSON is malformed, when `element` or `hddl` do not match that
    definition, when `digest` differs from the SHA-256 of the definition's text as written (edited
    after export: HDDL is then authoritative for it), or when its data cannot build plugin elements
    (an invalid id, an unknown operator, a mismatched value).
24. A valid comment replaces the plain mapping of its element: id, display name and Behavior tag
    (task); id, display name, named preconditions and invariants with their exact conditions
    (method); id, display name, action id, named preconditions and effect sets with types, operators,
    values and defaults (action). Subtasks always come from the HDDL text. The predicates comment
    restores the original key of every literal, also in elements without a valid comment. A restored
    action id binds the Primitive; whether it is registered is the validator's report.

### Import: result

25. Any import Error leaves `Domain` null. Otherwise the Domain is built from the Compounds in task
    order (Primitives and Compounds no Method reaches are not part of a Domain), the domain validator
    runs, and its issues follow the import issues in the report. `UnboundPrimitiveIds` lists the
    reachable Primitives without action in file order; the validator reports them too.
26. A problem import needs the domain import's result: a failed domain import gives the Error
    `hddl-domain-mismatch` "Cannot import a problem against a failed domain import." `(:domain n)` must
    equal the domain's HDDL name (else `hddl-domain-mismatch`), `:objects` must be empty (else
    `hddl-parameters`), `:htn` (empty `:parameters`) gives the roots, which must be tasks of the domain
    (partial order as in rule 20). `:init` literals `(p)` set their key to true; every declared
    predicate not listed is set to false, which aligns the plugin's missing-key failure with HDDL's
    closed world (rule 13). The `; @htn {"element":"init",…}` comment restores non-boolean facts.
    `:goal` is a Warning `hddl-goal-ignored`. On an Error the state is null and the roots empty.
27. Same text and options give the same domain and the same report, issues in file order.

### Round trip

28. For a domain whose constraints and effects are all data, importing its export with comments
    gives the same ids, display names, Compound and Method order, subtask order, Behavior tags, named
    constraints, invariants, effect sets (types, operators, values, defaults) and action ids, and
    exporting it again gives the same text. Without comments the import is the symbolic projection:
    ids sanitized, invariants as preconditions, effect types the default, non-boolean data and actions
    absent.

### Import issue codes

| Code | Severity | Meaning |
|---|---|---|
| `hddl-syntax` | Error | Malformed text; the message starts with `line L, column C:` |
| `hddl-unsupported-requirement` | Warning | Unsupported requirement flag, ignored |
| `hddl-parameters` | Error | Parameters, constants or objects (lifted HDDL) |
| `hddl-partial-order` | Warning | Partially ordered network, linearized |
| `hddl-ordering-cycle` | Error | Ordering constraints with a cycle |
| `hddl-unsupported-construct` | Error | A construct outside the fragment |
| `hddl-method-constraints` | Error | Non-empty `:constraints` |
| `hddl-undeclared-predicate` | Warning | Predicate used without declaration |
| `hddl-unknown-task` | Error | Reference to a task or action that does not exist |
| `hddl-comment-ignored` | Warning | Structured comment not applied |
| `hddl-id-sanitized` | Info | HDDL name changed to become an id |
| `hddl-goal-ignored` | Warning | Problem `:goal`, unused |
| `hddl-duplicate` | Error | Two elements with the same name or id |
| `hddl-method-prec-undeclared` | Info | Method precondition without `:htn-method-prec` |
| `hddl-effects-keyword` | Info | `:effects` read as `:effect` |
| `hddl-domain-mismatch` | Error | Problem for another domain, or for a failed domain import |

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
| `FreeLogic` | A free-logic constraint or effect set (#59): left out of the text and of the structured comments, never preserved |

`HddlLossReport.ToText()` writes one line per item: `{Kind} {ElementId}: {Detail}` plus
` (preserved)` when a comment carries it.

## Errors

| Error | When | Message |
|---|---|---|
| Argument null | Null domain, roots or state | standard |
| Argument | Empty or whitespace problem name | `A problem name is required.` |
| Argument | A root not in the domain | `Root '{id}' is not a Compound of domain '{domain}'.` |

Structural validation failures are reported through `Succeeded = false`, never thrown. The importer
throws only for null arguments; everything else is an import issue.

## Divergences

None from the executable spec, which has no HDDL support. Within #37, rule 4 lists actions "in the
Domain's Primitive order" while the rule 11 example, required byte for byte, lists `acquire_a`,
`acquire_b`, `acquire_c`. The Domain discovers Primitives depth-first from its Methods, which gives
`acquire_c` first. The export sorts actions ordinally by HDDL name, like predicates, which matches the
example and stays deterministic in every engine.

## Engine notes

### Unity

`HtnGraph.Hddl` in `Runtime/Core/Hddl/`: `HddlExporter`, `HddlExportOptions`, `HddlExportResult`,
`HddlLossReport`, `HddlLoss`, `HddlLossKind`; `HddlImporter`, `HddlImportOptions`,
`HddlImportResult`, `HddlProblemImportResult`, `HddlIssueCodes`. Internal helpers: `HddlNameMapper`
(export names, import ids), `HddlWriter`, `HddlCommentJson` (minimal RFC 8259 writer and reader),
`HddlElementDigest`, `HddlTokenizer`, `HddlParser` and `HddlNode` (S-expressions with positions),
`HddlReader` (shared goal, effect and task-network reading), `HddlDomainReader`,
`HddlProblemReader` and `HddlCommentReader`. `HddlExporter` has an internal constructor taking a
`DomainValidator` for tests.

### Unreal

Not ported yet; the port implements this file with `FHtnHddlExporter` and `THtnResult` errors.

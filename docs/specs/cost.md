# Cost

## Scope

How plans are compared by cost (#30): objectives over world-state keys, the cost vector, the cost
of a primitive predicted from the change its effects cause on a simulated state, the cost of a
plan and of each method's slice, and fixed-scale calibration; and the choice between vectors per
agent: preference weights, three scalarizers and the per-agent cost model (#31). Preference
sources that compute weights from context come with #32.

## Concepts

- **Objective**: scores one transition between two world states on one named axis; lower is
  better and a gain is a negative cost. Designers define objectives over keys instead of
  annotating costs by hand, and the same definitions can measure observed transitions later.
- **Cost vector**: one component per objective, in the order of an objective set.
- **Primitive cost**: the objectives measured over the change the primitive's planning effects
  cause on a simulated state. A method costs the sum of its subtasks.
- **Preference weights**: non-negative weights over the objectives that sum to 1. Weights belong to
  the agent, never to the domain: different weights over one domain give cautious or aggressive
  NPCs.
- **Scalarizer**: orders cost vectors under weights (weighted sum, Chebyshev, lexicographic).
- **Cost model**: the per-agent bundle of objectives, scalarizer and current preference that every
  cost consumer receives.
- **Scale**: a fixed positive divisor per objective, estimated from observed transitions, that
  puts components on comparable ranges.

## Behavior

### Objectives

1. Every objective returns a cost: lower is better, a gain is negative. `ToReturn()` negates a
   vector for consumers that read higher as better; the spec's reward for a transition equals
   minus the cost of the equivalent objective.
2. An objective reads a key from both states. A key absent from either state fails, and so does a
   value that is not `Int` or `Float` (`Bool` is not a number); `Int` reads as a double. A missing
   fact is never zero: a silently zero safety objective would look like a safe transition.
3. A delta objective returns `costPerUnit × (after − before)`. Example: "ammo spent" on `Ammo`
   with `costPerUnit = −1`; `Ammo` goes from 10 to 9; cost 1.
4. A counter objective reads the growth `after − before` of a cumulative counter; a negative
   growth fails, since a counter only grows. It returns `costPerUnit × growth`. Consumption is a
   counter kept apart from a balance: "energy spent" is a counter, "energy left" a balance
   measured with a delta objective.
5. Objectives return `0.0`, never `−0.0`, when the result is zero.
6. A scaled objective returns the inner cost divided by its scale. The scale is a positive divisor,
   never an affine map, so it adds no per-step offset that would favor methods with fewer or more
   primitives; it is fixed for the object's lifetime.
7. An objective set keeps its order: component `i` of every vector belongs to objective `i`. Names
   compare ordinally and must be unique. Its keys are the union of the objectives' keys in
   first-seen order.

### Estimation

8. Estimating a primitive opens a trial on the state, captures the objective keys, applies the
   primitive's planning effects (`PlanOnly` and `PlanAndExecute`, since planning simulates both),
   measures the set against the captured values and rolls the trial back: the state is left
   exactly as it was, also when an effect throws. Preconditions are not checked; feasibility
   belongs to the planner and the validator.
9. Apply-and-measure does the same without a trial, so the effects stay applied. Exceptions from
   effects propagate unchanged.
10. An estimator reuses one snapshot buffer and allocates only the result vector per call; it is
    not thread-safe, so each agent or planner uses its own.
11. A plan's cost copies the initial state once and applies each task in order: the cost of task
    `i` is measured on the state reached by tasks `0..i−1`. The total is their sum; an empty plan
    costs the zero vector. The initial state is never modified. For a planning result, the
    initial state is the state the plan was planned from, not the result's final state.
12. A slice `[start, end)` costs the sum of its tasks; an empty slice costs zero (a method without
    subtasks costs nothing). A decomposition costs the slice it produced, so a method's cost
    includes its nested methods.
13. Sums run in plan order, left to right, so results are bit-identical across runs and platforms
    that follow IEEE 754.

### Vectors

14. Vectors compare by length, then component by component. `a` dominates `b` when `a[i] ≤ b[i]`
    for every `i` and `a[i] < b[i]` for some `i`; a vector never dominates itself. The default
    vector has no component, and operations between two defaults return the default.

### Calibration

15. The calibrator records the largest `|cost|` seen per objective. The scaled set divides
    objective `i` by that magnitude, or by 1 when it never saw a non-zero cost. A later transition
    worse than every calibrated one gives a component above 1, without clipping. Calibrate once,
    before comparing or learning, and keep the scales: refitting them moves the target.

### Scalarization

16. Normalizing raw weights rejects an empty list, a negative, NaN or infinite value and a zero sum,
    then divides each value by the sum (summed left to right); the result sums to 1 within
    `1e-9`. Uniform weights give `1/n` each. Weights are values: equal components compare equal.
17. The weighted sum is `Σ wᵢ·cᵢ` in index order; two costs compare by their sums.
18. Chebyshev is the largest `wᵢ·(cᵢ − zᵢ)` over the objectives with a positive weight, where `z` is
    the reference point (the zero vector by default). Objectives with weight 0 take no part, so a
    0 term cannot win the maximum.
19. The lexicographic order looks at the objectives with a positive weight by weight descending,
    ties by index, and decides at the first one whose difference exceeds the tolerance; with none,
    the costs are equivalent. A tolerance above 0 makes the order non-transitive; the default 0
    keeps it a total preorder.
20. Worked example, objectives (time, risk), plan A (4, 1), plan B (2, 3). Cautious weights
    (0.2, 0.8): weighted sum A 1.6, B 2.8; Chebyshev A 0.8, B 2.4; lexicographic risk first,
    1 < 3: all choose A. Aggressive weights (0.8, 0.2): weighted sum A 3.4, B 2.2; Chebyshev A 3.2,
    B 1.6; lexicographic time first, 2 < 4: all choose B.
21. **Pruning safety.** Branch and bound (#34) may cut a partial plan only when extending it can
    never make it better. A step is safe under the weighted sum when `Σ wᵢ·stepᵢ ≥ 0`, and under
    Chebyshev and the lexicographic order when `stepᵢ ≥ 0` for every objective with a positive
    weight. A gain, such as a coin collected, makes the step unsafe.
22. Every comparison, scalarization and safety check requires the vectors and the weights to have
    the same length.
23. The cost model reads its preference on every call, so a dynamic preference applies to the next
    comparison without rebuilding the model. Its constructor checks the weights' length against the
    objectives; a preference that later returns another length fails the call. Only scalar-valued
    scalarizers give a scalar value.
24. A cost model belongs to one agent. Agents may share an objective set and a scalarizer (all three
    are stateless and thread-safe), but not a mutable preference unless they are meant to change
    together. A weight change alone never invalidates the plan in progress: the layer above the
    planner decides when to request a replan.

## Errors

- A missing key: `Objective '<name>' requires the missing fact '<key>'.`
- A non-numeric value: `Objective '<name>' requires '<key>' to be numeric; got <kind>.`
- A decreasing counter: `Cumulative fact '<key>' decreased from <before> to <after>; a cumulative
  counter must be monotonic.`
- An empty objective set: `An objective set requires at least one objective.`
- Repeated names: `Objective names must be unique; repeated: <sorted names>.`
- A bad scale: `Scale must be a finite positive number, got <scale>.`
- Vectors of different lengths: `Cost vectors have different lengths: <a> and <b>.`
- A NaN or infinite component: `Cost component <index> is not finite: <value>.`
- An empty weight list: `Preference weights require at least one component.`
- A bad raw weight: `Preference weight <index> must be finite and non-negative, got <value>.`
- All-zero weights: `Preference weights must not all be zero.`
- `Uniform(n)` with `n < 1`: `Count must be at least 1, got <n>.`
- A length mismatch at a call: `Cost and weights have different lengths: <cost> and <weights>.`
- A bad lexicographic tolerance: `Tolerance must be finite and non-negative, got <value>.`
- Weights that do not match the objectives: `Preference has <w> weights but the objective set has
  <n> objectives.` (at construction, and when a preference changes length later).
- Null arguments are programming errors.

## Divergences

- [D-C25-1](divergences.md): costs, lower is better, instead of rewards.
- [D-C25-2](divergences.md): cost predicted from simulated effects.
- [D-C25-3](divergences.md): `ObjectiveEvaluationException` instead of `ValueError`.
- Scalarization (#31) has no spec counterpart and no divergence: it comes from the design guideline.

## Engine notes

### Unity

- `HtnGraph.Cost`: `IObjective`, `DeltaObjective`, `CounterObjective`, `ScaledObjective`,
  `ObjectiveSet`, `CostVector`, `PrimitiveCostEstimator`, `PlanCost`, `PlanCostCalculator` and
  `ObjectiveScaleCalibrator`; the exception is `HtnGraph.ObjectiveEvaluationException`
  (`ObjectiveName`, `Key`). The core stays free of engine references.
- `PreferenceWeights`, `IScalarizer`, `IScalarValueScalarizer`, `WeightedSumScalarizer`,
  `ChebyshevScalarizer`, `LexicographicScalarizer`, `ICurrentPreference`, `FixedPreference` and
  `CostModel`. `IScalarizer` and `ICurrentPreference` are public extension points.

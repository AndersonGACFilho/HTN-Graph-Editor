# Cost

## Scope

How plans are compared by cost (#30): objectives over world-state keys, the cost vector, the cost
of a primitive predicted from the change its effects cause on a simulated state, the cost of a
plan and of each method's slice, and fixed-scale calibration. Choosing between vectors
(scalarization) comes with #31.

## Concepts

- **Objective**: scores one transition between two world states on one named axis; lower is
  better and a gain is a negative cost. Designers define objectives over keys instead of
  annotating costs by hand, and the same definitions can measure observed transitions later.
- **Cost vector**: one component per objective, in the order of an objective set.
- **Primitive cost**: the objectives measured over the change the primitive's planning effects
  cause on a simulated state. A method costs the sum of its subtasks.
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
- Null arguments are programming errors.

## Divergences

- [D-C25-1](divergences.md): costs, lower is better, instead of rewards.
- [D-C25-2](divergences.md): cost predicted from simulated effects.
- [D-C25-3](divergences.md): `ObjectiveEvaluationException` instead of `ValueError`.

## Engine notes

### Unity

- `HtnGraph.Cost`: `IObjective`, `DeltaObjective`, `CounterObjective`, `ScaledObjective`,
  `ObjectiveSet`, `CostVector`, `PrimitiveCostEstimator`, `PlanCost`, `PlanCostCalculator` and
  `ObjectiveScaleCalibrator`; the exception is `HtnGraph.ObjectiveEvaluationException`
  (`ObjectiveName`, `Key`). The core stays free of engine references.

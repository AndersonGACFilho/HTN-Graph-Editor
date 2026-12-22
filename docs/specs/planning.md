# Planning

## Scope

How the planner orders and explores methods: the method selection strategy contract and its base
implementations (#15). The planner itself (#16), the declared heuristic (#17), planning events and
cost (#18), the cost-ordered heuristic (#33) and optimal search (#34) extend this file.

## Concepts

- **Method selection strategy**: the extension point that orders the feasible methods of a compound
  before the planner explores them. Backtracking still visits every feasible method; the strategy
  changes only the order. User code, the declared heuristic and the private learning module plug in
  here, with no change to the planner.
- **Feasible methods**: the methods of a compound whose preconditions and invariants all hold, in
  declaration (port) order.

## Behavior

### Method selection strategies

1. The planner asks the strategy once per compound expansion, after filtering the feasible methods
   and before decomposing any of them, even when there are none or only one.
2. A strategy returns a permutation of the feasible methods: the same methods, each exactly once,
   nothing added or removed. The planner checks this (#16).
3. A strategy never changes the list it receives nor writes the state (it gets a read-only view); it
   may create a new list for its result.
4. **Depth-first** returns the list it received, unchanged and uncopied: feasible
   `[a.first, a.second, a.third]` gives `[a.first, a.second, a.third]`. It is the default.
5. Depth-first is stateless and may be shared by any number of agents and planners; it has no fields,
   so a Unity inspector can hold it (#26).
6. **Random**:
   1. draws one uniform number in `[0, 1)` per feasible method, in declaration order;
   2. returns a new list sorted by that number ascending with a stable sort, so equal numbers keep
      declaration order;
   3. draws nothing for an empty list and exactly one number for a single method, so the generator
      advances by exactly the number of feasible methods per call, as in the spec;
   4. ignores the compound, the depth and the state.
7. Two random strategies built with the same seed and fed the same calls return the same orders.
   The seed is chosen per agent (#22, #26), and a random strategy is never shared between agents:
   one agent's draws would change the other's orders.
8. A random strategy given an existing generator keeps it; drawing from that generator elsewhere
   breaks reproducibility.
9. Neither strategy logs nor keeps references to the methods after returning.
10. Both strategies are O(n log n) or better and create at most one list per call (none for
    depth-first).

## Errors

- A missing compound, method list, state or generator is a programming error.

## Divergences

- [D-C9-1](divergences.md): the strategy receives the decomposition depth.
- [D-C9-2](divergences.md): the random generator differs from the spec's.
- [D-C9-3](divergences.md): there is no unseeded random strategy.
- [D-C9-4](divergences.md): strategies do not log their order.

## Engine notes

### Unity

- Types live in `HtnGraph.Planning`: `IMethodSelectionStrategy.OrderMethods(task, feasibleMethods,
  depth, state)`, `DepthFirstStrategy` (`[Serializable]`) and `RandomStrategy(int seed)` or
  `RandomStrategy(System.Random)`. Null arguments throw `ArgumentNullException`.
- The random strategy draws with `System.Random.NextDouble()` and sorts with LINQ `OrderBy`, which is
  stable; `List<T>.Sort` is never used, because it is not. `UnityEngine.Random` is never used.

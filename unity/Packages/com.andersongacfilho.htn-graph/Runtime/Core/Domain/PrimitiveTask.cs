namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Leaf task bound to an action, with preconditions and effect sets.</summary>
    public sealed class PrimitiveTask : ITask
    {
        private readonly EffectSet[] _effects;

        /// <summary>Creates a primitive task; actionId may be null (reported by the validator).</summary>
        /// <param name="id">Stable task ID; trimmed.</param>
        /// <param name="name">Display name; trimmed.</param>
        /// <param name="actionId">Stable ID of the action, or null when none is bound; trimmed.</param>
        /// <param name="preconditions">Preconditions in declaration order, or null for none.</param>
        /// <param name="effects">Effect sets in application order, or null for none.</param>
        /// <exception cref="DomainDefinitionException">Invalid ID, blank name or blank actionId.</exception>
        /// <exception cref="ArgumentNullException">A null element in preconditions or effects.</exception>
        public PrimitiveTask(
            string id,
            string name,
            string actionId,
            IEnumerable<Constraint> preconditions = null,
            IEnumerable<EffectSet> effects = null)
        {
            Id = StableId.RequireTaskId(id);
            Name = StableId.RequireName(name, "primitive", Id);
            if (actionId != null && string.IsNullOrWhiteSpace(actionId))
            {
                throw StableId.Problem("Blank action ID for primitive '" + Id + "'");
            }

            ActionId = actionId?.Trim();
            Preconditions = Elements.ReadOnly(preconditions, nameof(preconditions));
            _effects = Elements.ToArray(effects, nameof(effects));
            Effects = new ReadOnlyCollection<EffectSet>(_effects);
        }

        /// <inheritdoc/>
        public string Id { get; }

        /// <inheritdoc/>
        public string Name { get; }

        /// <summary>Stable ID of the action that executes this task, or null when none is bound.</summary>
        public string ActionId { get; }

        /// <summary>Preconditions in declaration order.</summary>
        public IReadOnlyList<Constraint> Preconditions { get; }

        /// <summary>Effect sets in application order.</summary>
        public IReadOnlyList<EffectSet> Effects { get; }

        /// <summary>Whether every precondition holds.</summary>
        /// <param name="state">The state to test.</param>
        /// <returns>Whether the task may run.</returns>
        public bool ArePreconditionsSatisfied(IReadOnlyWorldState state)
        {
            return ConstraintEvaluation.AreSatisfied(Preconditions, state);
        }

        /// <summary>Applies every effect set, PlanOnly and PlanAndExecute, in order (planning simulation).</summary>
        /// <param name="state">The simulated state.</param>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        public void ApplyPlanningEffects(WorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            for (var i = 0; i < _effects.Length; i++)
            {
                _effects[i].Apply(state);
            }
        }

        /// <summary>Applies only the PlanAndExecute effect sets, in order (after the action succeeds).</summary>
        /// <param name="state">The agent's blackboard.</param>
        /// <exception cref="ArgumentNullException">state is null.</exception>
        public void ApplyExecutionEffects(WorldState state)
        {
            if (state == null)
            {
                throw new ArgumentNullException(nameof(state));
            }

            for (var i = 0; i < _effects.Length; i++)
            {
                if (_effects[i].AppliesAtExecution)
                {
                    _effects[i].Apply(state);
                }
            }
        }

        /// <summary>"Primitive(id)".</summary>
        /// <returns>The text.</returns>
        public override string ToString()
        {
            return "Primitive(" + Id + ")";
        }
    }
}

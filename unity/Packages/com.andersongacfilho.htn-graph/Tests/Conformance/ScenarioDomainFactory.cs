namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;
    using HtnGraph.Domain;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Converts a ScenarioDomain into a plugin Domain and root list.</summary>
    public static class ScenarioDomainFactory
    {
        /// <summary>Prefix of the action id of every fixture primitive.</summary>
        public const string ActionIdPrefix = "conformance.";

        /// <summary>Builds the domain and resolves the roots in order.</summary>
        /// <param name="scenario">The scenario.</param>
        /// <returns>The domain and its roots.</returns>
        public static (Domain Domain, IReadOnlyList<ITask> Roots) Build(Scenario scenario)
        {
            var source = scenario.Domain;
            var tasks = new Dictionary<string, ITask>(StringComparer.Ordinal);
            foreach (var primitive in source.Primitives)
            {
                tasks.Add(primitive.Id, new PrimitiveTask(
                    primitive.Id,
                    primitive.Id,
                    ActionIdPrefix + primitive.Id,
                    Group(primitive.Id + " pre", primitive.Preconditions),
                    primitive.Effects.Count == 0
                        ? null
                        : new[] { new EffectSet(primitive.Id + " effects", EffectType.PlanOnly, primitive.Effects.Select(ToEffect)) }));
            }

            var compounds = source.Compounds.Select(compound => new CompoundTask(compound.Id, compound.Id)).ToList();
            foreach (var compound in compounds)
            {
                tasks.Add(compound.Id, compound);
            }

            foreach (var (declaration, compound) in source.Compounds.Zip(compounds, (d, c) => (d, c)))
            {
                foreach (var method in declaration.Methods)
                {
                    compound.AddMethod(new Method(
                        method.Id,
                        method.Id,
                        Group(method.Id + " pre", method.Preconditions) ?? Array.Empty<Constraint>(),
                        method.Subtasks.Select(id => Resolve(tasks, id)).ToList(),
                        Group(method.Id + " inv", method.Invariants)));
                }
            }

            var domain = new Domain("conformance", scenario.Id, compounds);
            return (domain, source.Roots.Select(id => Resolve(tasks, id)).ToList());
        }

        /// <summary>Converts a fixture value to a world value of the same kind.</summary>
        /// <param name="value">The fixture value.</param>
        /// <returns>The world value.</returns>
        public static WorldValue ToWorldValue(ScenarioValue value)
        {
            switch (value.Kind)
            {
                case ScenarioValueKind.Bool:
                    return WorldValue.FromBool(value.BoolValue);
                case ScenarioValueKind.Int:
                    return WorldValue.FromInt(value.IntValue);
                case ScenarioValueKind.Float:
                    return WorldValue.FromFloat(value.FloatValue);
                default:
                    return WorldValue.FromString(value.StringValue);
            }
        }

        /// <summary>A constraint holding the conditions in order, or null when there are none.</summary>
        /// <param name="name">The constraint name.</param>
        /// <param name="conditions">The fixture conditions.</param>
        /// <returns>A one-element array, or null.</returns>
        public static Constraint[] Group(string name, IReadOnlyList<ScenarioCondition> conditions)
        {
            return conditions == null || conditions.Count == 0 ? null : new[] { new Constraint(name, conditions.Select(ToCondition)) };
        }

        private static Condition ToCondition(ScenarioCondition condition)
        {
            if (!OperatorSymbols.TryParseCondition(condition.Operator, out var op))
            {
                throw new InvalidOperationException("Unknown condition operator '" + condition.Operator + "'.");
            }

            return new Condition(condition.Key, op, ToWorldValue(condition.Expected));
        }

        private static Effect ToEffect(ScenarioEffect effect)
        {
            if (!OperatorSymbols.TryParseEffect(effect.Operator, out var op))
            {
                throw new InvalidOperationException("Unknown effect operator '" + effect.Operator + "'.");
            }

            return op == EffectOperator.Not || !effect.Value.HasValue
                ? new Effect(effect.Key, op)
                : new Effect(effect.Key, op, ToWorldValue(effect.Value.Value));
        }

        private static ITask Resolve(Dictionary<string, ITask> tasks, string id)
        {
            return tasks.TryGetValue(id, out var task)
                ? task
                : throw new InvalidOperationException("Unknown task '" + id + "'.");
        }
    }
}

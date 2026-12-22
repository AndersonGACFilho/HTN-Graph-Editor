namespace HtnGraph.Tests
{
    using System;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>The guideline's LowHealth class (form 6).</summary>
    internal sealed class LowHealth : ConstraintBase
    {
        public override string Name => "Low Health";

        public override bool IsSatisfied(IReadOnlyWorldState state)
        {
            return state.TryGetValue("Health", out var health) && state.TryGetValue("MaxHealth", out var max) && health.ToDouble() < max.ToDouble() * 0.3;
        }
    }

    /// <summary>A constraint class whose name can change after wrapping.</summary>
    internal sealed class RenamableConstraint : ConstraintBase
    {
        public string CurrentName { get; set; } = "First";

        public override string Name => CurrentName;

        public override bool IsSatisfied(IReadOnlyWorldState state)
        {
            return true;
        }
    }

    /// <summary>A constraint class with a configuration field that overrides equality.</summary>
    internal sealed class HealthBelow : ConstraintBase
    {
        public HealthBelow(double threshold)
        {
            Threshold = threshold;
        }

        public double Threshold { get; }

        public override string Name => "Health Below";

        public override bool IsSatisfied(IReadOnlyWorldState state)
        {
            return state.TryGetValue("Health", out var health) && health.ToDouble() < Threshold;
        }

        public override bool Equals(object obj)
        {
            return obj is HealthBelow other && other.Threshold == Threshold;
        }

        public override int GetHashCode()
        {
            return Threshold.GetHashCode();
        }
    }

    /// <summary>A constraint class with a blank name.</summary>
    internal sealed class BlankConstraint : ConstraintBase
    {
        public override string Name => " ";

        public override bool IsSatisfied(IReadOnlyWorldState state)
        {
            return true;
        }
    }

    /// <summary>The guideline's Heal class (form 6).</summary>
    internal sealed class Heal : EffectBase
    {
        public override string Name => "Heal";

        public override EffectType Type => EffectType.PlanAndExecute;

        public override void Apply(WorldState state)
        {
            state.Set("Health", Math.Min(state["MaxHealth"].ToDouble(), state["Health"].ToDouble() + 25));
        }
    }

    /// <summary>An effect class whose type is chosen per instance.</summary>
    internal sealed class TypedEffect : EffectBase
    {
        private readonly EffectType _type;

        public TypedEffect(EffectType type)
        {
            _type = type;
        }

        public override string Name => "Typed";

        public override EffectType Type => _type;

        public override void Apply(WorldState state)
        {
            state.Set("typed", true);
        }
    }
}

namespace HtnGraph.Tests.Native
{
    using HtnGraph.Effects;
    using HtnGraph.Native;
    using HtnGraph.World;

    /// <summary>Native counterpart of <c>LowHealth</c>: holds when Health is below 30.</summary>
    internal sealed class NativeLowHealth : NativeConstraintBase
    {
        private readonly int _health;

        public NativeLowHealth(int health)
        {
            _health = health;
        }

        public override string Name => "Low Health";

        public override bool IsSatisfied(NativeStateView state)
        {
            return state.TryGet(_health, out var value) && value.ToDouble() < 30;
        }
    }

    /// <summary>A native constraint class whose name is blank.</summary>
    internal sealed class NativeBlankConstraint : NativeConstraintBase
    {
        public override string Name => " ";

        public override bool IsSatisfied(NativeStateView state)
        {
            return true;
        }
    }

    /// <summary>Native counterpart of <c>Heal</c>: a plan-and-execute set writing Health = 100.</summary>
    internal sealed class NativeHeal : NativeEffectBase
    {
        private readonly int _health;

        public NativeHeal(int health)
        {
            _health = health;
        }

        public override string Name => "Heal";

        public override EffectType Type => EffectType.PlanAndExecute;

        public override void Apply(NativeStateWriter state)
        {
            state.Set(_health, WorldValue.FromInt(100));
        }
    }

    /// <summary>Native counterpart of <c>TypedEffect</c>: its type is given.</summary>
    internal sealed class NativeTypedEffect : NativeEffectBase
    {
        private readonly EffectType _type;

        public NativeTypedEffect(EffectType type)
        {
            _type = type;
        }

        public override string Name => "Typed";

        public override EffectType Type => _type;

        public override void Apply(NativeStateWriter state)
        {
        }
    }
}

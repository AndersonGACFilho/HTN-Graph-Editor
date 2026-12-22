namespace HtnGraph.Effects
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.World;

    /// <summary>Fluent builder of an effect list, one method per operator.</summary>
    public sealed class EffectListBuilder
    {
        private readonly List<Effect> _effects = new List<Effect>();

        /// <summary>Creates an empty builder.</summary>
        public EffectListBuilder()
        {
        }

        /// <summary>Adds "key = value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Value written.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Set(string key, WorldValue value)
        {
            return AddEffect(new Effect(key, EffectOperator.Set, value));
        }

        /// <summary>Adds "key + value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Add(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Add, value, @default));
        }

        /// <summary>Adds "key - value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Subtract(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Subtract, value, @default));
        }

        /// <summary>Adds "key * value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Multiply(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Multiply, value, @default));
        }

        /// <summary>Adds "key / value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Divide(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Divide, value, @default));
        }

        /// <summary>Adds "key % value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Modulo(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Modulo, value, @default));
        }

        /// <summary>Adds "key ** value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Power(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Power, value, @default));
        }

        /// <summary>Adds "key // value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder FloorDivide(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.FloorDivide, value, @default));
        }

        /// <summary>Adds "not key".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="default">Start value when the key is missing.</param>
        /// <returns>This builder.</returns>
        public EffectListBuilder Not(string key, WorldValue? @default = null)
        {
            return AddEffect(new Effect(key, EffectOperator.Not, default, @default));
        }

        /// <summary>Adds an existing effect.</summary>
        /// <param name="effect">The effect.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">effect is null.</exception>
        public EffectListBuilder AddEffect(Effect effect)
        {
            _effects.Add(effect ?? throw new ArgumentNullException(nameof(effect)));
            return this;
        }

        /// <summary>Snapshot of the effects added so far, in order.</summary>
        /// <returns>A new read-only list.</returns>
        public IReadOnlyList<Effect> ToList()
        {
            return _effects.ToArray();
        }
    }
}

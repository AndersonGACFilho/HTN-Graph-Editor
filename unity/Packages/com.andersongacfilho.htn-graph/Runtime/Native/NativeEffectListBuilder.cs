namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// Fluent builder of the effects of a native effect set, one method per operator (the equivalent
    /// of <c>EffectListBuilder</c>), given to <see cref="NativeDomain.AddEffectSet"/>. Keys and String
    /// literals are interned at each call; the native core checks the effects in order when the set is
    /// added and reports the first faulty one, ignoring later calls.
    /// </summary>
    public sealed class NativeEffectListBuilder
    {
        private readonly NativeDomain _domain;
        private readonly List<HtnNativeEffect> _effects = new List<HtnNativeEffect>();

        internal NativeEffectListBuilder(NativeDomain domain)
        {
            _domain = domain;
        }

        /// <summary>Adds "key = value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Value written.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Set(string key, WorldValue value)
        {
            return AddEffect(key, EffectOperator.Set, value);
        }

        /// <summary>Adds "key + value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Add(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Add, value, @default);
        }

        /// <summary>Adds "key - value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Subtract(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Subtract, value, @default);
        }

        /// <summary>Adds "key * value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Multiply(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Multiply, value, @default);
        }

        /// <summary>Adds "key / value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Divide(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Divide, value, @default);
        }

        /// <summary>Adds "key % value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Modulo(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Modulo, value, @default);
        }

        /// <summary>Adds "key ** value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Power(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Power, value, @default);
        }

        /// <summary>Adds "key // value".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="value">Operand.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder FloorDivide(string key, WorldValue value, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.FloorDivide, value, @default);
        }

        /// <summary>Adds "not key".</summary>
        /// <param name="key">World state key.</param>
        /// <param name="default">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        public NativeEffectListBuilder Not(string key, WorldValue? @default = null)
        {
            return AddEffect(key, EffectOperator.Not, default, @default);
        }

        /// <summary>Adds an effect for any operator code (checked by the native core).</summary>
        /// <param name="key">World state key.</param>
        /// <param name="op">Effect operator.</param>
        /// <param name="value">Operand; ignored by Not.</param>
        /// <param name="defaultValue">Start value for a missing key, or null.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        public NativeEffectListBuilder AddEffect(string key, EffectOperator op, WorldValue value = default, WorldValue? defaultValue = null)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            _effects.Add(new HtnNativeEffect
            {
                Key = _domain.InternKey(key),
                Operator = (int)op,
                Operand = _domain.ToNativeLiteral(value),
                HasDefault = defaultValue.HasValue ? 1 : 0,
                Default = defaultValue.HasValue ? _domain.ToNativeLiteral(defaultValue.Value) : default,
            });
            return this;
        }

        /// <summary>Adds the key, operator, operand and default of a C# core effect.</summary>
        /// <param name="effect">The effect.</param>
        /// <returns>This builder.</returns>
        /// <exception cref="ArgumentNullException">effect is null.</exception>
        public NativeEffectListBuilder AddEffect(Effect effect)
        {
            if (effect == null)
            {
                throw new ArgumentNullException(nameof(effect));
            }

            return AddEffect(effect.Key, effect.Operator, effect.Value, effect.Default);
        }

        internal HtnNativeEffect[] ToArray()
        {
            return _effects.ToArray();
        }
    }
}

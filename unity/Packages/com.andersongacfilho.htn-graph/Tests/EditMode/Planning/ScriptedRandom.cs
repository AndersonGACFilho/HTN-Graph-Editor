namespace HtnGraph.Tests.Planning
{
    using System;

    /// <summary>A generator whose NextDouble returns a scripted sequence, cycling, and counts its calls.</summary>
    internal sealed class ScriptedRandom : Random
    {
        private readonly double[] _values;

        public ScriptedRandom(params double[] values)
        {
            _values = values;
        }

        public int Calls { get; private set; }

        public override double NextDouble()
        {
            var value = _values[Calls % _values.Length];
            Calls++;
            return value;
        }
    }
}

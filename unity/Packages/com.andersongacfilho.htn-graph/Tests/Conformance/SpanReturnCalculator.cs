namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Planning;

    /// <summary>Port of the spec's method returns over one plan segment.</summary>
    public static class SpanReturnCalculator
    {
        /// <summary>Discount factor used by every fixture.</summary>
        public const double Gamma = 0.99;

        /// <summary>Returns one entry per record reached by the rewards, in record order.</summary>
        /// <param name="rewards">Reward of each executed task of the segment, in order.</param>
        /// <param name="decompositions">Records of the segment's plan.</param>
        /// <returns>The returns.</returns>
        public static IReadOnlyList<ExpectedMethodReturn> Compute(IReadOnlyList<double> rewards, IReadOnlyList<MethodDecomposition> decompositions)
        {
            var returns = new List<ExpectedMethodReturn>();
            var count = rewards.Count;
            foreach (var record in decompositions)
            {
                var complete = record.EndIndex <= count;
                if (record.StartIndex >= count && !complete)
                {
                    continue;
                }

                var reached = Math.Min(record.EndIndex, count);
                var value = 0.0;
                for (var i = record.StartIndex; i < reached; i++)
                {
                    value += Math.Pow(Gamma, i - record.StartIndex) * rewards[i];
                }

                var steps = reached - record.StartIndex;
                returns.Add(new ExpectedMethodReturn
                {
                    Method = record.Method.Id,
                    Value = value,
                    Steps = steps,
                    Duration = steps,
                    Complete = complete,
                });
            }

            return returns;
        }
    }
}

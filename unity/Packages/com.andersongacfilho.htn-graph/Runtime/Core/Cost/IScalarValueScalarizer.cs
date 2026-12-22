namespace HtnGraph.Cost
{
    /// <summary>A scalarizer whose order is induced by a single real value.</summary>
    public interface IScalarValueScalarizer : IScalarizer
    {
        /// <summary>The scalar value of a cost under the weights; lower is better.</summary>
        /// <param name="cost">The cost.</param>
        /// <param name="weights">The preference.</param>
        /// <returns>The scalar value.</returns>
        /// <exception cref="System.ArgumentException">Vector and weight lengths differ.</exception>
        double Scalarize(CostVector cost, PreferenceWeights weights);
    }
}

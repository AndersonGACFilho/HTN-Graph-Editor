namespace HtnGraph.Execution
{
    using System;
    using HtnGraph.Events;
    using HtnGraph.World;

    /// <summary>Per-world channel of shared facts; the plugin never creates a static or default channel.</summary>
    public sealed class SharedFactChannel
    {
        /// <summary>Raised for each fact, in raise order, on the thread that raises it.</summary>
        public HtnEvent<SharedFact> FactRaised { get; } = new HtnEvent<SharedFact>();

        /// <summary>Publishes a fact to every subscriber.</summary>
        /// <param name="key">World-state key.</param>
        /// <param name="value">Value written.</param>
        /// <exception cref="ArgumentNullException">key is null.</exception>
        /// <exception cref="ArgumentException">key is blank.</exception>
        public void Raise(string key, WorldValue value)
        {
            FactRaised.Invoke(new SharedFact(key, value));
        }

        /// <summary>Publishes a fact to every subscriber.</summary>
        /// <param name="fact">The fact.</param>
        /// <exception cref="ArgumentNullException">The fact has no key (default value).</exception>
        public void Raise(SharedFact fact)
        {
            if (fact.Key == null)
            {
                throw new ArgumentNullException(nameof(fact), "The fact has no key");
            }

            FactRaised.Invoke(fact);
        }
    }
}

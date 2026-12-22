namespace HtnGraph.Demo
{
    using HtnGraph.Cost;

    /// <summary>Objectives of the courier demo.</summary>
    public static class CourierObjectives
    {
        /// <summary>Objectives time, risk and battery, in that order: steps walked, hazard cells crossed, battery drop.</summary>
        /// <returns>A new objective set.</returns>
        public static ObjectiveSet Create()
        {
            return new ObjectiveSet(new IObjective[]
            {
                new CounterObjective("time", CourierFacts.TimeSpent, 1),
                new CounterObjective("risk", CourierFacts.RiskTaken, 1),
                new DeltaObjective("battery", CourierFacts.Battery, -1),
            });
        }
    }
}

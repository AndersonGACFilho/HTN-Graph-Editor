namespace HtnGraph.Hddl
{
    /// <summary>A JSON number kept as written, so Int and Float values parse without loss.</summary>
    internal sealed class HddlJsonNumber
    {
        public HddlJsonNumber(string raw)
        {
            Raw = raw;
        }

        public string Raw { get; }
    }
}

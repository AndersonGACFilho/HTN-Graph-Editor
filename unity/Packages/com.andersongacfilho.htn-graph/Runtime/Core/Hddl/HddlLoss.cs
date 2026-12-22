namespace HtnGraph.Hddl
{
    /// <summary>One lost item.</summary>
    public sealed class HddlLoss
    {
        /// <summary>Creates a loss.</summary>
        /// <param name="kind">What was lost.</param>
        /// <param name="elementId">Plugin id of the element or the key.</param>
        /// <param name="detail">Human-readable description.</param>
        /// <param name="preservedInComments">Whether a structured comment carries the item.</param>
        public HddlLoss(HddlLossKind kind, string elementId, string detail, bool preservedInComments)
        {
            Kind = kind;
            ElementId = elementId;
            Detail = detail;
            PreservedInComments = preservedInComments;
        }

        /// <summary>What was lost.</summary>
        public HddlLossKind Kind { get; }

        /// <summary>Plugin id of the element (Compound, Method, Primitive) or the key, as applicable.</summary>
        public string ElementId { get; }

        /// <summary>Human-readable description, such as "Ammo Add -1".</summary>
        public string Detail { get; }

        /// <summary>Whether a structured comment carries the item for the plugin's importer.</summary>
        public bool PreservedInComments { get; }
    }
}

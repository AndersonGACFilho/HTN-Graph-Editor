namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;

    /// <summary>Everything an export lost, in emission order.</summary>
    public sealed class HddlLossReport
    {
        internal HddlLossReport(IEnumerable<HddlLoss> items)
        {
            Items = items.ToArray();
            CountByKind = Items.GroupBy(item => item.Kind).ToDictionary(group => group.Key, group => group.Count());
        }

        /// <summary>The lost items, in emission order.</summary>
        public IReadOnlyList<HddlLoss> Items { get; }

        /// <summary>Whether nothing was lost.</summary>
        public bool IsEmpty => Items.Count == 0;

        /// <summary>Count per kind.</summary>
        public IReadOnlyDictionary<HddlLossKind, int> CountByKind { get; }

        /// <summary>One line per item: "{Kind} {ElementId}: {Detail}{ (preserved)}".</summary>
        /// <returns>The text.</returns>
        public string ToText()
        {
            var text = new StringBuilder();
            foreach (var item in Items)
            {
                text.Append(item.Kind).Append(' ').Append(item.ElementId).Append(": ").Append(item.Detail)
                    .Append(item.PreservedInComments ? " (preserved)" : string.Empty).Append('\n');
            }

            return text.ToString();
        }
    }
}

namespace HtnGraph.Diagnostics
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Conditions;

    /// <summary>Formats failed conditions and id lists the way log lines show them.</summary>
    public static class HtnLogFormat
    {
        /// <summary>Comma-separated conditions inside brackets, each as Condition.ToString() (a free-logic entry as its own text), for example "[ammo > 0, has_key = true]".</summary>
        /// <param name="failed">The failed conditions.</param>
        /// <returns>The text.</returns>
        /// <exception cref="ArgumentNullException">failed is null.</exception>
        public static string Conditions(IReadOnlyList<UnsatisfiedCondition> failed)
        {
            if (failed == null)
            {
                throw new ArgumentNullException(nameof(failed));
            }

            return "[" + string.Join(", ", failed.Select(f => f.IsOpaque ? f.ToString() : f.Condition.ToString())) + "]";
        }

        /// <summary>Comma-separated ids inside brackets.</summary>
        /// <param name="ids">The ids.</param>
        /// <returns>The text.</returns>
        /// <exception cref="ArgumentNullException">ids is null.</exception>
        public static string Ids(IEnumerable<string> ids)
        {
            if (ids == null)
            {
                throw new ArgumentNullException(nameof(ids));
            }

            return "[" + string.Join(", ", ids) + "]";
        }
    }
}

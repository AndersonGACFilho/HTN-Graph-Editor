namespace HtnGraph.Domain
{
    using System;
    using System.Collections.Generic;
    using System.Collections.ObjectModel;

    /// <summary>Copies optional element collections into read-only arrays, rejecting null elements.</summary>
    internal static class Elements
    {
        public static T[] ToArray<T>(IEnumerable<T> items, string parameterName)
            where T : class
        {
            if (items == null)
            {
                return Array.Empty<T>();
            }

            var list = new List<T>();
            foreach (var item in items)
            {
                list.Add(item ?? throw new ArgumentNullException(parameterName, "An element is null"));
            }

            return list.ToArray();
        }

        public static IReadOnlyList<T> ReadOnly<T>(IEnumerable<T> items, string parameterName)
            where T : class
        {
            return new ReadOnlyCollection<T>(ToArray(items, parameterName));
        }
    }
}

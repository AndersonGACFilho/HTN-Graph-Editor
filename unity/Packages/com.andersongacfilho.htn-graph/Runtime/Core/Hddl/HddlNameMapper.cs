namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Text;

    /// <summary>Maps plugin ids and keys to valid, unique HDDL names (rule 3).</summary>
    internal sealed class HddlNameMapper
    {
        private readonly Dictionary<string, string> _map = new Dictionary<string, string>(System.StringComparer.Ordinal);
        private readonly HashSet<string> _used = new HashSet<string>(System.StringComparer.Ordinal);

        /// <summary>Original to HDDL name, in first-appearance order.</summary>
        public IReadOnlyDictionary<string, string> Map => _map;

        /// <summary>The valid HDDL form of a name, before collision suffixes.</summary>
        public static string Normalize(string name)
        {
            var text = new StringBuilder();
            foreach (var character in (name ?? string.Empty).ToLowerInvariant())
            {
                text.Append(character == '.' ? '-' : (character >= 'a' && character <= 'z') || (character >= '0' && character <= '9') || character == '_' || character == '-' ? character : '_');
            }

            if (text.Length == 0 || text[0] < 'a' || text[0] > 'z')
            {
                text.Insert(0, 'x');
            }

            return text.ToString();
        }

        /// <summary>Plugin id of an imported HDDL name: lower case, '-' and any character outside [a-z0-9_] become '_', "t_" when the first character is not a letter.</summary>
        public static string ToId(string name)
        {
            var id = new System.Text.StringBuilder();
            foreach (var character in name.ToLowerInvariant())
            {
                id.Append((character >= 'a' && character <= 'z') || (character >= '0' && character <= '9') || character == '_' ? character : '_');
            }

            var text = id.ToString();
            return text.Length > 0 && text[0] >= 'a' && text[0] <= 'z' ? text : "t_" + text;
        }

        /// <summary>Maps a name, adding "-2", "-3"… on collision; the same original always maps to the same name.</summary>
        public string Get(string original)
        {
            if (_map.TryGetValue(original, out var mapped))
            {
                return mapped;
            }

            var basis = Normalize(original);
            mapped = basis;
            for (var suffix = 2; _used.Contains(mapped); suffix++)
            {
                mapped = basis + "-" + suffix;
            }

            _used.Add(mapped);
            _map.Add(original, mapped);
            return mapped;
        }
    }
}

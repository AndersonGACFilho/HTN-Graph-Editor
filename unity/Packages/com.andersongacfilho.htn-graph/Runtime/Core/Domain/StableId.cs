namespace HtnGraph.Domain
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>Grammar and helpers for stable IDs.</summary>
    public static class StableId
    {
        private const string Segment = "[a-z][a-z0-9_]*";

        private static readonly Regex SegmentPattern =
            new Regex(@"\A" + Segment + @"\z", RegexOptions.CultureInvariant);

        private static readonly Regex TaskIdPattern =
            new Regex(@"\A" + Segment + "(/" + Segment + @")*\z", RegexOptions.CultureInvariant);

        private static readonly Regex MethodIdPattern =
            new Regex(@"\A" + Segment + "(/" + Segment + @")*\." + Segment + @"\z", RegexOptions.CultureInvariant);

        /// <summary>Whether text is one segment: [a-z][a-z0-9_]*.</summary>
        /// <param name="text">The text, or null.</param>
        /// <returns>Whether it is a segment.</returns>
        public static bool IsValidSegment(string text)
        {
            return text != null && SegmentPattern.IsMatch(text);
        }

        /// <summary>Whether text is a task ID: segment("/"segment)*.</summary>
        /// <param name="text">The text, or null.</param>
        /// <returns>Whether it is a task ID.</returns>
        public static bool IsValidTaskId(string text)
        {
            return text != null && TaskIdPattern.IsMatch(text);
        }

        /// <summary>Whether text is a method ID: taskId "." segment.</summary>
        /// <param name="text">The text, or null.</param>
        /// <returns>Whether it is a method ID.</returns>
        public static bool IsValidMethodId(string text)
        {
            return text != null && MethodIdPattern.IsMatch(text);
        }

        /// <summary>
        /// Derives a segment from a display name: diacritics removed, lowercase, each run of other
        /// characters replaced by one underscore, underscores trimmed.
        /// </summary>
        /// <param name="name">The display name.</param>
        /// <returns>The segment.</returns>
        /// <exception cref="ArgumentNullException">name is null.</exception>
        /// <exception cref="ArgumentException">No valid segment can be derived.</exception>
        public static string FromName(string name)
        {
            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            var withoutMarks = new StringBuilder();
            foreach (var character in name.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                {
                    withoutMarks.Append(character);
                }
            }

            var segment = new StringBuilder();
            var pendingSeparator = false;
            foreach (var character in withoutMarks.ToString().ToLowerInvariant())
            {
                var isAllowed = (character >= 'a' && character <= 'z') || (character >= '0' && character <= '9');
                if (!isAllowed)
                {
                    pendingSeparator = true;
                    continue;
                }

                if (pendingSeparator && segment.Length > 0)
                {
                    segment.Append('_');
                }

                pendingSeparator = false;
                segment.Append(character);
            }

            var result = segment.ToString();
            if (!IsValidSegment(result))
            {
                throw new ArgumentException("Cannot derive a stable ID from the name '" + name + "'", nameof(name));
            }

            return result;
        }

        /// <summary>
        /// Prefixes a task or method ID with a qualifier path: Qualify("combat", "attack.shoot") is
        /// "combat/attack.shoot".
        /// </summary>
        /// <param name="prefix">A task ID.</param>
        /// <param name="id">A task ID or a method ID.</param>
        /// <returns>The qualified ID.</returns>
        /// <exception cref="ArgumentException">prefix is not a task ID, or id is neither a task nor a method ID.</exception>
        public static string Qualify(string prefix, string id)
        {
            if (!IsValidTaskId(prefix))
            {
                throw new ArgumentException("Invalid qualifier '" + prefix + "': expected a task ID", nameof(prefix));
            }

            if (!IsValidTaskId(id) && !IsValidMethodId(id))
            {
                throw new ArgumentException("Invalid ID '" + id + "': expected a task ID or a method ID", nameof(id));
            }

            return prefix + "/" + id;
        }

        internal static string RequireTaskId(string id)
        {
            var trimmed = id?.Trim();
            if (!IsValidTaskId(trimmed))
            {
                throw Problem("Invalid task ID '" + id
                    + "': expected lowercase letters, digits and underscores, segments separated by '/'");
            }

            return trimmed;
        }

        internal static string RequireMethodId(string id)
        {
            var trimmed = id?.Trim();
            if (!IsValidMethodId(trimmed))
            {
                throw Problem("Invalid method ID '" + id
                    + "': expected compound.method in lowercase letters, digits and underscores");
            }

            return trimmed;
        }

        internal static string RequireDomainId(string id)
        {
            var trimmed = id?.Trim();
            if (!IsValidSegment(trimmed))
            {
                throw Problem("Invalid domain ID '" + id
                    + "': expected one segment of lowercase letters, digits and underscores");
            }

            return trimmed;
        }

        internal static string RequireName(string name, string kind, string id)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw Problem("Blank name for " + kind + " '" + id + "'");
            }

            return name.Trim();
        }

        internal static DomainDefinitionException Problem(string problem)
        {
            return new DomainDefinitionException(new[] { problem });
        }
    }
}

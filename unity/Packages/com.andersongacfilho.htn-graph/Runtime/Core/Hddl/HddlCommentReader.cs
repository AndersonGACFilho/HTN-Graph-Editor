namespace HtnGraph.Hddl
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Reads "; @htn" comments and decodes the values, constraints and effect sets they carry.</summary>
    internal static class HddlCommentReader
    {
        /// <summary>The format marker this importer reads.</summary>
        public const string Marker = "; @htn-graph format=1";

        /// <summary>Whether the first non-blank line is a format marker, and which.</summary>
        /// <param name="text">The file text.</param>
        /// <returns>1 for the supported marker, 0 for none, -1 for another format version.</returns>
        public static int ReadMarker(string text)
        {
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (line == Marker)
                {
                    return 1;
                }

                return line.StartsWith("; @htn-graph format=", StringComparison.Ordinal) ? -1 : 0;
            }

            return 0;
        }

        /// <summary>Parses "; @htn {json}" into its object.</summary>
        /// <param name="comment">The comment line, or null.</param>
        /// <param name="data">The object.</param>
        /// <returns>False when the line is not an @htn comment.</returns>
        /// <exception cref="FormatException">The JSON is malformed or not an object.</exception>
        public static bool TryRead(string comment, out Dictionary<string, object> data)
        {
            data = null;
            var body = comment?.TrimStart(';').Trim();
            if (body == null || !body.StartsWith("@htn ", StringComparison.Ordinal))
            {
                return false;
            }

            data = HddlCommentJson.Parse(body.Substring(5)) as Dictionary<string, object>
                ?? throw new FormatException("The comment is not a JSON object.");
            return true;
        }

        public static string String(Dictionary<string, object> data, string key)
        {
            return data.TryGetValue(key, out var value) ? value as string : null;
        }

        public static bool Bool(Dictionary<string, object> data, string key)
        {
            return data.TryGetValue(key, out var value) && value is bool flag && flag;
        }

        public static List<object> List(Dictionary<string, object> data, string key)
        {
            return data.TryGetValue(key, out var value) && value is List<object> list
                ? list
                : throw new FormatException("Member '" + key + "' is not an array.");
        }

        public static WorldValue Value(object json)
        {
            var data = json as Dictionary<string, object> ?? throw new FormatException("A value is not an object.");
            var raw = data.TryGetValue("value", out var value) ? value : null;
            switch (String(data, "kind"))
            {
                case "Bool" when raw is bool flag:
                    return WorldValue.FromBool(flag);
                case "Int" when raw is HddlJsonNumber number:
                    return WorldValue.FromInt(long.Parse(number.Raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
                case "Float" when raw is HddlJsonNumber number:
                    return WorldValue.FromFloat(double.Parse(number.Raw, NumberStyles.Float, CultureInfo.InvariantCulture));
                case "String" when raw is string text:
                    return WorldValue.FromString(text);
                default:
                    throw new FormatException("A value has an unknown kind or a mismatched value.");
            }
        }

        public static Constraint Constraint(object json)
        {
            var data = json as Dictionary<string, object> ?? throw new FormatException("A constraint is not an object.");
            var conditions = new List<Condition>();
            foreach (var item in List(data, "conditions"))
            {
                var condition = item as Dictionary<string, object> ?? throw new FormatException("A condition is not an object.");
                conditions.Add(new Condition(Key(condition), Parse<ConditionOperator>(String(condition, "op")), Value(condition.TryGetValue("value", out var v) ? v : null)));
            }

            return new Constraint(Name(data), conditions);
        }

        public static EffectSet EffectSet(object json)
        {
            var data = json as Dictionary<string, object> ?? throw new FormatException("An effect set is not an object.");
            var effects = new List<Effect>();
            foreach (var item in List(data, "effects"))
            {
                var effect = item as Dictionary<string, object> ?? throw new FormatException("An effect is not an object.");
                var op = Parse<EffectOperator>(String(effect, "op"));
                var value = effect.TryGetValue("value", out var v) && v != null ? Value(v) : default;
                WorldValue? fallback = effect.TryGetValue("default", out var d) && d != null ? Value(d) : (WorldValue?)null;
                effects.Add(new Effect(Key(effect), op, value, fallback));
            }

            return new EffectSet(Name(data), Parse<EffectType>(String(data, "type")), effects);
        }

        private static string Key(Dictionary<string, object> data)
        {
            var key = String(data, "key");
            return string.IsNullOrEmpty(key) ? throw new FormatException("A key is missing.") : key;
        }

        private static string Name(Dictionary<string, object> data)
        {
            var name = String(data, "name");
            return string.IsNullOrWhiteSpace(name) ? throw new FormatException("A name is missing.") : name;
        }

        private static T Parse<T>(string text)
            where T : struct
        {
            return text != null && Enum.TryParse<T>(text, false, out var value) && Enum.IsDefined(typeof(T), value)
                ? value
                : throw new FormatException("Unknown " + typeof(T).Name + " '" + text + "'.");
        }
    }
}

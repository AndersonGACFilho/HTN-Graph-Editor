namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>
    /// Minimal RFC 8259 writer and reader for the structured comments. The writer takes pre-built JSON fragments; the
    /// reader returns dictionaries, lists, strings, <see cref="HddlJsonNumber"/>, booleans and null.
    /// </summary>
    internal static class HddlCommentJson
    {
        public static string Object(params (string Key, string Json)[] members)
        {
            return "{" + string.Join(",", members.Select(m => String(m.Key) + ":" + m.Json)) + "}";
        }

        public static string Array(IEnumerable<string> items)
        {
            return "[" + string.Join(",", items) + "]";
        }

        public static string String(string value)
        {
            if (value == null)
            {
                return "null";
            }

            var text = new StringBuilder("\"");
            foreach (var character in value)
            {
                switch (character)
                {
                    case '"':
                        text.Append("\\\"");
                        break;
                    case '\\':
                        text.Append("\\\\");
                        break;
                    case '\n':
                        text.Append("\\n");
                        break;
                    case '\r':
                        text.Append("\\r");
                        break;
                    case '\t':
                        text.Append("\\t");
                        break;
                    default:
                        if (character < 0x20)
                        {
                            text.Append("\\u").Append(((int)character).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            text.Append(character);
                        }

                        break;
                }
            }

            return text.Append('"').ToString();
        }

        public static string Bool(bool value)
        {
            return value ? "true" : "false";
        }

        public static string Value(WorldValue value)
        {
            string json;
            switch (value.Kind)
            {
                case WorldValueKind.Bool:
                    json = Bool(value.AsBool());
                    break;
                case WorldValueKind.Int:
                    json = value.AsInt().ToString(CultureInfo.InvariantCulture);
                    break;
                case WorldValueKind.Float:
                    json = value.AsFloat().ToString("R", CultureInfo.InvariantCulture);
                    break;
                default:
                    json = String(value.AsString());
                    break;
            }

            return Object(("kind", String(value.Kind.ToString())), ("value", json));
        }

        public static string Constraint(Constraint constraint)
        {
            return Object(
                ("name", String(constraint.Name)),
                ("conditions", Array(constraint.Conditions.Select(c => Object(("key", String(c.Key)), ("op", String(c.Operator.ToString())), ("value", Value(c.Expected)))))));
        }

        public static string EffectSet(EffectSet set)
        {
            return Object(
                ("name", String(set.Name)),
                ("type", String(set.Type.ToString())),
                ("effects", Array(set.Effects.Select(e => Object(
                    ("key", String(e.Key)),
                    ("op", String(e.Operator.ToString())),
                    ("value", e.Operator == EffectOperator.Not ? "null" : Value(e.Value)),
                    ("default", e.Default.HasValue ? Value(e.Default.Value) : "null"))))));
        }

        /// <summary>Parses one JSON value that fills the whole text.</summary>
        /// <param name="json">The text.</param>
        /// <returns>The value.</returns>
        /// <exception cref="System.FormatException">The text is not one JSON value.</exception>
        public static object Parse(string json)
        {
            var index = 0;
            var value = ReadValue(json, ref index);
            SkipSpace(json, ref index);
            if (index != json.Length)
            {
                throw new System.FormatException("Unexpected text at " + index + ".");
            }

            return value;
        }

        private static object ReadValue(string json, ref int index)
        {
            SkipSpace(json, ref index);
            if (index >= json.Length)
            {
                throw new System.FormatException("Unexpected end.");
            }

            switch (json[index])
            {
                case '{':
                    return ReadObject(json, ref index);
                case '[':
                    return ReadArray(json, ref index);
                case '"':
                    return ReadString(json, ref index);
                case 't':
                    return ReadWord(json, ref index, "true", true);
                case 'f':
                    return ReadWord(json, ref index, "false", false);
                case 'n':
                    return ReadWord(json, ref index, "null", null);
                default:
                    return ReadNumber(json, ref index);
            }
        }

        private static Dictionary<string, object> ReadObject(string json, ref int index)
        {
            var result = new Dictionary<string, object>(System.StringComparer.Ordinal);
            index++;
            SkipSpace(json, ref index);
            if (index < json.Length && json[index] == '}')
            {
                index++;
                return result;
            }

            while (true)
            {
                SkipSpace(json, ref index);
                if (index >= json.Length || json[index] != '"')
                {
                    throw new System.FormatException("Expected a member name at " + index + ".");
                }

                var key = ReadString(json, ref index);
                SkipSpace(json, ref index);
                Expect(json, ref index, ':');
                result[key] = ReadValue(json, ref index);
                SkipSpace(json, ref index);
                if (index < json.Length && json[index] == ',')
                {
                    index++;
                    continue;
                }

                Expect(json, ref index, '}');
                return result;
            }
        }

        private static List<object> ReadArray(string json, ref int index)
        {
            var result = new List<object>();
            index++;
            SkipSpace(json, ref index);
            if (index < json.Length && json[index] == ']')
            {
                index++;
                return result;
            }

            while (true)
            {
                result.Add(ReadValue(json, ref index));
                SkipSpace(json, ref index);
                if (index < json.Length && json[index] == ',')
                {
                    index++;
                    continue;
                }

                Expect(json, ref index, ']');
                return result;
            }
        }

        private static string ReadString(string json, ref int index)
        {
            var text = new StringBuilder();
            index++;
            while (index < json.Length)
            {
                var character = json[index++];
                if (character == '"')
                {
                    return text.ToString();
                }

                if (character != '\\')
                {
                    text.Append(character);
                    continue;
                }

                if (index >= json.Length)
                {
                    break;
                }

                var escape = json[index++];
                switch (escape)
                {
                    case '"':
                    case '\\':
                    case '/':
                        text.Append(escape);
                        break;
                    case 'b':
                        text.Append('\b');
                        break;
                    case 'f':
                        text.Append('\f');
                        break;
                    case 'n':
                        text.Append('\n');
                        break;
                    case 'r':
                        text.Append('\r');
                        break;
                    case 't':
                        text.Append('\t');
                        break;
                    case 'u' when index + 4 <= json.Length:
                        text.Append((char)int.Parse(json.Substring(index, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        index += 4;
                        break;
                    default:
                        throw new System.FormatException("Bad escape at " + index + ".");
                }
            }

            throw new System.FormatException("Unterminated string.");
        }

        private static object ReadWord(string json, ref int index, string word, object value)
        {
            if (string.CompareOrdinal(json, index, word, 0, word.Length) != 0)
            {
                throw new System.FormatException("Unexpected text at " + index + ".");
            }

            index += word.Length;
            return value;
        }

        private static HddlJsonNumber ReadNumber(string json, ref int index)
        {
            var start = index;
            while (index < json.Length && "+-0123456789.eE".IndexOf(json[index]) >= 0)
            {
                index++;
            }

            if (index == start)
            {
                throw new System.FormatException("Unexpected character at " + index + ".");
            }

            return new HddlJsonNumber(json.Substring(start, index - start));
        }

        private static void Expect(string json, ref int index, char expected)
        {
            if (index >= json.Length || json[index] != expected)
            {
                throw new System.FormatException("Expected '" + expected + "' at " + index + ".");
            }

            index++;
        }

        private static void SkipSpace(string json, ref int index)
        {
            while (index < json.Length && char.IsWhiteSpace(json[index]))
            {
                index++;
            }
        }
    }
}

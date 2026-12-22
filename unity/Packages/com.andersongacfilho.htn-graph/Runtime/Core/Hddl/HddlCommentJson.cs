namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using HtnGraph.Conditions;
    using HtnGraph.Effects;
    using HtnGraph.World;

    /// <summary>Minimal RFC 8259 writer for the structured comments; values are pre-built JSON fragments.</summary>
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
    }
}

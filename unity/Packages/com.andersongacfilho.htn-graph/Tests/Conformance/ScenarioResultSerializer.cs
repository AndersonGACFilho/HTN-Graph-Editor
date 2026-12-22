namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Globalization;
    using System.IO;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Serialization;

    /// <summary>Writes a ScenarioResult part as canonical JSON text for comparison.</summary>
    public static class ScenarioResultSerializer
    {
        private const int FloatDecimals = 6;

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            NullValueHandling = NullValueHandling.Include,
            Culture = CultureInfo.InvariantCulture,
            Converters = { new RoundedDoubleConverter() },
        };

        /// <summary>
        /// Canonical JSON of any result part (property order fixed, floats rounded to 6 decimals,
        /// indented).
        /// </summary>
        /// <param name="resultPart">The part to write; any object of the result shape, or null.</param>
        /// <returns>Indented JSON with two spaces and LF line ends.</returns>
        public static string Serialize(object resultPart)
        {
            var serializer = JsonSerializer.Create(Settings);
            using (var text = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" })
            {
                using (var writer = new JsonTextWriter(text))
                {
                    writer.Formatting = Formatting.Indented;
                    writer.Indentation = 2;
                    writer.IndentChar = ' ';
                    serializer.Serialize(writer, resultPart);
                }

                return text.ToString().Replace("\r\n", "\n");
            }
        }

        private sealed class RoundedDoubleConverter : JsonConverter
        {
            public override bool CanRead => false;

            public override bool CanConvert(Type objectType)
            {
                return objectType == typeof(double) || objectType == typeof(double?);
            }

            public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
            {
                if (value == null)
                {
                    writer.WriteNull();
                    return;
                }

                writer.WriteValue(Math.Round((double)value, FloatDecimals, MidpointRounding.ToEven));
            }

            public override object ReadJson(
                JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
            {
                throw new NotSupportedException();
            }
        }
    }
}

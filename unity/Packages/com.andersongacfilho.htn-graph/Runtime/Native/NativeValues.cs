namespace HtnGraph.Native
{
    using System;
    using System.Text;
    using HtnGraph.World;

    /// <summary>Conversions between managed values and their C ABI forms.</summary>
    internal static class NativeValues
    {
        /// <summary>Returns the C ABI form of a Bool, Int or Float value.</summary>
        /// <exception cref="NotSupportedException">The value is a String.</exception>
        public static HtnNativeValue ToNative(WorldValue value)
        {
            switch (value.Kind)
            {
                case WorldValueKind.Bool:
                    return new HtnNativeValue { Kind = (int)WorldValueKind.Bool, Int = value.AsBool() ? 1 : 0 };
                case WorldValueKind.Int:
                    return new HtnNativeValue { Kind = (int)WorldValueKind.Int, Int = value.AsInt() };
                case WorldValueKind.Float:
                    return new HtnNativeValue { Kind = (int)WorldValueKind.Float, Float = value.AsFloat() };
                default:
                    throw new NotSupportedException("String values are not supported by the native core yet.");
            }
        }

        /// <summary>Returns the managed form of a C ABI value.</summary>
        public static WorldValue FromNative(HtnNativeValue value)
        {
            switch ((WorldValueKind)value.Kind)
            {
                case WorldValueKind.Bool:
                    return WorldValue.FromBool(value.Int != 0);
                case WorldValueKind.Int:
                    return WorldValue.FromInt(value.Int);
                default:
                    return WorldValue.FromFloat(value.Float);
            }
        }

        /// <summary>Returns <paramref name="text"/> as null-terminated UTF-8.</summary>
        public static byte[] Utf8(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            var bytes = new byte[Encoding.UTF8.GetByteCount(text) + 1];
            Encoding.UTF8.GetBytes(text, 0, text.Length, bytes, 0);
            return bytes;
        }
    }
}

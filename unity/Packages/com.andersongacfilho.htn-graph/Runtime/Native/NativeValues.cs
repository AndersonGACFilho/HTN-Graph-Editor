namespace HtnGraph.Native
{
    using System;
    using System.Text;
    using HtnGraph.World;

    /// <summary>Conversions between managed values and their C ABI forms, and UTF-8 text in and out.</summary>
    internal static class NativeValues
    {
        private const int InitialTextCapacity = 64;

        /// <summary>Copies native text into <paramref name="buffer"/>; returns the status and the text length.</summary>
        /// <param name="buffer">Caller buffer.</param>
        /// <param name="capacity">Its size in bytes.</param>
        /// <param name="length">The text length in bytes, even when the buffer is too small.</param>
        /// <returns>The status of the native call.</returns>
        internal delegate int TextCopy(byte[] buffer, int capacity, out int length);

        /// <summary>Returns the C ABI form of a Bool, Int or Float value, or of a String with its interned id.</summary>
        /// <param name="value">The value.</param>
        /// <param name="stringId">The id of a String's text (ignored for other kinds).</param>
        /// <returns>The C ABI value.</returns>
        public static HtnNativeValue ToNative(WorldValue value, int stringId)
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
                    return new HtnNativeValue { Kind = (int)WorldValueKind.String, Int = stringId };
            }
        }

        /// <summary>Returns the managed form of a C ABI value; a String's text is read from <paramref name="state"/>.</summary>
        /// <param name="value">The C ABI value.</param>
        /// <param name="state">The state whose strings the value's id refers to.</param>
        /// <returns>The managed value.</returns>
        public static WorldValue FromNative(HtnNativeValue value, IntPtr state)
        {
            switch ((WorldValueKind)value.Kind)
            {
                case WorldValueKind.Bool:
                    return WorldValue.FromBool(value.Int != 0);
                case WorldValueKind.Int:
                    return WorldValue.FromInt(value.Int);
                case WorldValueKind.Float:
                    return WorldValue.FromFloat(value.Float);
                default:
                    var id = (int)value.Int;
                    return WorldValue.FromString(ReadText((byte[] buffer, int capacity, out int length)
                        => HtnNative.StateStringUtf8(state, id, buffer, capacity, out length)));
            }
        }

        /// <summary>Returns <paramref name="text"/> as null-terminated UTF-8.</summary>
        /// <param name="text">The text.</param>
        /// <returns>The bytes, terminator included.</returns>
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

        /// <summary>Reads native text, growing the buffer once when the first one is too small.</summary>
        /// <param name="copy">The native call that copies the text.</param>
        /// <returns>The text; empty when the call fails for another reason.</returns>
        public static string ReadText(TextCopy copy)
        {
            var buffer = new byte[InitialTextCapacity];
            var status = copy(buffer, buffer.Length, out var length);
            if (status == (int)HtnNativeStatus.Capacity)
            {
                buffer = new byte[length + 1];
                status = copy(buffer, buffer.Length, out length);
            }

            return status == (int)HtnNativeStatus.Ok ? Encoding.UTF8.GetString(buffer, 0, length) : string.Empty;
        }

        /// <summary>
        /// Runs a lookup that copies a message only when it fails with
        /// <see cref="HtnNativeStatus.NotFound"/>: null on success, otherwise the message.
        /// </summary>
        /// <param name="lookup">The native lookup.</param>
        /// <returns>Null when found; the not-found message otherwise.</returns>
        public static string ReadMessage(TextCopy lookup)
        {
            var buffer = new byte[InitialTextCapacity];
            var status = lookup(buffer, buffer.Length, out var length);
            if (status == (int)HtnNativeStatus.Ok)
            {
                return null;
            }

            if (status != (int)HtnNativeStatus.NotFound)
            {
                throw new ArgumentException("Native HTN call failed with status " + (HtnNativeStatus)status + ".");
            }

            if (length >= buffer.Length)
            {
                buffer = new byte[length + 1];
                lookup(buffer, buffer.Length, out length);
            }

            return Encoding.UTF8.GetString(buffer, 0, length);
        }
    }
}

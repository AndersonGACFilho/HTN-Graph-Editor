namespace HtnGraph.Tests.Native
{
    using System;
    using HtnGraph.Native;
    using HtnGraph.World;
    using NUnit.Framework;

    /// <summary>Tests of the native world state wrapper.</summary>
    public class NativeWorldStateTests
    {
        /// <summary>A Float written is read back with its kind and payload.</summary>
        [Test]
        public void Set_Float_TryGetReturnsIt()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("speed");
            using var state = new NativeWorldState(domain);
            state.Set(key, WorldValue.FromFloat(2.5));
            state.TryGet(key, out var value);

            Assert.That(value, Is.EqualTo(WorldValue.FromFloat(2.5)));
        }

        /// <summary>A key never written is missing.</summary>
        [Test]
        public void TryGet_KeyNeverWritten_ReturnsFalse()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("speed");
            using var state = new NativeWorldState(domain);

            Assert.That(state.TryGet(key, out _), Is.False);
        }

        /// <summary>String values are not in the native core yet.</summary>
        [Test]
        public void Set_String_ThrowsNotSupportedException()
        {
            using var domain = new NativeDomain();
            var key = domain.InternKey("name");
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.Set(key, WorldValue.FromString("bob")), Throws.TypeOf<NotSupportedException>());
        }

        /// <summary>A key id the domain never interned is rejected.</summary>
        [Test]
        public void Set_UnknownKey_ThrowsArgumentOutOfRange()
        {
            using var domain = new NativeDomain();
            using var state = new NativeWorldState(domain);

            Assert.That(() => state.Set(3, WorldValue.FromInt(1)), Throws.TypeOf<ArgumentOutOfRangeException>());
        }
    }
}

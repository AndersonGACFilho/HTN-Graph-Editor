namespace HtnGraph.Tests.Native
{
    using HtnGraph.Native;

    /// <summary>Finds tasks of a native domain by ID, for roots and expectations.</summary>
    internal static class NativeTasks
    {
        /// <summary>The primitive with this ID.</summary>
        public static NativeTaskRef Primitive(NativeDomain domain, string id)
        {
            domain.TryGetPrimitive(id, out var index);
            return NativeTaskRef.Primitive(index);
        }

        /// <summary>The compound with this ID.</summary>
        public static NativeTaskRef Compound(NativeDomain domain, string id)
        {
            domain.TryGetCompound(id, out var index);
            return NativeTaskRef.Compound(index);
        }
    }
}

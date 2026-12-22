namespace System.Runtime.InteropServices
{
    /// <summary>
    /// Declares the .NET 5 attribute that Unity's class libraries lack, so the compiler accepts
    /// <c>delegate* unmanaged</c> pointers to static methods. Unity 6 Mono and IL2CPP recognize it
    /// by name (verified in #146); it must stay in this namespace.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    internal sealed class UnmanagedCallersOnlyAttribute : Attribute
    {
        /// <summary>Calling conventions of the native caller.</summary>
        public Type[] CallConvs;

        /// <summary>Unused; required by the compiler's attribute shape.</summary>
        public string EntryPoint;
    }
}

namespace HtnGraph.Native
{
    using System.Runtime.InteropServices;

    /// <summary>Blittable mirror of <c>htn_issue</c> (8 bytes): the severity and element kind of a validation issue.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct HtnNativeIssue
    {
        /// <summary>The order of <c>ValidationSeverity</c>.</summary>
        public int Severity;

        /// <summary>The order of <c>ValidationElementKind</c>.</summary>
        public int ElementKind;
    }
}

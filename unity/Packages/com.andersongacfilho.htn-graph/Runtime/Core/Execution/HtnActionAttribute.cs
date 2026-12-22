namespace HtnGraph.Execution
{
    using System;

    /// <summary>Declares the stable ID of an action class.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class HtnActionAttribute : Attribute
    {
        /// <summary>Declares the ID.</summary>
        /// <param name="id">Stable action ID, for example "htn.navigate_to".</param>
        public HtnActionAttribute(string id)
        {
            Id = id;
        }

        /// <summary>Stable action ID, for example "htn.navigate_to".</summary>
        public string Id { get; }
    }
}

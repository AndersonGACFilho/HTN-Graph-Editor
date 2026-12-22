namespace HtnGraph.Preferences
{
    using System;

    /// <summary>Marks a public IPreferenceSource implementation so tools can list it by type.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class PreferenceSourceAttribute : Attribute
    {
        /// <summary>Marks the class.</summary>
        /// <param name="displayName">Name shown by tools.</param>
        public PreferenceSourceAttribute(string displayName)
        {
            DisplayName = displayName;
        }

        /// <summary>Name shown by tools.</summary>
        public string DisplayName { get; }
    }
}

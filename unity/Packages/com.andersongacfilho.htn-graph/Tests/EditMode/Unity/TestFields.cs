namespace HtnGraph.Tests.Unity
{
    using System.Reflection;

    /// <summary>Sets private serialized fields, as the inspector would.</summary>
    internal static class TestFields
    {
        public static T Set<T>(T target, string field, object value)
        {
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
            return target;
        }
    }
}

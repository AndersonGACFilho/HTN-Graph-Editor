namespace HtnGraph.Tests.Editor
{
    using System.Linq;
    using HtnGraph.Editor;
    using HtnGraph.Tests.Unity;
    using HtnGraph.Unity;
    using NUnit.Framework;

    /// <summary>Tests of the strategy dropdown's choices.</summary>
    public class MethodSelectionOptionDrawerTests
    {
        /// <summary>The three built-in options are listed, Depth First first.</summary>
        [Test]
        public void ListChoices_IncludesBuiltInOptions()
        {
            var labels = MethodSelectionOptionDrawer.ListChoices().Select(choice => choice.Label).ToList();

            Assert.That(labels.Take(1).Concat(labels.Intersect(new[] { "Random", "Declared Heuristic" })), Is.EqualTo(new[] { "Depth First", "Declared Heuristic", "Random" }));
        }

        /// <summary>A [Serializable] user strategy is listed and wrapped.</summary>
        [Test]
        public void ListChoices_IncludesSerializableUserStrategy()
        {
            Assert.That(
                MethodSelectionOptionDrawer.ListChoices().Any(choice => choice.Type == typeof(SerializableTestStrategy) && choice.Wraps),
                Is.True);
        }

        /// <summary>A strategy without a parameterless constructor is not listed.</summary>
        [Test]
        public void ListChoices_ExcludesStrategyWithoutParameterlessConstructor()
        {
            Assert.That(MethodSelectionOptionDrawer.ListChoices().Select(choice => choice.Type), Has.No.Member(typeof(ParameterizedTestStrategy)));
        }

        /// <summary>The wrapper option itself is not a choice.</summary>
        [Test]
        public void ListChoices_ExcludesSerializedStrategyOption()
        {
            Assert.That(MethodSelectionOptionDrawer.ListChoices().Select(choice => choice.Type), Has.No.Member(typeof(SerializedStrategyOption)));
        }
    }
}

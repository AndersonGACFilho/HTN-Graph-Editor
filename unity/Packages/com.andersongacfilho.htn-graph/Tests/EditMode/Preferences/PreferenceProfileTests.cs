namespace HtnGraph.Tests.Preferences
{
    using System;
    using System.Collections.Generic;
    using HtnGraph.Preferences;
    using NUnit.Framework;
    using static PreferenceTestData;

    /// <summary>Tests of profiles by objective name.</summary>
    public class PreferenceProfileTests
    {
        /// <summary>The worked example: {risk: 3, time: 1} over (time, risk, energy) gives [0.25, 0.75, 0].</summary>
        [Test]
        public void Resolve_ProfileByName_FollowsObjectiveSetOrder()
        {
            Assert.That(Cautious.Resolve(Objectives).ToArray(), Is.EqualTo(new[] { 0.25, 0.75, 0.0 }));
        }

        /// <summary>An objective the profile does not name gets 0.</summary>
        [Test]
        public void Resolve_AbsentObjective_GetsZero()
        {
            Assert.That(Aggressive.Resolve(Objectives)[2], Is.EqualTo(0.0));
        }

        /// <summary>A typo never becomes weight 0.</summary>
        [Test]
        public void Resolve_UnknownObjective_ThrowsArgumentException()
        {
            Assert.That(
                () => Profile("Typo", ("rsik", 1)).Resolve(Objectives),
                Throws.ArgumentException.With.Message.EqualTo("Profile 'Typo' names unknown objective 'rsik'; known: time, risk, energy."));
        }

        /// <summary>
        /// Zero weight on every objective is rejected. A profile with a positive weight on a known
        /// objective cannot resolve to all zeros, so the constructor is where this check fires.
        /// </summary>
        [Test]
        public void Resolve_AllResolvedWeightsZero_ThrowsArgumentException()
        {
            Assert.That(
                () => Profile("Idle", ("time", 0), ("risk", 0)).Resolve(Objectives),
                Throws.ArgumentException.With.Message.EqualTo("Profile 'Idle' gives zero weight to every objective in the set."));
        }

        /// <summary>A negative weight is rejected.</summary>
        [Test]
        public void Constructor_NegativeWeight_ThrowsArgumentException()
        {
            Assert.That(
                () => Profile("Bad", ("time", -1)),
                Throws.ArgumentException.With.Message.EqualTo("Profile 'Bad' gives 'time' the invalid weight -1."));
        }

        /// <summary>An empty map is rejected.</summary>
        [Test]
        public void Constructor_EmptyMap_ThrowsArgumentException()
        {
            Assert.That(
                () => new PreferenceProfile("Empty", new Dictionary<string, double>()),
                Throws.ArgumentException.With.Message.EqualTo("A preference profile requires a name and at least one weight."));
        }
    }
}

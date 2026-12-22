namespace HtnGraph.Tests.Unity
{
    using HtnGraph.Diagnostics;
    using HtnGraph.Unity;
    using NUnit.Framework;
    using UnityEngine;
    using UnityEngine.TestTools;

    /// <summary>Tests of the console logger's routing, prefix and filtering.</summary>
    public class UnityHtnLoggerTests
    {
        /// <summary>Warnings go to LogWarning.</summary>
        [Test]
        public void Log_Warning_UsesLogWarning()
        {
            LogAssert.Expect(LogType.Warning, "[HTN] careful");
            new UnityHtnLogger(HtnLogLevel.Debug, null).Log(HtnLogLevel.Warning, "careful");

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Errors go to LogError.</summary>
        [Test]
        public void Log_Error_UsesLogError()
        {
            LogAssert.Expect(LogType.Error, "[HTN] broken");
            new UnityHtnLogger(HtnLogLevel.Debug, null).Log(HtnLogLevel.Error, "broken");

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Info lines carry the [HTN] prefix.</summary>
        [Test]
        public void Log_Info_PrefixesHtn()
        {
            LogAssert.Expect(LogType.Log, "[HTN] planned");
            new UnityHtnLogger(HtnLogLevel.Debug, null).Log(HtnLogLevel.Info, "planned");

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>Levels below the minimum are disabled.</summary>
        [Test]
        public void IsEnabled_BelowMinimum_ReturnsFalse()
        {
            Assert.That(new UnityHtnLogger(HtnLogLevel.Warning, null).IsEnabled(HtnLogLevel.Info), Is.False);
        }
    }
}

namespace HtnGraph.Tests.Conformance
{
    using System;

    /// <summary>Malformed fixture: names the file and the JSON path of the problem.</summary>
    public sealed class ScenarioFormatException : Exception
    {
        /// <summary>Creates the exception with the message "&lt;fileName&gt;: &lt;jsonPath&gt;: &lt;problem&gt;".</summary>
        /// <param name="fileName">Fixture file name.</param>
        /// <param name="jsonPath">JSON path of the problem, starting with "$".</param>
        /// <param name="problem">What is wrong.</param>
        public ScenarioFormatException(string fileName, string jsonPath, string problem)
            : base(fileName + ": " + jsonPath + ": " + problem)
        {
            FileName = fileName;
            JsonPath = jsonPath;
        }

        /// <summary>Fixture file name.</summary>
        public string FileName { get; }

        /// <summary>JSON path of the problem.</summary>
        public string JsonPath { get; }
    }
}

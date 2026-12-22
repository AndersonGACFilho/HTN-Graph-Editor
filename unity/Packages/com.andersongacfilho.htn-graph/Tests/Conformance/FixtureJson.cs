namespace HtnGraph.Tests.Conformance
{
    using System;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;

    /// <summary>Inline fixture text for the loader tests: the format example and edits of it.</summary>
    internal static class FixtureJson
    {
        public const string FileName = "00-format-example.json";

        public const string Example = @"{
  ""$schema"": ""../schema/scenario.schema.json"",
  ""id"": ""00-format-example"",
  ""title"": ""One compound, one method, one primitive, goal set by a sensor"",
  ""requires"": [""planning"", ""execution"", ""planningCost""],
  ""expectedSource"": ""spec"",
  ""domain"": {
    ""primitives"": { ""do_work"": { ""eff"": { ""done"": [""="", true] } } },
    ""compounds"": {
      ""work"": [ { ""id"": ""work.do_it"", ""pre"": { ""done"": [""="", false] }, ""subtasks"": [""do_work""] } ]
    },
    ""roots"": [""work""]
  },
  ""state"": { ""done"": false },
  ""changes"": { ""1"": { ""done"": true } },
  ""goal"": { ""done"": [""="", true] },
  ""expected"": {
    ""end"": ""goal"", ""ticks"": 1, ""succeeded"": true,
    ""plans"": [[ { ""method"": ""work.do_it"", ""compound"": ""work"", ""start"": 0, ""end"": 1,
                  ""depth"": 0, ""candidates"": [""work.do_it""], ""failed"": [] } ]],
    ""planStats"": [ { ""feasible"": [""work.do_it""], ""tried"": [""work.do_it""], ""backtracks"": 0, ""maxDepth"": 0 } ],
    ""cost"": { ""plansBuilt"": 1, ""replans"": 0, ""feasible"": 1, ""tried"": 1, ""backtracks"": 0, ""maxDepth"": 0, ""decisions"": 0 },
    ""ticksLog"": [ { ""tick"": 1, ""task"": ""do_work"", ""status"": ""success"", ""replanned"": true,
                    ""planned"": [""do_work""], ""remaining"": [], ""violation"": null } ]
  }
}";

        public static string Edit(Action<JObject> edit)
        {
            var root = JObject.Parse(Example);
            edit(root);
            return root.ToString(Formatting.None);
        }

        public static JObject WorkMethod(JObject root)
        {
            return (JObject)root["domain"]["compounds"]["work"][0];
        }
    }
}

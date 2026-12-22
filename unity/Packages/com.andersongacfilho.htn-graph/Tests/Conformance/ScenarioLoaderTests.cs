namespace HtnGraph.Tests.Conformance
{
    using System.IO;
    using System.Linq;
    using Newtonsoft.Json.Linq;
    using NUnit.Framework;

    /// <summary>Tests of the fixture loader: values, order, every format check and the fixtures folder.</summary>
    public class ScenarioLoaderTests
    {
        /// <summary>The format example parses and keeps its ID.</summary>
        [Test]
        public void Parse_ValidScenario_ReadsId()
        {
            var scenario = Parse(FixtureJson.Example);

            Assert.That(scenario.Id, Is.EqualTo("00-format-example"));
        }

        /// <summary>A number written without fraction is an Int.</summary>
        [Test]
        public void Parse_IntegerLiteral_ReadsIntKind()
        {
            Assert.That(StateKind(new JValue(5L)), Is.EqualTo(ScenarioValueKind.Int));
        }

        /// <summary>A number written with a fraction is a Float.</summary>
        [Test]
        public void Parse_FractionalLiteral_ReadsFloatKind()
        {
            Assert.That(StateKind(new JValue(5.5)), Is.EqualTo(ScenarioValueKind.Float));
        }

        /// <summary>1.0 stays a Float even though its value is integral.</summary>
        [Test]
        public void Parse_IntegralFloatLiteral_ReadsFloatKind()
        {
            var json = FixtureJson.Example.Replace(
                "\"state\": { \"done\": false }", "\"state\": { \"done\": false, \"probe\": 1.0 }");

            var kind = Parse(json).InitialState.Single(fact => fact.Key == "probe").Value.Kind;

            Assert.That(kind, Is.EqualTo(ScenarioValueKind.Float));
        }

        /// <summary>A JSON string is a String.</summary>
        [Test]
        public void Parse_StringLiteral_ReadsStringKind()
        {
            Assert.That(StateKind(new JValue("a")), Is.EqualTo(ScenarioValueKind.String));
        }

        /// <summary>Methods keep the order of their array (port order).</summary>
        [Test]
        public void Parse_MethodArray_PreservesPortOrder()
        {
            var json = FixtureJson.Edit(root => ((JArray)root["domain"]["compounds"]["work"]).Add(
                JObject.Parse("{ \"id\": \"work.another\", \"subtasks\": [] }")));

            var ids = Parse(json).Domain.Compounds[0].Methods.Select(method => method.Id);

            Assert.That(ids, Is.EqualTo(new[] { "work.do_it", "work.another" }));
        }

        /// <summary>Conditions keep the order of their object.</summary>
        [Test]
        public void Parse_ConditionObject_PreservesKeyOrder()
        {
            var json = FixtureJson.Edit(root => root["goal"] =
                JObject.Parse("{ \"zeta\": [\"=\", 1], \"alpha\": [\"=\", 2] }"));

            var keys = Parse(json).Goal.Select(condition => condition.Key);

            Assert.That(keys, Is.EqualTo(new[] { "zeta", "alpha" }));
        }

        /// <summary>Changes are sorted by update index, whatever their file order.</summary>
        [Test]
        public void Parse_ChangesOutOfOrder_SortsByUpdate()
        {
            var json = FixtureJson.Edit(root => root["changes"] =
                JObject.Parse("{ \"3\": { \"done\": true }, \"1\": { \"done\": false } }"));

            var updates = Parse(json).Changes.Select(change => change.Update);

            Assert.That(updates, Is.EqualTo(new[] { 1, 3 }));
        }

        /// <summary>Check 1: malformed JSON.</summary>
        [Test]
        public void Parse_MalformedJson_ThrowsScenarioFormatException()
        {
            AssertFormatError("{ \"id\": ");
        }

        /// <summary>Check 3: the ID must equal the file name.</summary>
        [Test]
        public void Parse_IdDiffersFromFileName_ThrowsScenarioFormatException()
        {
            Assert.Throws<ScenarioFormatException>(
                () => ScenarioLoader.Parse(FixtureJson.Example, "01-other-name.json"));
        }

        /// <summary>Check 4: unknown feature.</summary>
        [Test]
        public void Parse_UnknownFeature_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => ((JArray)root["requires"]).Add("teleport")));
        }

        /// <summary>Check 5: a hand-written result needs a rationale.</summary>
        [Test]
        public void Parse_HandWrittenWithoutRationale_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["expectedSource"] = "handWritten"));
        }

        /// <summary>Check 6: unknown condition operator.</summary>
        [Test]
        public void Parse_UnknownConditionOperator_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["goal"]["done"][0] = "=="));
        }

        /// <summary>Check 6: an effect operator in a condition.</summary>
        [Test]
        public void Parse_EffectOperatorInCondition_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(
                root => FixtureJson.WorkMethod(root)["pre"] = JObject.Parse("{ \"done\": [\"+\", 1] }")));
        }

        /// <summary>Check 7: null outside the operand of not.</summary>
        [Test]
        public void Parse_NullOperandOutsideNot_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["goal"]["done"][1] = JValue.CreateNull()));
        }

        /// <summary>Check 8: a subtask names no task.</summary>
        [Test]
        public void Parse_UndefinedSubtask_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => FixtureJson.WorkMethod(root)["subtasks"][0] = "do_x"));
        }

        /// <summary>Check 8: a root names no task.</summary>
        [Test]
        public void Parse_UndefinedRoot_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["domain"]["roots"][0] = "missing"));
        }

        /// <summary>Check 8: an action script names no primitive.</summary>
        [Test]
        public void Parse_ScriptForUndefinedPrimitive_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(
                root => root["scripts"] = JObject.Parse("{ \"missing\": [\"success\"] }")));
        }

        /// <summary>Check 9: a method ID outside the compound.method format.</summary>
        [Test]
        public void Parse_InvalidMethodId_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => FixtureJson.WorkMethod(root)["id"] = "Work.DoIt"));
        }

        /// <summary>Check 10: two methods with the same ID.</summary>
        [Test]
        public void Parse_DuplicateMethodId_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => ((JArray)root["domain"]["compounds"]["work"]).Add(
                JObject.Parse("{ \"id\": \"work.do_it\", \"subtasks\": [] }"))));
        }

        /// <summary>Check 11: a primitive and a compound share an ID.</summary>
        [Test]
        public void Parse_PrimitiveAndCompoundShareId_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["domain"]["primitives"]["work"] = new JObject()));
        }

        /// <summary>Check 12: a score with both a constant and a state key.</summary>
        [Test]
        public void Parse_ScoreWithConstantAndStateKey_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["strategy"] = JObject.Parse(
                "{ \"kind\": \"declaredHeuristic\", \"scores\": "
                + "{ \"work.do_it\": { \"constant\": 1, \"stateKey\": \"done\" } } }")));
        }

        /// <summary>Check 13: a negative change update.</summary>
        [Test]
        public void Parse_NegativeChangeUpdate_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(
                root => root["changes"] = JObject.Parse("{ \"-1\": { \"done\": true } }")));
        }

        /// <summary>Check 15: an unknown end reason.</summary>
        [Test]
        public void Parse_UnknownEnd_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(root => root["expected"]["end"] = "won"));
        }

        /// <summary>Check 16: rewards without expected returns.</summary>
        [Test]
        public void Parse_RewardsWithoutExpectedReturns_ThrowsScenarioFormatException()
        {
            AssertFormatError(FixtureJson.Edit(
                root => root["rewards"] = JObject.Parse("{ \"do_work\": 1.0 }")));
        }

        /// <summary>The error message names the JSON path of the problem.</summary>
        [Test]
        public void Parse_Error_MessageContainsJsonPath()
        {
            var json = FixtureJson.Edit(root => root["domain"]["roots"][0] = "missing");

            Assert.That(
                () => Parse(json),
                Throws.TypeOf<ScenarioFormatException>().With.Message.Contains("$.domain.roots[0]"));
        }

        /// <summary>The fixtures folder resolves to an existing folder in the editor.</summary>
        [Test]
        public void FixturesDirectory_InEditor_Exists()
        {
            Assert.That(Directory.Exists(ScenarioLoader.FixturesDirectory), Is.True);
        }

        /// <summary>LoadAll reads the format example from the fixtures folder.</summary>
        [Test]
        public void LoadAll_FixturesDirectory_LoadsFormatExample()
        {
            var ids = ScenarioLoader.LoadAll().Select(scenario => scenario.Id);

            Assert.That(ids, Does.Contain("00-format-example"));
        }

        private static Scenario Parse(string json)
        {
            return ScenarioLoader.Parse(json, FixtureJson.FileName);
        }

        private static ScenarioValueKind StateKind(JValue value)
        {
            var json = FixtureJson.Edit(root => root["state"]["probe"] = value);
            return Parse(json).InitialState.Single(fact => fact.Key == "probe").Value.Kind;
        }

        private static void AssertFormatError(string json)
        {
            Assert.Throws<ScenarioFormatException>(() => Parse(json));
        }
    }
}

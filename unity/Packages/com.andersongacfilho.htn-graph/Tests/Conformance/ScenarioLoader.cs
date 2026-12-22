namespace HtnGraph.Tests.Conformance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using Newtonsoft.Json.Serialization;
    using UnityEngine;

    /// <summary>Finds the fixtures folder and loads scenarios from it.</summary>
    public static class ScenarioLoader
    {
        private const int DefaultMaxTicks = 100;
        private const int DefaultStallLimit = 5;
        private const string DepthFirst = "depthFirst";
        private const string DeclaredHeuristic = "declaredHeuristic";
        private const string HandWritten = "handWritten";
        private const string Guideline = "guideline";
        private const string NotOperator = "not";

        private static readonly Regex ScenarioIdPattern =
            new Regex("^([0-9]{2}|partial-[0-9]{2})-[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant);

        private static readonly Regex TaskIdPattern =
            new Regex("^[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

        private static readonly Regex MethodIdPattern =
            new Regex(@"^[a-z][a-z0-9_]*\.[a-z][a-z0-9_]*$", RegexOptions.CultureInvariant);

        private static readonly string[] ConditionOperators = { "=", "!=", ">", "<", ">=", "<=" };

        private static readonly string[] EffectOperators =
            { "=", "+", "-", "*", "/", "%", "**", "//", NotOperator };

        private static readonly string[] ExpectedSources = { "spec", HandWritten };
        private static readonly string[] StrategyKinds = { DepthFirst, DeclaredHeuristic };
        private static readonly string[] ActionStatuses = { "running", "success", "failure" };
        private static readonly string[] EndReasons = { "goal", "failure", "no_plan", "stall", "budget" };
        private static readonly string[] Sources = { "spec", Guideline };
        private static readonly string[] ReplanTriggers =
            { "NoPlan", "PlanCompleted", "ActionFailed", "InfeasibleTask", "UnjustifiedMethod", "Requested", "RootTasksChanged" };

        private static readonly string[] ReplanScopes = { "Partial", "Full" };

        private static readonly JsonSerializer ExpectedSerializer = JsonSerializer.Create(
            new JsonSerializerSettings
            {
                ContractResolver = new CamelCasePropertyNamesContractResolver(),
                MissingMemberHandling = MissingMemberHandling.Error,
                Culture = CultureInfo.InvariantCulture,
            });

        /// <summary>Absolute path of conformance/fixtures, resolved from the Unity project root.</summary>
        public static string FixturesDirectory =>
            Path.GetFullPath(Path.Combine(
                Path.GetDirectoryName(Application.dataPath), "..", "conformance", "fixtures"));

        /// <summary>Loads every *.json file of the fixtures folder, ordered by file name (ordinal).</summary>
        /// <returns>The scenarios in file name order.</returns>
        /// <exception cref="DirectoryNotFoundException">The fixtures folder does not exist.</exception>
        /// <exception cref="ScenarioFormatException">A fixture is malformed.</exception>
        public static IReadOnlyList<Scenario> LoadAll()
        {
            var directory = FixturesDirectory;
            if (!Directory.Exists(directory))
            {
                throw new DirectoryNotFoundException(
                    "Conformance fixtures not found at '" + directory + "'");
            }

            return Directory.GetFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
                .Select(path => Parse(File.ReadAllText(path), Path.GetFileName(path)))
                .ToList();
        }

        /// <summary>
        /// Parses one scenario from JSON text; fileName is used for the ID check and error messages.
        /// </summary>
        /// <param name="json">The fixture text.</param>
        /// <param name="fileName">The fixture file name, for example "00-format-example.json".</param>
        /// <returns>The scenario.</returns>
        /// <exception cref="ScenarioFormatException">The first check of the format that fails.</exception>
        public static Scenario Parse(string json, string fileName)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            if (fileName == null)
            {
                throw new ArgumentNullException(nameof(fileName));
            }

            return new FixtureParser(fileName).Parse(json);
        }

        private sealed class FixtureParser
        {
            private readonly string _fileName;

            public FixtureParser(string fileName)
            {
                _fileName = fileName;
            }

            public Scenario Parse(string json)
            {
                var root = ReadRoot(json);
                var expected = CheckTypes(root);
                CheckId(root);
                CheckRequires(root);
                CheckExpectedSource(root);
                CheckOperators(root);
                CheckNulls(root);
                CheckReferences(root);
                CheckIdFormats(root);
                CheckUniqueMethodIds(root);
                CheckSharedIds(root);
                CheckStrategy(root);
                CheckChanges(root);
                CheckLimits(root);
                CheckEnd(root);
                CheckReturns(root);
                return Build(root, expected);
            }

            // Check 1: the text is one well-formed JSON object.
            private JObject ReadRoot(string json)
            {
                try
                {
                    using (var text = new StringReader(json))
                    {
                        using (var reader = new JsonTextReader(text))
                        {
                            reader.DateParseHandling = DateParseHandling.None;
                            reader.FloatParseHandling = FloatParseHandling.Double;
                            var settings = new JsonLoadSettings
                            {
                                DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
                            };
                            var token = JToken.ReadFrom(reader, settings);
                            if (reader.Read())
                            {
                                throw Error("$", "malformed JSON: content after the scenario object");
                            }

                            if (!(token is JObject root))
                            {
                                throw Error("$", "the scenario must be a JSON object");
                            }

                            return root;
                        }
                    }
                }
                catch (JsonReaderException exception)
                {
                    throw Error(PathOf(exception.Path), "malformed JSON: " + exception.Message);
                }
            }

            // Check 2: required fields exist and every field has the right JSON type.
            private ScenarioResult CheckTypes(JObject root)
            {
                Optional(root, "$schema", JTokenType.String);
                Required(root, "id", JTokenType.String);
                Required(root, "title", JTokenType.String);
                Optional(root, "description", JTokenType.String);
                StringArray(Required(root, "requires", JTokenType.Array));
                Required(root, "expectedSource", JTokenType.String);
                Optional(root, "rationale", JTokenType.String);
                Optional(root, "source", JTokenType.String);
                Optional(root, "notes", JTokenType.String);

                var domain = (JObject)Required(root, "domain", JTokenType.Object);
                foreach (var primitive in Properties(Required(domain, "primitives", JTokenType.Object)))
                {
                    var body = (JObject)Expect(primitive.Value, JTokenType.Object);
                    ConditionsShape(Optional(body, "pre", JTokenType.Object));
                    EffectsShape(Optional(body, "eff", JTokenType.Object));
                }

                foreach (var compound in Properties(Required(domain, "compounds", JTokenType.Object)))
                {
                    foreach (var method in Expect(compound.Value, JTokenType.Array))
                    {
                        var body = (JObject)Expect(method, JTokenType.Object);
                        Required(body, "id", JTokenType.String);
                        ConditionsShape(Optional(body, "pre", JTokenType.Object));
                        ConditionsShape(Optional(body, "inv", JTokenType.Object));
                        StringArray(Required(body, "subtasks", JTokenType.Array));
                    }
                }

                StringArray(Required(domain, "roots", JTokenType.Array));

                var strategy = (JObject)Optional(root, "strategy", JTokenType.Object);
                if (strategy != null)
                {
                    Required(strategy, "kind", JTokenType.String);
                    foreach (var score in Properties(Optional(strategy, "scores", JTokenType.Object)))
                    {
                        var body = (JObject)Expect(score.Value, JTokenType.Object);
                        Number(body["constant"]);
                        Optional(body, "stateKey", JTokenType.String);
                    }
                }

                var planner = (JObject)Optional(root, "planner", JTokenType.Object);
                if (planner != null)
                {
                    IntegerField(planner, "maxDepth", required: true);
                }

                foreach (var fact in Properties(Required(root, "state", JTokenType.Object)))
                {
                    Literal(fact.Value);
                }

                foreach (var change in Properties(Optional(root, "changes", JTokenType.Object)))
                {
                    foreach (var fact in Properties(Expect(change.Value, JTokenType.Object)))
                    {
                        Literal(fact.Value);
                    }
                }

                foreach (var script in Properties(Optional(root, "scripts", JTokenType.Object)))
                {
                    foreach (var status in StringArray(Expect(script.Value, JTokenType.Array)))
                    {
                        if (!ActionStatuses.Contains((string)status))
                        {
                            throw Error(PathOf(status), "unknown action status '" + (string)status
                                + "'; expected one of " + string.Join(", ", ActionStatuses));
                        }
                    }
                }

                ConditionsShape(Required(root, "goal", JTokenType.Object));
                ConditionsShape(Optional(root, "terminal", JTokenType.Object));
                IntegerField(root, "maxTicks", required: false);
                IntegerField(root, "stallLimit", required: false);
                var replanMode = Optional(root, "replanMode", JTokenType.String);
                if (replanMode != null && (string)replanMode != "full" && (string)replanMode != "partial")
                {
                    throw Error(PathOf(replanMode), "unknown replan mode '" + (string)replanMode + "'; expected full or partial");
                }

                foreach (var reward in Properties(Optional(root, "rewards", JTokenType.Object)))
                {
                    Number(reward.Value);
                }

                var expected = (JObject)Required(root, "expected", JTokenType.Object);
                Required(expected, "end", JTokenType.String);
                IntegerField(expected, "ticks", required: true);
                Required(expected, "succeeded", JTokenType.Boolean);
                Required(expected, "plans", JTokenType.Array);
                Required(expected, "planStats", JTokenType.Array);
                Required(expected, "cost", JTokenType.Object);
                Required(expected, "ticksLog", JTokenType.Array);
                Optional(expected, "returns", JTokenType.Array);
                foreach (var replan in Optional(expected, "replans", JTokenType.Array) ?? new JArray())
                {
                    var body = (JObject)Expect(replan, JTokenType.Object);
                    IntegerField(body, "tick", required: true);
                    Enumerated(Required(body, "trigger", JTokenType.String), ReplanTriggers, "replan trigger");
                    Enumerated(Required(body, "scope", JTokenType.String), ReplanScopes, "replan scope");
                    IntegerField(body, "levelsClimbed", required: true);
                    StringArray(Required(body, "excludedMethods", JTokenType.Array));
                    IntegerField(body, "spliceStart", required: true);
                    StringArray(Required(body, "discarded", JTokenType.Array));
                    IntegerField(body, "inserted", required: true);
                }

                foreach (var abort in Optional(expected, "aborts", JTokenType.Array) ?? new JArray())
                {
                    var body = (JObject)Expect(abort, JTokenType.Object);
                    IntegerField(body, "tick", required: true);
                    Required(body, "task", JTokenType.String);
                }
                try
                {
                    return expected.ToObject<ScenarioResult>(ExpectedSerializer);
                }
                catch (JsonException exception)
                {
                    throw Error(PathOf(expected), "invalid expected result: " + exception.Message);
                }
            }

            // Check 3: the ID has the NN-kebab-slug form and equals the file name.
            private void CheckId(JObject root)
            {
                var id = (string)root["id"];
                if (!ScenarioIdPattern.IsMatch(id))
                {
                    throw Error("$.id", "scenario ID '" + id + "' does not match NN-kebab-slug");
                }

                var expectedId = Path.GetFileNameWithoutExtension(_fileName);
                if (!string.Equals(id, expectedId, StringComparison.Ordinal))
                {
                    throw Error("$.id", "scenario ID '" + id + "' differs from the file name '"
                        + expectedId + "'");
                }
            }

            // Check 4: every required feature is known.
            private void CheckRequires(JObject root)
            {
                foreach (var feature in root["requires"])
                {
                    if (!ConformanceFeatures.All.Contains((string)feature))
                    {
                        throw Error(PathOf(feature), "unknown feature '" + (string)feature + "'");
                    }
                }
            }

            // Check 5: the expected source is valid and a hand-written result has a rationale.
            private void CheckExpectedSource(JObject root)
            {
                var source = (string)root["expectedSource"];
                if (!ExpectedSources.Contains(source))
                {
                    throw Error("$.expectedSource", "unknown expected source '" + source
                        + "'; expected one of " + string.Join(", ", ExpectedSources));
                }

                if (source == HandWritten && string.IsNullOrWhiteSpace((string)root["rationale"]))
                {
                    throw Error("$.rationale", "a hand-written expected result needs a rationale");
                }

                var origin = (string)root["source"] ?? "spec";
                if (!Sources.Contains(origin))
                {
                    throw Error("$.source", "unknown source '" + origin + "'; expected one of " + string.Join(", ", Sources));
                }

                if (origin == Guideline && string.IsNullOrWhiteSpace((string)root["notes"]))
                {
                    throw Error("$.notes", "a guideline fixture needs notes deriving its expectation");
                }
            }

            // Check 6: every operator symbol is valid for its position.
            private void CheckOperators(JObject root)
            {
                foreach (var condition in AllConditions(root))
                {
                    CheckOperator(condition, ConditionOperators, "condition");
                }

                foreach (var effect in AllEffects(root))
                {
                    CheckOperator(effect, EffectOperators, "effect");
                }
            }

            // Check 7: null appears only as the operand of "not".
            private void CheckNulls(JObject root)
            {
                foreach (var condition in AllConditions(root))
                {
                    var value = condition.Value[1];
                    if (value.Type == JTokenType.Null)
                    {
                        throw Error(PathOf(value), "null is only allowed as the operand of 'not'");
                    }
                }

                foreach (var effect in AllEffects(root))
                {
                    var op = (string)effect.Value[0];
                    var value = effect.Value[1];
                    if (op == NotOperator && value.Type != JTokenType.Null)
                    {
                        throw Error(PathOf(value), "the operand of 'not' must be null");
                    }

                    if (op != NotOperator && value.Type == JTokenType.Null)
                    {
                        throw Error(PathOf(value), "null is only allowed as the operand of 'not'");
                    }
                }

                var facts = Properties(root["state"])
                    .Concat(Properties(root["changes"]).SelectMany(change => Properties(change.Value)));
                foreach (var fact in facts)
                {
                    if (fact.Value.Type == JTokenType.Null)
                    {
                        throw Error(PathOf(fact.Value), "null is only allowed as the operand of 'not'");
                    }
                }
            }

            // Check 8: subtasks, roots, scripts and rewards name defined tasks.
            private void CheckReferences(JObject root)
            {
                var primitives = new HashSet<string>(PrimitiveIds(root), StringComparer.Ordinal);
                var compounds = new HashSet<string>(CompoundIds(root), StringComparer.Ordinal);
                foreach (var method in AllMethods(root))
                {
                    foreach (var subtask in method["subtasks"])
                    {
                        RequireTask(subtask, primitives, compounds);
                    }
                }

                foreach (var rootTask in root["domain"]["roots"])
                {
                    RequireTask(rootTask, primitives, compounds);
                }

                foreach (var script in Properties(root["scripts"]))
                {
                    RequirePrimitive(script, primitives, "action script");
                }

                foreach (var reward in Properties(root["rewards"]))
                {
                    RequirePrimitive(reward, primitives, "reward");
                }
            }

            // Check 9: task IDs and method IDs have the spec's format.
            private void CheckIdFormats(JObject root)
            {
                var tasks = Properties(root["domain"]["primitives"])
                    .Concat(Properties(root["domain"]["compounds"]));
                foreach (var task in tasks)
                {
                    if (!TaskIdPattern.IsMatch(task.Name))
                    {
                        throw Error(PathOf(task), "task ID '" + task.Name
                            + "' does not match [a-z][a-z0-9_]*");
                    }
                }

                foreach (var method in AllMethods(root))
                {
                    var id = (string)method["id"];
                    if (!MethodIdPattern.IsMatch(id))
                    {
                        throw Error(PathOf(method["id"]), "method ID '" + id
                            + "' does not match compound.method");
                    }
                }
            }

            // Check 10: method IDs are unique in the file.
            private void CheckUniqueMethodIds(JObject root)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var method in AllMethods(root))
                {
                    var id = (string)method["id"];
                    if (!seen.Add(id))
                    {
                        throw Error(PathOf(method["id"]), "duplicate method ID '" + id + "'");
                    }
                }
            }

            // Check 11: a primitive and a compound do not share an ID.
            private void CheckSharedIds(JObject root)
            {
                var primitives = new HashSet<string>(PrimitiveIds(root), StringComparer.Ordinal);
                foreach (var compound in Properties(root["domain"]["compounds"]))
                {
                    if (primitives.Contains(compound.Name))
                    {
                        throw Error(PathOf(compound), "'" + compound.Name
                            + "' is both a primitive and a compound");
                    }
                }
            }

            // Check 12: the strategy is known and every score names a method with one source.
            private void CheckStrategy(JObject root)
            {
                var strategy = root["strategy"];
                if (strategy == null)
                {
                    return;
                }

                var kind = (string)strategy["kind"];
                if (!StrategyKinds.Contains(kind))
                {
                    throw Error(PathOf(strategy["kind"]), "unknown strategy '" + kind
                        + "'; expected one of " + string.Join(", ", StrategyKinds));
                }

                var scores = strategy["scores"];
                if (scores != null && kind != DeclaredHeuristic)
                {
                    throw Error(PathOf(scores), "scores are only allowed with " + DeclaredHeuristic);
                }

                var methods = new HashSet<string>(
                    AllMethods(root).Select(method => (string)method["id"]), StringComparer.Ordinal);
                foreach (var score in Properties(scores))
                {
                    if (!methods.Contains(score.Name))
                    {
                        throw Error(PathOf(score), "score for unknown method '" + score.Name + "'");
                    }

                    var sources = (score.Value["constant"] != null ? 1 : 0)
                        + (score.Value["stateKey"] != null ? 1 : 0);
                    if (sources != 1)
                    {
                        throw Error(PathOf(score), "a score needs exactly one of constant and stateKey");
                    }
                }
            }

            // Check 13: change keys are non-negative integers.
            private void CheckChanges(JObject root)
            {
                foreach (var change in Properties(root["changes"]))
                {
                    if (!int.TryParse(change.Name, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                    {
                        throw Error(PathOf(change), "change key '" + change.Name
                            + "' is not a non-negative integer");
                    }
                }
            }

            // Check 14: the tick budget and the stall limit are positive.
            private void CheckLimits(JObject root)
            {
                foreach (var name in new[] { "maxTicks", "stallLimit" })
                {
                    var token = root[name];
                    if (token != null && (long)token < 1)
                    {
                        throw Error(PathOf(token), name + " must be at least 1");
                    }
                }
            }

            // Check 15: the expected end reason is known.
            private void CheckEnd(JObject root)
            {
                var end = root["expected"]["end"];
                if (!EndReasons.Contains((string)end))
                {
                    throw Error(PathOf(end), "unknown end '" + (string)end + "'; expected one of "
                        + string.Join(", ", EndReasons));
                }
            }

            // Check 16: expected returns exist if and only if rewards do.
            private void CheckReturns(JObject root)
            {
                var hasRewards = root["rewards"] != null;
                var hasReturns = root["expected"]["returns"] != null;
                if (hasRewards && !hasReturns)
                {
                    throw Error("$.expected.returns", "rewards are declared but expected.returns is missing");
                }

                if (hasReturns && !hasRewards)
                {
                    throw Error("$.expected.returns", "expected.returns needs rewards");
                }

                var needsRewards = root["requires"].Any(feature => (string)feature == ConformanceFeatures.Returns);
                if (needsRewards && !hasRewards)
                {
                    throw Error("$.rewards", "the 'returns' feature needs rewards");
                }
            }

            private Scenario Build(JObject root, ScenarioResult expected)
            {
                var domainToken = root["domain"];
                var primitives = Properties(domainToken["primitives"])
                    .Select(primitive => new ScenarioPrimitive(
                        primitive.Name,
                        Conditions(primitive.Value["pre"]),
                        Effects(primitive.Value["eff"])))
                    .ToList();
                var compounds = Properties(domainToken["compounds"])
                    .Select(compound => new ScenarioCompound(
                        compound.Name,
                        compound.Value.Select(method => new ScenarioMethod(
                            (string)method["id"],
                            Conditions(method["pre"]),
                            Conditions(method["inv"]),
                            Strings(method["subtasks"]))).ToList()))
                    .ToList();
                var domain = new ScenarioDomain(primitives, compounds, Strings(domainToken["roots"]));

                var changes = Properties(root["changes"])
                    .Select(change => new ScenarioChange(
                        int.Parse(change.Name, NumberStyles.None, CultureInfo.InvariantCulture),
                        Facts(change.Value)))
                    .OrderBy(change => change.Update)
                    .ToList();

                var scripts = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
                foreach (var script in Properties(root["scripts"]))
                {
                    scripts.Add(script.Name, Strings(script.Value));
                }

                var rewards = new Dictionary<string, double>(StringComparer.Ordinal);
                foreach (var reward in Properties(root["rewards"]))
                {
                    rewards.Add(reward.Name, (double)reward.Value);
                }

                var planner = root["planner"];
                return new Scenario(
                    (string)root["id"],
                    (string)root["title"],
                    Strings(root["requires"]),
                    (string)root["expectedSource"],
                    (string)root["rationale"],
                    domain,
                    Strategy(root["strategy"]),
                    planner == null ? (int?)null : (int)planner["maxDepth"],
                    Facts(root["state"]),
                    changes,
                    scripts,
                    Conditions(root["goal"]),
                    Conditions(root["terminal"]),
                    root["maxTicks"] == null ? DefaultMaxTicks : (int)root["maxTicks"],
                    root["stallLimit"] == null ? DefaultStallLimit : (int)root["stallLimit"],
                    rewards,
                    expected,
                    (string)root["replanMode"] ?? "full",
                    (string)root["source"] ?? "spec",
                    (string)root["notes"]);
            }

            private static ScenarioStrategy Strategy(JToken strategy)
            {
                if (strategy == null)
                {
                    return new ScenarioStrategy(DepthFirst, Array.Empty<ScenarioScore>());
                }

                var scores = Properties(strategy["scores"])
                    .Select(score => new ScenarioScore(
                        score.Name,
                        score.Value["constant"] == null ? (double?)null : (double)score.Value["constant"],
                        (string)score.Value["stateKey"]))
                    .ToList();
                return new ScenarioStrategy((string)strategy["kind"], scores);
            }

            private static IReadOnlyList<ScenarioCondition> Conditions(JToken conditions)
            {
                return Properties(conditions)
                    .Select(condition => new ScenarioCondition(
                        condition.Name, (string)condition.Value[0], Value(condition.Value[1])))
                    .ToList();
            }

            private static IReadOnlyList<ScenarioEffect> Effects(JToken effects)
            {
                return Properties(effects)
                    .Select(effect => new ScenarioEffect(
                        effect.Name,
                        (string)effect.Value[0],
                        effect.Value[1].Type == JTokenType.Null ? (ScenarioValue?)null : Value(effect.Value[1])))
                    .ToList();
            }

            private static IReadOnlyList<KeyValuePair<string, ScenarioValue>> Facts(JToken facts)
            {
                return Properties(facts)
                    .Select(fact => new KeyValuePair<string, ScenarioValue>(fact.Name, Value(fact.Value)))
                    .ToList();
            }

            private static IReadOnlyList<string> Strings(JToken array)
            {
                return array.Select(item => (string)item).ToList();
            }

            private static ScenarioValue Value(JToken token)
            {
                switch (token.Type)
                {
                    case JTokenType.Boolean:
                        return ScenarioValue.FromBool((bool)token);
                    case JTokenType.Integer:
                        return ScenarioValue.FromInt((long)token);
                    case JTokenType.Float:
                        return ScenarioValue.FromFloat((double)token);
                    default:
                        return ScenarioValue.FromString((string)token);
                }
            }

            private static IEnumerable<JProperty> Properties(JToken token)
            {
                return token == null ? Enumerable.Empty<JProperty>() : ((JObject)token).Properties();
            }

            private static IEnumerable<JObject> AllMethods(JObject root)
            {
                return Properties(root["domain"]["compounds"])
                    .SelectMany(compound => compound.Value.Cast<JObject>());
            }

            private static IEnumerable<string> PrimitiveIds(JObject root)
            {
                return Properties(root["domain"]["primitives"]).Select(primitive => primitive.Name);
            }

            private static IEnumerable<string> CompoundIds(JObject root)
            {
                return Properties(root["domain"]["compounds"]).Select(compound => compound.Name);
            }

            private static IEnumerable<JProperty> AllConditions(JObject root)
            {
                var sets = Properties(root["domain"]["primitives"])
                    .Select(primitive => primitive.Value["pre"])
                    .Concat(AllMethods(root).SelectMany(method => new[] { method["pre"], method["inv"] }))
                    .Concat(new[] { root["goal"], root["terminal"] });
                return sets.SelectMany(Properties);
            }

            private static IEnumerable<JProperty> AllEffects(JObject root)
            {
                return Properties(root["domain"]["primitives"])
                    .SelectMany(primitive => Properties(primitive.Value["eff"]));
            }

            private static string PathOf(JToken token)
            {
                return PathOf(token.Path);
            }

            private static string PathOf(string path)
            {
                if (string.IsNullOrEmpty(path))
                {
                    return "$";
                }

                return path.StartsWith("[", StringComparison.Ordinal) ? "$" + path : "$." + path;
            }

            private static string ChildPath(JObject parent, string name)
            {
                return PathOf(parent) + "." + name;
            }

            private void CheckOperator(JProperty entry, string[] allowed, string position)
            {
                var op = (string)entry.Value[0];
                if (!allowed.Contains(op))
                {
                    throw Error(PathOf(entry.Value[0]), "'" + op + "' is not a valid " + position
                        + " operator; expected one of " + string.Join(", ", allowed));
                }
            }

            private void RequireTask(JToken reference, ISet<string> primitives, ISet<string> compounds)
            {
                var id = (string)reference;
                if (!primitives.Contains(id) && !compounds.Contains(id))
                {
                    throw Error(PathOf(reference), "unknown task '" + id + "'");
                }
            }

            private void RequirePrimitive(JProperty reference, ISet<string> primitives, string what)
            {
                if (!primitives.Contains(reference.Name))
                {
                    throw Error(PathOf(reference), what + " for unknown primitive '" + reference.Name + "'");
                }
            }

            private JToken Required(JObject parent, string name, JTokenType type)
            {
                var token = parent[name];
                if (token == null)
                {
                    throw Error(ChildPath(parent, name), "missing required field '" + name + "'");
                }

                return Expect(token, type);
            }

            private JToken Optional(JObject parent, string name, JTokenType type)
            {
                var token = parent[name];
                return token == null ? null : Expect(token, type);
            }

            private JToken Expect(JToken token, JTokenType type)
            {
                if (token.Type != type)
                {
                    throw Error(PathOf(token), "expected " + Describe(type) + ", found " + Describe(token.Type));
                }

                return token;
            }

            private IEnumerable<JToken> StringArray(JToken array)
            {
                foreach (var item in array)
                {
                    Expect(item, JTokenType.String);
                }

                return array;
            }

            private void IntegerField(JObject parent, string name, bool required)
            {
                var token = required ? Required(parent, name, JTokenType.Integer) : Optional(parent, name, JTokenType.Integer);
                if (token != null && !(((JValue)token).Value is long))
                {
                    throw Error(PathOf(token), "integer out of range");
                }
            }

            private void Number(JToken token)
            {
                if (token != null && token.Type != JTokenType.Integer && token.Type != JTokenType.Float)
                {
                    throw Error(PathOf(token), "expected a number, found " + Describe(token.Type));
                }
            }

            private void Literal(JToken token)
            {
                switch (token.Type)
                {
                    case JTokenType.Boolean:
                    case JTokenType.Float:
                    case JTokenType.String:
                    case JTokenType.Null:
                        return;
                    case JTokenType.Integer when ((JValue)token).Value is long:
                        return;
                    case JTokenType.Integer:
                        throw Error(PathOf(token), "integer out of range");
                    default:
                        throw Error(PathOf(token), "expected a boolean, number or string, found "
                            + Describe(token.Type));
                }
            }

            private void ConditionsShape(JToken conditions)
            {
                foreach (var entry in Properties(conditions))
                {
                    var pair = Expect(entry.Value, JTokenType.Array);
                    if (pair.Count() != 2)
                    {
                        throw Error(PathOf(pair), "expected [operator, value]");
                    }

                    Expect(pair[0], JTokenType.String);
                    Literal(pair[1]);
                }
            }

            private void EffectsShape(JToken effects)
            {
                ConditionsShape(effects);
            }

            private void Enumerated(JToken value, string[] allowed, string what)
            {
                if (!allowed.Contains((string)value))
                {
                    throw Error(PathOf(value), "unknown " + what + " '" + (string)value + "'; expected one of " + string.Join(", ", allowed));
                }
            }

            private static string Describe(JTokenType type)
            {
                switch (type)
                {
                    case JTokenType.Object:
                        return "an object";
                    case JTokenType.Array:
                        return "an array";
                    case JTokenType.String:
                        return "a string";
                    case JTokenType.Integer:
                        return "an integer";
                    case JTokenType.Float:
                        return "a float";
                    case JTokenType.Boolean:
                        return "a boolean";
                    case JTokenType.Null:
                        return "null";
                    default:
                        return type.ToString();
                }
            }

            private ScenarioFormatException Error(string jsonPath, string problem)
            {
                return new ScenarioFormatException(_fileName, jsonPath, problem);
            }
        }
    }
}

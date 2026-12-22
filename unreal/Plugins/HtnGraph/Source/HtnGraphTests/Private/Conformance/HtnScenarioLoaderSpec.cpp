#include "Conformance/HtnScenarioLoader.h"
#include "Misc/AutomationTest.h"
#include "Misc/Paths.h"

BEGIN_DEFINE_SPEC(FHtnScenarioLoaderSpec, "HtnGraph.Conformance.Loader", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

const FString ExampleFileName = TEXT("00-format-example.json");

const FString ExampleJson = TEXT(R"json({
  "$schema": "../schema/scenario.schema.json",
  "id": "00-format-example",
  "title": "One compound, one method, one primitive, goal set by a sensor",
  "requires": ["planning", "execution", "planningCost"],
  "expectedSource": "spec",
  "domain": {
    "primitives": { "do_work": { "eff": { "done": ["=", true] } } },
    "compounds": {
      "work": [ { "id": "work.do_it", "pre": { "done": ["=", false] }, "subtasks": ["do_work"] } ]
    },
    "roots": ["work"]
  },
  "state": { "done": false },
  "changes": { "1": { "done": true } },
  "goal": { "done": ["=", true] },
  "expected": {
    "end": "goal", "ticks": 1, "succeeded": true,
    "plans": [[ { "method": "work.do_it", "compound": "work", "start": 0, "end": 1,
                  "depth": 0, "candidates": ["work.do_it"], "failed": [] } ]],
    "planStats": [ { "feasible": ["work.do_it"], "tried": ["work.do_it"], "backtracks": 0, "maxDepth": 0 } ],
    "cost": { "plansBuilt": 1, "replans": 0, "feasible": 1, "tried": 1, "backtracks": 0, "maxDepth": 0, "decisions": 0 },
    "ticksLog": [ { "tick": 1, "task": "do_work", "status": "success", "replanned": true,
                    "planned": ["do_work"], "remaining": [], "violation": null } ]
  }
})json");

/** The example with the first occurrence of From replaced by To; adds an error when From is absent. */
FString EditExample(const TCHAR* From, const TCHAR* To)
{
	const int32 At = ExampleJson.Find(From, ESearchCase::CaseSensitive);
	if (At == INDEX_NONE)
	{
		AddError(FString::Printf(TEXT("The example has no '%s'"), From));
		return ExampleJson;
	}
	return ExampleJson.Left(At) + To + ExampleJson.Mid(At + FCString::Strlen(From));
}

/** Parses the text; adds an error and returns an empty scenario when it fails. */
FHtnScenario ParseValid(const FString& Json)
{
	TValueOrError<FHtnScenario, FHtnScenarioFormatError> Result = FHtnScenarioLoader::Parse(Json, ExampleFileName);
	if (Result.HasError())
	{
		AddError(Result.GetError().ToString());
		return FHtnScenario();
	}
	return Result.StealValue();
}

/** Parses the text and returns the error text, or "no error" when it loads. */
FString ParseError(const FString& Json, const FString& Name)
{
	TValueOrError<FHtnScenario, FHtnScenarioFormatError> Result = FHtnScenarioLoader::Parse(Json, Name);
	return Result.HasError() ? Result.GetError().ToString() : FString(TEXT("no error"));
}

FString ParseError(const FString& Json)
{
	return ParseError(Json, ExampleFileName);
}

/** The value of the state fact "probe" written as Literal. */
FHtnScenarioValue Probe(const TCHAR* Literal)
{
	const FHtnScenario Scenario = ParseValid(EditExample(TEXT(R"("state": { "done": false })"), *FString::Printf(TEXT(R"("state": { "done": false, "probe": %s })"), Literal)));
	for (const TPair<FName, FHtnScenarioValue>& Fact : Scenario.InitialState)
	{
		if (Fact.Key == TEXT("probe"))
		{
			return Fact.Value;
		}
	}
	AddError(TEXT("The scenario has no probe fact"));
	return FHtnScenarioValue();
}

END_DEFINE_SPEC(FHtnScenarioLoaderSpec)

void FHtnScenarioLoaderSpec::Define()
{
	It(TEXT("FixturesDirectory_FromProject_EndsWithConformanceFixtures"), [this]()
	{
		TestTrue(TEXT("Fixtures directory ends with /conformance/fixtures"), FHtnScenarioLoader::GetFixturesDirectory().EndsWith(TEXT("/conformance/fixtures")));
	});

	It(TEXT("Parse_FormatExample_HasExpectedId"), [this]()
	{
		TestEqual(TEXT("Scenario id"), ParseValid(ExampleJson).Id, FString(TEXT("00-format-example")));
	});

	It(TEXT("Parse_IntegerLiteral_IsInt"), [this]()
	{
		TestTrue(TEXT("1 is Int"), Probe(TEXT("1")).Kind == EHtnScenarioValueKind::Int);
	});

	It(TEXT("Parse_FractionLiteral_IsFloat"), [this]()
	{
		TestTrue(TEXT("1.0 is Float"), Probe(TEXT("1.0")).Kind == EHtnScenarioValueKind::Float);
	});

	It(TEXT("Parse_ExponentLiteral_IsFloat"), [this]()
	{
		TestTrue(TEXT("1e3 is Float"), Probe(TEXT("1e3")).Kind == EHtnScenarioValueKind::Float);
	});

	It(TEXT("Parse_LargeInteger_KeepsExactValue"), [this]()
	{
		TestEqual(TEXT("9007199254740993 as int64"), Probe(TEXT("9007199254740993")).IntValue, static_cast<int64>(9007199254740993LL));
	});

	It(TEXT("Parse_MalformedJson_ReportsFileName"), [this]()
	{
		TValueOrError<FHtnScenario, FHtnScenarioFormatError> Result = FHtnScenarioLoader::Parse(TEXT(R"({ "id": )"), ExampleFileName);
		TestEqual(TEXT("Error file name"), Result.HasError() ? Result.GetError().FileName : FString(TEXT("no error")), ExampleFileName);
	});

	It(TEXT("Parse_MissingRequiredField_ReportsJsonPath"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("title": "One compound, one method, one primitive, goal set by a sensor",)"), TEXT(""));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.title: missing required field 'title'")));
	});

	It(TEXT("Parse_IdDiffersFromFileName_ReportsError"), [this]()
	{
		TestEqual(TEXT("Error"), ParseError(ExampleJson, TEXT("01-other-name.json")), FString(TEXT("01-other-name.json: $.id: scenario ID '00-format-example' differs from the file name '01-other-name'")));
	});

	It(TEXT("Parse_UnknownFeature_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("planningCost"])"), TEXT(R"("planningCost", "teleport"])"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.requires[3]: unknown feature 'teleport'")));
	});

	It(TEXT("Parse_HandWrittenWithoutRationale_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("expectedSource": "spec")"), TEXT(R"("expectedSource": "handWritten")"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.rationale: a hand-written expected result needs a rationale")));
	});

	It(TEXT("Parse_InvalidConditionOperator_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("goal": { "done": ["=", true] })"), TEXT(R"("goal": { "done": ["==", true] })"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.goal.done[0]: '==' is not a valid condition operator; expected one of =, !=, >, <, >=, <=")));
	});

	It(TEXT("Parse_InvalidEffectOperator_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("eff": { "done": ["=", true] })"), TEXT(R"("eff": { "done": ["!=", true] })"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.domain.primitives.do_work.eff.done[0]: '!=' is not a valid effect operator; expected one of =, +, -, *, /, %, **, //, not")));
	});

	It(TEXT("Parse_NullOutsideNot_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("goal": { "done": ["=", true] })"), TEXT(R"("goal": { "done": ["=", null] })"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.goal.done[1]: null is only allowed as the operand of 'not'")));
	});

	It(TEXT("Parse_UnknownSubtask_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("subtasks": ["do_work"])"), TEXT(R"("subtasks": ["do_x"])"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.domain.compounds.work[0].subtasks[0]: unknown task 'do_x'")));
	});

	It(TEXT("Parse_ScriptForCompound_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("goal": {)"), TEXT(R"("scripts": { "work": ["success"] }, "goal": {)"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.scripts.work: action script for unknown primitive 'work'")));
	});

	It(TEXT("Parse_InvalidMethodId_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("id": "work.do_it")"), TEXT(R"("id": "Work.DoIt")"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.domain.compounds.work[0].id: method ID 'Work.DoIt' does not match compound.method")));
	});

	It(TEXT("Parse_DuplicateMethodId_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("subtasks": ["do_work"] } ])"), TEXT(R"("subtasks": ["do_work"] }, { "id": "work.do_it", "subtasks": [] } ])"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.domain.compounds.work[1].id: duplicate method ID 'work.do_it'")));
	});

	It(TEXT("Parse_PrimitiveAndCompoundShareId_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("primitives": { )"), TEXT(R"("primitives": { "work": {}, )"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.domain.compounds.work: 'work' is both a primitive and a compound")));
	});

	It(TEXT("Parse_ScoreWithBothConstantAndKey_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("state": {)"), TEXT(R"("strategy": { "kind": "declaredHeuristic", "scores": { "work.do_it": { "constant": 1, "stateKey": "done" } } }, "state": {)"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.strategy.scores['work.do_it']: a score needs exactly one of constant and stateKey")));
	});

	It(TEXT("Parse_NegativeChangeKey_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("changes": { "1": )"), TEXT(R"("changes": { "-1": )"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.changes.-1: change key '-1' is not a non-negative integer")));
	});

	It(TEXT("Parse_ZeroMaxTicks_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("goal": {)"), TEXT(R"("maxTicks": 0, "goal": {)"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.maxTicks: maxTicks must be at least 1")));
	});

	It(TEXT("Parse_UnknownEnd_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("end": "goal")"), TEXT(R"("end": "won")"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.expected.end: unknown end 'won'; expected one of goal, failure, no_plan, stall, budget")));
	});

	It(TEXT("Parse_ReturnsWithoutRewards_ReportsError"), [this]()
	{
		const FString Json = EditExample(TEXT(R"("end": "goal", )"), TEXT(R"("returns": [], "end": "goal", )"));
		TestEqual(TEXT("Error"), ParseError(Json), FString(TEXT("00-format-example.json: $.expected.returns: expected.returns needs rewards")));
	});

	It(TEXT("Parse_Conditions_KeepFileOrder"), [this]()
	{
		const FHtnScenario Scenario = ParseValid(EditExample(TEXT(R"("goal": { "done": ["=", true] })"), TEXT(R"("goal": { "zeta": ["=", 1], "alpha": ["=", 2] })")));
		FString Keys;
		for (const FHtnScenarioCondition& Condition : Scenario.Goal)
		{
			Keys += (Keys.IsEmpty() ? TEXT("") : TEXT(",")) + Condition.Key.ToString();
		}
		TestEqual(TEXT("Goal keys"), Keys, FString(TEXT("zeta,alpha")));
	});

	It(TEXT("Parse_Changes_SortedByUpdate"), [this]()
	{
		const FHtnScenario Scenario = ParseValid(EditExample(TEXT(R"("changes": { "1": { "done": true } })"), TEXT(R"("changes": { "3": { "done": true }, "1": { "done": false } })")));
		FString Updates;
		for (const FHtnScenarioChange& Change : Scenario.Changes)
		{
			Updates += (Updates.IsEmpty() ? TEXT("") : TEXT(",")) + FString::FromInt(Change.Update);
		}
		TestEqual(TEXT("Change updates"), Updates, FString(TEXT("1,3")));
	});

	It(TEXT("LoadAll_MissingDirectory_ReportsResolvedPath"), [this]()
	{
		const FString Directory = FPaths::Combine(FPaths::ProjectDir(), TEXT("../conformance/missing-fixtures"));
		TValueOrError<TArray<FHtnScenario>, FHtnScenarioFormatError> Result = FHtnScenarioLoader::LoadAll(Directory);
		const FString Expected = FString::Printf(TEXT("Conformance fixtures not found at '%s'"), *FPaths::ConvertRelativePathToFull(Directory));
		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : FString(TEXT("no error")), Expected);
	});
}

#pragma once

#include "Containers/Array.h"
#include "Containers/UnrealString.h"
#include "Dom/JsonObject.h"
#include "Misc/Optional.h"
#include "Templates/SharedPointer.h"
#include "Templates/Tuple.h"
#include "UObject/NameTypes.h"

/** Kind of a literal in a scenario, mirroring the world value kinds. */
enum class EHtnScenarioValueKind : uint8
{
	Bool,
	Int,
	Float,
	String
};

/** A literal from a fixture, keeping the integer/float distinction of the JSON text. */
struct FHtnScenarioValue
{
	EHtnScenarioValueKind Kind = EHtnScenarioValueKind::Bool;
	bool BoolValue = false;
	int64 IntValue = 0;
	double FloatValue = 0.0;
	FString StringValue;
};

/** One condition: key, operator symbol (=, !=, >, <, >=, <=) and expected value. */
struct FHtnScenarioCondition
{
	FName Key;
	FString Operator;
	FHtnScenarioValue Expected;
};

/** One effect: key, operator symbol (=, +, -, *, /, %, **, //, not) and operand (unset for not). */
struct FHtnScenarioEffect
{
	FName Key;
	FString Operator;
	TOptional<FHtnScenarioValue> Value;
};

/** A primitive task of the scenario domain. */
struct FHtnScenarioPrimitive
{
	FName Id;
	TArray<FHtnScenarioCondition> Preconditions;
	TArray<FHtnScenarioEffect> Effects;
};

/** A method of a compound task, with its subtasks in file order. */
struct FHtnScenarioMethod
{
	FName Id;
	TArray<FHtnScenarioCondition> Preconditions;
	TArray<FHtnScenarioCondition> Invariants;
	TArray<FName> Subtasks;
};

/** A compound task with its methods in port order. */
struct FHtnScenarioCompound
{
	FName Id;
	TArray<FHtnScenarioMethod> Methods;
};

/** The domain of a scenario in data form. */
struct FHtnScenarioDomain
{
	TArray<FHtnScenarioPrimitive> Primitives;
	TArray<FHtnScenarioCompound> Compounds;
	TArray<FName> Roots;
};

/** A declared-heuristic score: a constant or a state key (exactly one is set). */
struct FHtnScenarioScore
{
	FName MethodId;
	TOptional<double> Constant;
	FName StateKey;
};

/** The method selection strategy of a scenario. */
struct FHtnScenarioStrategy
{
	FString Kind;
	TArray<FHtnScenarioScore> Scores;
};

/** Facts written by the scripted sensor at one update index. */
struct FHtnScenarioChange
{
	int32 Update = 0;
	TArray<TPair<FName, FHtnScenarioValue>> Facts;
};

/** A complete scenario: input and expected result (fields as in F5's Scenario). */
struct FHtnScenario
{
	FString Id;
	FString Title;
	TArray<FString> Requires;
	FString ExpectedSource;
	FString Rationale;
	FHtnScenarioDomain Domain;
	FHtnScenarioStrategy Strategy;
	TOptional<int32> MaxDepth;
	TArray<TPair<FName, FHtnScenarioValue>> InitialState;
	TArray<FHtnScenarioChange> Changes;
	TArray<TPair<FName, TArray<FString>>> ActionScripts;
	TArray<FHtnScenarioCondition> Goal;
	TArray<FHtnScenarioCondition> Terminal;
	int32 MaxTicks = 100;
	int32 StallLimit = 5;
	TArray<TPair<FName, double>> Rewards;
	/** Members of the C# ScenarioResult; returns, replans and aborts are null when the fixture omits them. */
	TSharedPtr<FJsonObject> Expected;
	/** The agent's replan mode: "full" (default) or "partial". */
	FString ReplanMode = TEXT("full");
	/** Origin of the expectation: "spec" (default) or "guideline". */
	FString Source = TEXT("spec");
	/** Derivation of a guideline expectation; empty when absent. */
	FString Notes;
};

/** Result of a run in the fixture's "expected" shape, built by the harness as JSON. */
struct FHtnScenarioResult
{
	/** Object with the fields end, ticks, succeeded, plans, planStats, cost, ticksLog and, when rewards exist, returns. */
	TSharedPtr<FJsonObject> Json;
};

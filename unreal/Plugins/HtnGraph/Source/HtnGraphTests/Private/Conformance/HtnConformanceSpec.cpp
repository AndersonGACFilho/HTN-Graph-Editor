#include "Conformance/HtnConformanceHarness.h"
#include "Conformance/HtnConformanceNativePath.h"
#include "Conformance/HtnScenarioLoader.h"
#include "Conformance/HtnScenarioResultSerializer.h"
#include "Dom/JsonObject.h"
#include "Dom/JsonValue.h"
#include "Misc/AutomationTest.h"

namespace UE::HtnGraph::Private::ConformanceSpec
{
	/** One comparable aspect of a result: the test name of #27 and the label used in the failure text. */
	enum class EAspect : uint8
	{
		End,
		Plans,
		PlanStats,
		Cost,
		TickLog,
		Returns
	};

	struct FAspectInfo
	{
		EAspect Aspect;
		const TCHAR* TestName;
		const TCHAR* Label;
		const TCHAR* Field;
	};

	constexpr FAspectInfo Aspects[] = {
	    {EAspect::End, TEXT("ScenarioEnd_RunByHarness_MatchesExpected"), TEXT("End"), nullptr},
	    {EAspect::Plans, TEXT("ScenarioPlans_RunByHarness_MatchExpected"), TEXT("Plans"), TEXT("plans")},
	    {EAspect::PlanStats, TEXT("ScenarioPlanStats_RunByHarness_MatchExpected"), TEXT("PlanStats"), TEXT("planStats")},
	    {EAspect::Cost, TEXT("ScenarioCost_RunByHarness_MatchesExpected"), TEXT("Cost"), TEXT("cost")},
	    {EAspect::TickLog, TEXT("ScenarioTickLog_RunByHarness_MatchesExpected"), TEXT("TickLog"), TEXT("ticksLog")},
	    {EAspect::Returns, TEXT("ScenarioReturns_RunByHarness_MatchExpected"), TEXT("Returns"), TEXT("returns")},
	};

	TSharedPtr<FJsonValue> FieldOrNull(const TSharedPtr<FJsonObject>& Object, const TCHAR* Field)
	{
		const TSharedPtr<FJsonValue> Value = Object.IsValid() ? Object->TryGetField(Field) : nullptr;
		return Value.IsValid() ? Value : MakeShared<FJsonValueNull>();
	}

	/** The aspect of a result object: a field, or for End the object { end, ticks, succeeded }. */
	TSharedPtr<FJsonValue> Select(const TSharedPtr<FJsonObject>& Result, const FAspectInfo& Aspect)
	{
		if (Aspect.Aspect != EAspect::End)
		{
			return FieldOrNull(Result, Aspect.Field);
		}
		const TSharedRef<FJsonObject> End = MakeShared<FJsonObject>();
		for (const TCHAR* Field : {TEXT("end"), TEXT("ticks"), TEXT("succeeded")})
		{
			End->SetField(Field, FieldOrNull(Result, Field));
		}
		return MakeShared<FJsonValueObject>(End);
	}

	bool HasAspect(const FHtnScenario& Scenario, const FAspectInfo& Aspect)
	{
		return Aspect.Aspect != EAspect::Returns || FieldOrNull(Scenario.Expected, Aspect.Field)->Type != EJson::Null;
	}

	/** Why the cases of a scenario are disabled, or an empty string when they run. */
	FString DisabledReason(const IHtnConformanceHarness* Harness, const FHtnScenario& Scenario)
	{
		if (Harness == nullptr)
		{
			return TEXT("No conformance harness yet");
		}
		const TArray<FString> Features = Harness->GetFeatures();
		FString Missing;
		for (const FString& Feature : Scenario.Requires)
		{
			if (!Features.Contains(Feature))
			{
				Missing += (Missing.IsEmpty() ? TEXT("") : TEXT(", ")) + Feature;
			}
		}
		return Missing.IsEmpty() ? Harness->GetDisabledReason(Scenario) : TEXT("The harness lacks the features: ") + Missing;
	}
} // namespace UE::HtnGraph::Private::ConformanceSpec

BEGIN_DEFINE_SPEC(FHtnConformanceSpec, "HtnGraph.Conformance.Fixtures", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

TUniquePtr<IHtnConformanceHarness> Harness;

/** Results of this test session, by scenario id: each scenario runs once. */
TMap<FString, FHtnScenarioResult> Results;

const FHtnScenarioResult& RunOnce(const FHtnScenario& Scenario)
{
	if (const FHtnScenarioResult* Cached = Results.Find(Scenario.Id))
	{
		return *Cached;
	}
	return Results.Add(Scenario.Id, Harness->Run(Scenario));
}

END_DEFINE_SPEC(FHtnConformanceSpec)

void FHtnConformanceSpec::Define()
{
	using namespace UE::HtnGraph::Private::ConformanceSpec;

	TValueOrError<TArray<FHtnScenario>, FHtnScenarioFormatError> Loaded = FHtnScenarioLoader::LoadAll();
	if (Loaded.HasError())
	{
		const FString Error = Loaded.GetError().ToString();
		It(TEXT("Fixtures_Load_Succeeds"), [this, Error]()
		{
			AddError(Error);
		});
		return;
	}

	Harness = CreateConformanceHarness();
	TArray<FString> Reasons;
	for (FHtnScenario& Loose : Loaded.GetValue())
	{
		const TSharedRef<const FHtnScenario> Scenario = MakeShared<const FHtnScenario>(MoveTemp(Loose));
		const FString Reason = DisabledReason(Harness.Get(), *Scenario);
		TArray<FString> DisabledCases;
		for (const FAspectInfo& Aspect : Aspects)
		{
			if (!HasAspect(*Scenario, Aspect))
			{
				continue;
			}
			const FString CaseName = FString::Printf(TEXT("%s(%s)"), Aspect.TestName, *Scenario->Id);
			auto Compare = [this, Scenario, Aspect]()
			{
				const FHtnScenarioResult& Result = RunOnce(*Scenario);
				const FString Actual = FHtnScenarioResultSerializer::Serialize(Select(Result.Json, Aspect));
				const FString Expected = FHtnScenarioResultSerializer::Serialize(Select(Scenario->Expected, Aspect));
				TestEqual(*FString::Printf(TEXT("%s of %s"), Aspect.Label, *Scenario->Id), Actual, Expected);
			};
			if (Reason.IsEmpty())
			{
				It(CaseName, Compare);
			}
			else
			{
				xIt(CaseName, Compare);
				DisabledCases.Add(CaseName);
			}
		}
		if (!Reason.IsEmpty())
		{
			Reasons.Add(FString::Printf(TEXT("%s: %s; disabled: %s"), *Scenario->Id, *Reason, *FString::Join(DisabledCases, TEXT(", "))));
		}

		// Native path (#150): the first plan through the native core's adapter, one case per fixture.
		const FString NativeReason = FHtnConformanceNativePath::DisabledReason(*Scenario);
		auto CompareNative = [this, Scenario]()
		{
			const FString Actual = FHtnConformanceNativePath::Run(*Scenario);
			AddInfo(Actual);
			TestEqual(*FString::Printf(TEXT("Native plan of %s"), *Scenario->Id), Actual, FHtnConformanceNativePath::Expected(*Scenario));
		};
		if (NativeReason.IsEmpty())
		{
			It(Scenario->Id, CompareNative);
		}
		else
		{
			xIt(Scenario->Id, CompareNative);
			Reasons.Add(FString::Printf(TEXT("%s: %s; disabled: %s"), *Scenario->Id, *NativeReason, *Scenario->Id));
		}
	}

	if (!Reasons.IsEmpty())
	{
		It(TEXT("Fixtures_Disabled_ReportsReasons"), [this, Reasons]()
		{
			for (const FString& Reason : Reasons)
			{
				AddInfo(Reason);
			}
		});
	}
}

#include "Core/Planning/HtnTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Planning/HtnMethodScore.h"

BEGIN_DEFINE_SPEC(FHtnMethodScoresSpec, "HtnGraph.Core.MethodScores", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Evaluates Score on the state of Domain: the value as text, or the error text. */
static FString ScoreText(const FHtnMethodScore& Score, const UE::HtnGraph::Private::PlanningTests::FStrategyDomain& Domain)
{
	if (!Domain.IsValid())
	{
		return Domain.Error;
	}
	const THtnResult<double> Result = Score.Evaluate(Domain.State->GetView());
	return Result.HasError() ? Result.GetError().ToString() : FString::SanitizeFloat(Result.GetValue());
}

END_DEFINE_SPEC(FHtnMethodScoresSpec)

void FHtnMethodScoresSpec::Define()
{
	using namespace UE::HtnGraph::Private::PlanningTests;

	It(TEXT("Constant_AnyState_ReturnsValue"), [this]()
	{
		TestEqual(TEXT("Score"), ScoreText(FHtnMethodScores::Constant(3.5), FStrategyDomain::Pick(0)), FString(TEXT("3.5")));
	});

	It(TEXT("FromKey_IntValue_ReturnsDouble"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0, {TEXT("cost")});
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.State->Set(TEXT("cost"), FHtnWorldValue::FromInt(2)));
		}

		TestEqual(TEXT("Score"), ScoreText(FHtnMethodScores::FromKey(TEXT("cost")), Domain), FString(TEXT("2.0")));
	});

	It(TEXT("FromKey_FloatValue_ReturnsValue"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0, {TEXT("cost")});
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.State->Set(TEXT("cost"), FHtnWorldValue::FromFloat(1.5)));
		}

		TestEqual(TEXT("Score"), ScoreText(FHtnMethodScores::FromKey(TEXT("cost")), Domain), FString(TEXT("1.5")));
	});

	It(TEXT("FromKey_MissingKey_ReturnsMissingWorldKeyError"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0, {TEXT("cost")});
		const THtnResult<double> Result = FHtnMethodScores::FromKey(TEXT("cost")).Evaluate(Domain.State->GetView());

		TestTrue(TEXT("Error"), Result.HasError() && Result.GetError().Kind == EHtnErrorKind::MissingWorldKey && Result.GetError().Key == FName(TEXT("cost")) && Result.GetError().Message == TEXT("Score key 'cost' is missing from the world state."));
	});

	It(TEXT("FromKey_KeyTheDomainDoesNotKnow_ReturnsMissingWorldKeyError"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0);
		const THtnResult<double> Result = FHtnMethodScores::FromKey(TEXT("cost")).Evaluate(Domain.State->GetView());

		TestTrue(TEXT("Error"), Result.HasError() && Result.GetError().Kind == EHtnErrorKind::MissingWorldKey && Result.GetError().Key == FName(TEXT("cost")));
	});

	It(TEXT("FromKey_BoolValue_ReturnsWorldValueError"), [this]()
	{
		const FStrategyDomain Domain = FStrategyDomain::Pick(0, {TEXT("cost")});
		if (Domain.IsValid())
		{
			static_cast<void>(Domain.State->Set(TEXT("cost"), FHtnWorldValue::FromBool(true)));
		}

		TestEqual(TEXT("Score"), ScoreText(FHtnMethodScores::FromKey(TEXT("cost")), Domain), FString(TEXT("WorldValue: Score key 'cost' holds Bool; expected Int or Float.")));
	});

	It(TEXT("Function_AnyState_ReturnsItsResult"), [this]()
	{
		const FHtnMethodScore Score([](const FHtnNativeWorldStateView& State) -> THtnResult<double>
		{
			return MakeValue(static_cast<double>(State.Num()) + 0.25);
		});

		TestEqual(TEXT("Score"), ScoreText(Score, FStrategyDomain::Pick(0)), FString(TEXT("0.25")));
	});
}

#include "Core/Native/HtnNativeTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeErrors.h"

BEGIN_DEFINE_SPEC(FHtnNativeErrorsSpec, "HtnGraph.Core.NativeErrors", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Plans the primitive earn of a domain whose effect is gold + Operand (no default), from State's gold. */
FString PlanEarnText(const TOptional<int64> Gold)
{
	using namespace UE::HtnGraph::Private::NativeTests;
	FHtnNativeDomainBuilder Builder(TEXT("Economy"));
	Builder.Compound(TEXT("Work"))
	    .Method(TEXT("Earn"))
	    .Action(TEXT("Earn"))
	    .Do(TEXT("demo.earn"))
	    .Effect(TEXT("earn eff"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& Effects)
	{
		Effects.Add(TEXT("gold"), FHtnWorldValue::FromInt(1));
	});
	FString Error;
	const TSharedPtr<const FHtnNativeDomain> Domain = BuildOrNull(Builder, Error);
	if (!Domain.IsValid())
	{
		return Error;
	}
	FHtnNativeWorldState State(Domain.ToSharedRef());
	if (Gold.IsSet())
	{
		static_cast<void>(State.Set(TEXT("gold"), FHtnWorldValue::FromInt(Gold.GetValue())));
	}
	FHtnNativePlanner Planner(Domain.ToSharedRef());
	const THtnResult<bool> Result = PlanRoot(Planner, State, FHtnNativeTaskRef::Primitive(Domain->FindPrimitive(TEXT("earn"))));
	return Result.HasError() ? Result.GetError().Message : FString(TEXT("planned"));
}

END_DEFINE_SPEC(FHtnNativeErrorsSpec)

void FHtnNativeErrorsSpec::Define()
{
	using namespace UE::HtnGraph::Private::NativeTests;

	It(TEXT("InvalidId_MapsToInvalidIdKind"), [this]()
	{
		TestTrue(TEXT("InvalidId kind"), FHtnNativeErrors::KindOf(EHtnNativeStatus::InvalidId) == EHtnErrorKind::InvalidId);
	});

	It(TEXT("DuplicateId_MessageMatchesCSharp"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Escape"));
		Builder.Compound(TEXT("escape!"));

		TestEqual(TEXT("Error"), BuildErrorText(Builder),
		          FString(TEXT("DomainDefinition: Domain definition is invalid:\n- Compound ID 'escape' is declared twice")));
	});

	It(TEXT("MissingKey_MessageMatchesCSharp"), [this]()
	{
		TestEqual(TEXT("Message"), PlanEarnText({}), FString(TEXT("Cannot apply operator '+' to missing world state key 'gold' without a Default.")));
	});

	It(TEXT("Overflow_MessageMatchesCSharp"), [this]()
	{
		TestEqual(TEXT("Message"), PlanEarnText(MAX_int64), FString(TEXT("Operator '+' overflows a 64-bit integer: 9223372036854775807 + 1.")));
	});

	It(TEXT("Frozen_MessageMatchesCSharp"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		static_cast<void>(Builder.Build());
		Builder.Compound(TEXT("Late"));

		TestEqual(TEXT("Error"), BuildErrorText(Builder), FString(TEXT("InvalidOperation: The builder has already built its domain")));
	});
}

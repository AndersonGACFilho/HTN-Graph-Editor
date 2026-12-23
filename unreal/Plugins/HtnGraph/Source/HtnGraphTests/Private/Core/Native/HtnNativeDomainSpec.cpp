#include "Core/Native/HtnNativeTestDomains.h"
#include "Domain/HtnValidationCodes.h"
#include "Misc/AutomationTest.h"

BEGIN_DEFINE_SPEC(FHtnNativeDomainSpec, "HtnGraph.Core.NativeDomain", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** The texts of the issues with Code, joined with "; ", or the build error. */
static FString IssueTexts(FHtnNativeDomainBuilder& Builder, const TCHAR* Code)
{
	FString Error;
	const TSharedPtr<const FHtnNativeDomain> Domain = UE::HtnGraph::Private::NativeTests::BuildOrNull(Builder, Error);
	if (!Domain.IsValid())
	{
		return Error;
	}
	TArray<FString> Texts;
	for (const FHtnNativeValidationIssue& Issue : Domain->Validate().WithCode(Code))
	{
		Texts.Add(Issue.Text);
	}
	return FString::Join(Texts, TEXT("; "));
}

END_DEFINE_SPEC(FHtnNativeDomainSpec)

void FHtnNativeDomainSpec::Define()
{
	using namespace UE::HtnGraph::Private::NativeTests;

	It(TEXT("Build_InvalidTaskId_UsesTheCoreMessage"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Go"), TEXT("Go To"));

		TestEqual(TEXT("Error"), BuildErrorText(Builder),
		          FString(TEXT("DomainDefinition: Domain definition is invalid:\n- Invalid task ID 'Go To': expected lowercase letters, digits and underscores, segments separated by '/'")));
	});

	It(TEXT("Build_InvalidMethodId_UsesTheCoreMessage"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Escape")).Method(TEXT("Way"), TEXT("escape"));

		TestEqual(TEXT("Error"), BuildErrorText(Builder),
		          FString(TEXT("DomainDefinition: Domain definition is invalid:\n- Invalid method ID 'escape': expected compound.method in lowercase letters, digits and underscores")));
	});

	It(TEXT("Build_MethodIdOfAnotherCompound_Builds"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Escape")).Method(TEXT("Way"), TEXT("other.way"));
		FString Error;
		const TSharedPtr<const FHtnNativeDomain> Domain = BuildOrNull(Builder, Error);

		TestEqual(TEXT("Method ID"), Domain.IsValid() ? Domain->GetMethods()[0].Id : FName(*Error), FName(TEXT("other.way")));
	});

	It(TEXT("Build_DuplicateCompoundId_UsesTheCoreMessage"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Escape"));
		Builder.Compound(TEXT("escape!"));

		TestEqual(TEXT("Problems"), BuildErrorText(Builder),
		          FString(TEXT("DomainDefinition: Domain definition is invalid:\n- Compound ID 'escape' is declared twice")));
	});

	It(TEXT("Build_SecondDoOnPrimitive_ReturnsInvalidOperationError"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Attack")).Method(TEXT("Fire")).Action(TEXT("Shoot")).Do(TEXT("demo.shoot")).Do(TEXT("demo.fire"));

		TestEqual(TEXT("Error"), BuildErrorText(Builder), FString(TEXT("InvalidOperation: Primitive 'Shoot' already has an action")));
	});

	It(TEXT("Include_OtherDomain_QualifiesItsCompounds"), [this]()
	{
		FHtnNativeDomainBuilder CombatBuilder(TEXT("Combat"));
		CombatBuilder.Compound(TEXT("Attack")).Method(TEXT("Fire")).Action(TEXT("Shoot")).Do(TEXT("demo.shoot"));
		FString Error;
		const TSharedPtr<const FHtnNativeDomain> Combat = BuildOrNull(CombatBuilder, Error);
		FHtnNativeDomainBuilder Builder(TEXT("Npc"));
		if (Combat.IsValid())
		{
			Builder.Include(Combat.ToSharedRef());
		}
		const TSharedPtr<const FHtnNativeDomain> Domain = BuildOrNull(Builder, Error);

		TestEqual(TEXT("Compound ID"), Domain.IsValid() && Domain->GetCompounds().Num() == 1 ? Domain->GetCompounds()[0].Id : FName(*Error),
		          FName(TEXT("combat/attack")));
	});

	It(TEXT("Build_SharedDomain_OutlivesTheBuilder"), [this]()
	{
		TSharedPtr<const FHtnNativeDomain> Domain;
		{
			FHtnNativeDomainBuilder Builder(TEXT("Shared Things"));
			FString Error;
			Domain = BuildOrNull(Builder, Error);
		}

		TestEqual(TEXT("Text"), Domain.IsValid() ? Domain->ToString() : FString(), FString(TEXT("Domain(shared_things)")));
	});

	It(TEXT("Validate_PrimitiveWithoutAction_ReportsTheCoreIssue"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Attack")).Method(TEXT("Fire")).Action(TEXT("Shoot"));

		TestEqual(TEXT("Issues"), IssueTexts(Builder, FHtnValidationCodes::PrimitiveWithoutAction),
		          FString(TEXT("Error [primitive-without-action] Primitive shoot: Primitive 'shoot' has no action.")));
	});

	It(TEXT("Validate_KeysDifferingOnlyByCase_ReportsWarning"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddConstraint(TEXT("Has A"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Is(TEXT("HasA"), FHtnWorldValue::FromBool(true));
		});
		Builder.AddEffectSet(TEXT("Take A"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& Effects)
		{
			Effects.Set(TEXT("hasa"), FHtnWorldValue::FromBool(true));
		});

		TestEqual(TEXT("Issues"), IssueTexts(Builder, FHtnValidationCodes::KeyCaseCollision),
		          FString(TEXT("Warning [key-case-collision] Domain d: Keys 'HasA' and 'hasa' differ only by case and are the same key in Unreal.")));
	});

	It(TEXT("Validate_SameKeySameCase_ReportsNothing"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddConstraint(TEXT("Has A"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Is(TEXT("HasA"), FHtnWorldValue::FromBool(true));
		});
		Builder.AddEffectSet(TEXT("Take A"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& Effects)
		{
			Effects.Set(TEXT("HasA"), FHtnWorldValue::FromBool(true));
		});

		TestEqual(TEXT("Issues"), IssueTexts(Builder, FHtnValidationCodes::KeyCaseCollision), FString());
	});
}

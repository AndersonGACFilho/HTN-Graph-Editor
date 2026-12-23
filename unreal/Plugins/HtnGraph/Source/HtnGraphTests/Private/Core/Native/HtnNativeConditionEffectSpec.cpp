#include "Core/Native/HtnNativeTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeWorldStateWriter.h"

BEGIN_DEFINE_SPEC(FHtnNativeConditionEffectSpec, "HtnGraph.Core.NativeConditionEffect", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Builds the domain; adds an error and returns null when it fails. */
TSharedPtr<const FHtnNativeDomain> Build(FHtnNativeDomainBuilder& Builder)
{
	FString Error;
	TSharedPtr<const FHtnNativeDomain> Domain = UE::HtnGraph::Private::NativeTests::BuildOrNull(Builder, Error);
	if (!Domain.IsValid())
	{
		AddError(Error);
	}
	return Domain;
}

END_DEFINE_SPEC(FHtnNativeConditionEffectSpec)

void FHtnNativeConditionEffectSpec::Define()
{
	using namespace UE::HtnGraph::Private::NativeTests;

	It(TEXT("AddCustomConstraint_CalledWithoutLocation_CapturesCallerLine"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		const int32 Line = __LINE__ + 1;
		Builder.AddCustomConstraint(TEXT("Always"), [](const FHtnNativeWorldStateView&)
		{
			return true;
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);

		TestEqual(TEXT("Origin"), Domain.IsValid() ? Domain->GetConstraints()[0].Origin : FString(),
		          FString::Printf(TEXT("lambda at HtnNativeConditionEffectSpec.cpp:%d"), Line));
	});

	It(TEXT("StateWriter_SetThenTryGet_ReadsTheValue"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Key(TEXT("ammo"));
		FString Read;
		Builder.AddCustomEffectSet(TEXT("Reload"), EHtnEffectType::PlanOnly, [&Read](FHtnNativeWorldStateWriter& Writer)
		{
			static_cast<void>(Writer.Set(TEXT("ammo"), FHtnWorldValue::FromInt(6)));
			FHtnWorldValue Value;
			Read = Writer.TryGet(TEXT("ammo"), Value) ? Value.ToString() : FString(TEXT("missing"));
			return true;
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		if (Domain.IsValid())
		{
			FHtnNativeWorldState State(Domain.ToSharedRef());
			static_cast<void>(State.ApplyEffectSet(Domain->FindEffectSet(TEXT("Reload"))));
		}

		TestEqual(TEXT("Read"), Read, FString(TEXT("6")));
	});

	It(TEXT("ApplyEffectSet_FreeLogicReturnsFalse_ReturnsCallbackError"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddCustomEffectSet(TEXT("Jammed"), EHtnEffectType::PlanOnly, [](FHtnNativeWorldStateWriter&)
		{
			return false;
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FString Error;
		if (Domain.IsValid())
		{
			FHtnNativeWorldState State(Domain.ToSharedRef());
			const FHtnVoidResult Result = State.ApplyEffectSet(Domain->FindEffectSet(TEXT("Jammed")));
			Error = Result.HasError() ? Result.GetError().ToString() : FString();
		}

		TestEqual(TEXT("Error"), Error, FString(TEXT("Callback: Free-logic effect set 'Jammed' failed with code -1.")));
	});

	It(TEXT("Plan_CustomEffectSet_IsSeenByLaterPreconditions"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddCustomEffectSet(TEXT("Arm"), EHtnEffectType::PlanOnly, [](FHtnNativeWorldStateWriter& Writer)
		{
			return Writer.Set(TEXT("armed"), FHtnWorldValue::FromBool(true)).HasValue();
		});
		Builder.Compound(TEXT("Attack"))
		    .Method(TEXT("Arm And Fire"))
		    .Action(TEXT("Arm"))
		    .Do(TEXT("demo.arm"))
		    .Effect(TEXT("Arm"))
		    .End()
		    .Action(TEXT("Fire"))
		    .Do(TEXT("demo.fire"))
		    .Condition(TEXT("Armed"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Is(TEXT("armed"), FHtnWorldValue::FromBool(true));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FString Plan;
		if (Domain.IsValid())
		{
			const FHtnNativeWorldState State(Domain.ToSharedRef());
			FHtnNativePlanner Planner(Domain.ToSharedRef());
			static_cast<void>(PlanRoot(Planner, State, FHtnNativeTaskRef::Compound(0)));
			Plan = TaskIds(*Domain, Planner);
		}

		TestEqual(TEXT("Plan"), Plan, FString(TEXT("arm, fire")));
	});

	It(TEXT("FindUnsatisfied_PresentKey_ReportsTheActualValue"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddConstraint(TEXT("Has Ammo"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Greater(TEXT("Ammo"), FHtnWorldValue::FromInt(0));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FString Text;
		if (Domain.IsValid())
		{
			FHtnNativeWorldState State(Domain.ToSharedRef());
			static_cast<void>(State.Set(TEXT("Ammo"), FHtnWorldValue::FromInt(0)));
			const int32 Constraint = Domain->FindConstraint(TEXT("Has Ammo"));
			const THtnResult<TArray<FHtnNativeUnsatisfiedCondition>> Report = State.FindUnsatisfied(MakeArrayView(&Constraint, 1));
			Text = Report.HasValue() && Report.GetValue().Num() == 1 ? Report.GetValue()[0].Text : FString();
		}

		TestEqual(TEXT("Entry"), Text, FString(TEXT("Has Ammo: Ammo > 0 (actual 0)")));
	});

	It(TEXT("ConstraintAt_DataConstraint_ReadsBackTheConditions"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddConstraint(TEXT("Ready"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Greater(TEXT("Ammo"), FHtnWorldValue::FromInt(0)).Is(TEXT("Name"), FHtnWorldValue::FromString(TEXT("Bob")));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		TArray<FString> Texts;
		if (Domain.IsValid())
		{
			for (const FHtnNativeCondition& Condition : Domain->GetConstraints()[0].Conditions)
			{
				Texts.Add(Condition.Text);
			}
		}

		TestEqual(TEXT("Conditions"), FString::Join(Texts, TEXT("; ")), FString(TEXT("Ammo > 0; Name = \"Bob\"")));
	});

	It(TEXT("EffectSetAt_DataSet_ReadsBackTheEffects"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddEffectSet(TEXT("Shoot"), EHtnEffectType::PlanAndExecute, [](FHtnNativeEffectListBuilder& Effects)
		{
			Effects.Subtract(TEXT("Ammo"), FHtnWorldValue::FromInt(1), FHtnWorldValue::FromInt(10)).Not(TEXT("WeaponReady"));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		TArray<FString> Texts;
		if (Domain.IsValid())
		{
			for (const FHtnNativeEffect& Effect : Domain->GetEffectSets()[0].Effects)
			{
				Texts.Add(Effect.Text);
			}
		}

		TestEqual(TEXT("Effects"), FString::Join(Texts, TEXT("; ")), FString(TEXT("Ammo - 1 (default 10); not WeaponReady")));
	});

	It(TEXT("AddEffectSet_EveryOperator_IsAccepted"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddEffectSet(TEXT("All"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& Effects)
		{
			const FHtnWorldValue Two = FHtnWorldValue::FromInt(2);
			Effects.Set(TEXT("a"), Two).Add(TEXT("a"), Two).Subtract(TEXT("a"), Two).Multiply(TEXT("a"), Two).Divide(TEXT("a"), Two);
			Effects.Modulo(TEXT("a"), Two).Power(TEXT("a"), Two).FloorDivide(TEXT("a"), Two).Not(TEXT("b"));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);

		TestEqual(TEXT("Effects"), Domain.IsValid() ? Domain->GetEffectSets()[0].Effects.Num() : 0, 9);
	});
}

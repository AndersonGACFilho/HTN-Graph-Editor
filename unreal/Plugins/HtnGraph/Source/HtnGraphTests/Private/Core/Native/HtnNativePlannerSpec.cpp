#include "Core/Native/HtnNativeTestDomains.h"
#include "Misc/AutomationTest.h"
#include "Native/HtnNativeErrors.h"

BEGIN_DEFINE_SPEC(FHtnNativePlannerSpec, "HtnGraph.Core.NativePlanner", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** The fixture; adds an error when it does not build. */
UE::HtnGraph::Private::NativeTests::FKeyDoor KeyDoor(FHtnNativeConstraintFunction AcquireKey = nullptr, const int32 MaxDepth = FHtnNativePlanner::DefaultMaxDepth)
{
	UE::HtnGraph::Private::NativeTests::FKeyDoor Fixture = UE::HtnGraph::Private::NativeTests::FKeyDoor::Create(MoveTemp(AcquireKey), MaxDepth);
	if (!Fixture.Domain.IsValid())
	{
		AddError(Fixture.Error);
	}
	return Fixture;
}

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

/** Plans Root from State and returns "true", "false" or the error text. */
static FString PlanText(FHtnNativePlanner& Planner, const FHtnNativeWorldState& State, const TArray<FHtnNativeTaskRef>& Roots)
{
	const THtnResult<bool> Result = Planner.Plan(State, Roots);
	return Result.HasError() ? Result.GetError().ToString() : FString(Result.GetValue() ? TEXT("true") : TEXT("false"));
}

END_DEFINE_SPEC(FHtnNativePlannerSpec)

void FHtnNativePlannerSpec::Define()
{
	using namespace UE::HtnGraph::Private::NativeTests;

	It(TEXT("KeyDoor_PlansFixturePlan"), [this]()
	{
		FKeyDoor Fixture = KeyDoor();
		if (Fixture.Domain.IsValid())
		{
			static_cast<void>(Fixture.Plan());
		}

		TestEqual(TEXT("Plan"), Fixture.Domain.IsValid() ? TaskIds(*Fixture.Domain, *Fixture.Planner) : FString(), FString(KeyDoorTasks));
	});

	It(TEXT("KeyDoor_RecordsMatchFixture"), [this]()
	{
		FKeyDoor Fixture = KeyDoor();
		if (Fixture.Domain.IsValid())
		{
			static_cast<void>(Fixture.Plan());
		}

		TestEqual(TEXT("Records"), Fixture.Domain.IsValid() ? RecordTexts(*Fixture.Domain, *Fixture.Planner) : FString(), FString(KeyDoorRecords));
	});

	It(TEXT("Plan_Fixture01_ReturnsTrue"), [this]()
	{
		FKeyDoor Fixture = KeyDoor();

		TestEqual(TEXT("Result"), Fixture.Domain.IsValid() ? Fixture.PlanText() : FString(), FString(TEXT("true")));
	});

	It(TEXT("Plan_Fixture01_LeavesTheGivenStateUnchanged"), [this]()
	{
		FKeyDoor Fixture = KeyDoor();
		FHtnWorldValue Done = FHtnWorldValue::FromInt(0);
		if (Fixture.Domain.IsValid())
		{
			static_cast<void>(Fixture.Plan());
			Fixture.State->TryGet(TEXT("done"), Done);
		}

		TestTrue(TEXT("done = false"), Done.StrictEquals(FHtnWorldValue::FromBool(false)));
	});

	It(TEXT("FreeLogic_IsCalled"), [this]()
	{
		int32 Calls = 0;
		FKeyDoor Fixture = KeyDoor([&Calls](const FHtnNativeWorldStateView&)
		{
			++Calls;
			return true;
		});
		if (Fixture.Domain.IsValid())
		{
			static_cast<void>(Fixture.Plan());
		}

		TestEqual(TEXT("Calls"), Calls, 1);
	});

	It(TEXT("Plan_FreeLogicPrecondition_ReturnsTheFixtureTasks"), [this]()
	{
		FKeyDoor Fixture = KeyDoor([](const FHtnNativeWorldStateView& View)
		{
			return View.IsBool(TEXT("has_key"), false);
		});
		if (Fixture.Domain.IsValid())
		{
			static_cast<void>(Fixture.Plan());
		}

		TestEqual(TEXT("Plan"), Fixture.Domain.IsValid() ? TaskIds(*Fixture.Domain, *Fixture.Planner) : FString(), FString(KeyDoorTasks));
	});

	It(TEXT("FreeLogicFalse_SkipsMethod"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.AddCustomConstraint(TEXT("Blocked"), [](const FHtnNativeWorldStateView&)
		{
			return false;
		});
		FHtnNativeCompoundBuilder Go = Builder.Compound(TEXT("Go"));
		Go.Method(TEXT("Teleport")).Condition(TEXT("Blocked")).Action(TEXT("Blink")).Do(TEXT("demo.blink"));
		Go.Method(TEXT("Walk")).Action(TEXT("Step")).Do(TEXT("demo.step"));
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FString Records;
		if (Domain.IsValid())
		{
			const FHtnNativeWorldState State(Domain.ToSharedRef());
			FHtnNativePlanner Planner(Domain.ToSharedRef());
			static_cast<void>(PlanRoot(Planner, State, FHtnNativeTaskRef::Compound(0)));
			Records = RecordTexts(*Domain, Planner);
		}

		TestEqual(TEXT("Records"), Records, FString(TEXT("go.walk go [0,1) 0")));
	});

	It(TEXT("DepthLimit_FailsCompound"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Loop")).Method(TEXT("Again")).Action(TEXT("Step")).Do(TEXT("demo.step")).End().Call(TEXT("Loop"));
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FString Result;
		if (Domain.IsValid())
		{
			const FHtnNativeWorldState State(Domain.ToSharedRef());
			FHtnNativePlanner Planner(Domain.ToSharedRef(), 3);
			Result = PlanText(Planner, State, {FHtnNativeTaskRef::Compound(0)});
		}

		TestEqual(TEXT("Result"), Result, FString(TEXT("false")));
	});

	It(TEXT("ConstructAfterFreeze_ReturnsFrozenError"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		static_cast<void>(Builder.Build());
		Builder.Compound(TEXT("Late"));

		TestEqual(TEXT("Error"), BuildErrorText(Builder), FString::Printf(TEXT("InvalidOperation: %s"), FHtnNativeErrors::FrozenMessage));
	});

	It(TEXT("MovedPlanner_IsInvalid"), [this]()
	{
		FKeyDoor Fixture = KeyDoor();
		bool bMovedFromValid = true;
		if (Fixture.Domain.IsValid())
		{
			FHtnNativePlanner Moved = MoveTemp(*Fixture.Planner);
			bMovedFromValid = Fixture.Planner->IsValid();
		}

		TestFalse(TEXT("Moved-from planner valid"), bMovedFromValid);
	});

	It(TEXT("Plan_FromInsideFreeLogic_ReturnsNotReentrant"), [this]()
	{
		FString Inner;
		FKeyDoor* Self = nullptr;
		FKeyDoor Fixture = KeyDoor([&Inner, &Self](const FHtnNativeWorldStateView&)
		{
			if (Self != nullptr)
			{
				Inner = Self->PlanText();
			}
			return true;
		});
		Self = &Fixture;
		if (Fixture.Domain.IsValid())
		{
			static_cast<void>(Fixture.Plan());
		}

		TestEqual(TEXT("Inner result"), Inner, FString(TEXT("InvalidOperation: Planner.Plan is not reentrant.")));
	});

	It(TEXT("Plan_AddOnMissingKey_ReturnsMissingWorldKeyError"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Work")).Method(TEXT("Earn")).Action(TEXT("Earn")).Do(TEXT("demo.earn")).Effect(TEXT("earn"), EHtnEffectType::PlanOnly, [](FHtnNativeEffectListBuilder& Effects)
		{
			Effects.Add(TEXT("gold"), FHtnWorldValue::FromInt(1));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FHtnError Error;
		if (Domain.IsValid())
		{
			const FHtnNativeWorldState State(Domain.ToSharedRef());
			FHtnNativePlanner Planner(Domain.ToSharedRef());
			const THtnResult<bool> Result = PlanRoot(Planner, State, FHtnNativeTaskRef::Compound(0));
			Error = Result.HasError() ? Result.GetError() : FHtnError();
		}

		TestTrue(TEXT("MissingWorldKey on gold"), Error.Kind == EHtnErrorKind::MissingWorldKey && Error.Key == FName(TEXT("gold")));
	});

	It(TEXT("Plan_StringConditionOnRuntimeText_PlansTheTask"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Greet")).Method(TEXT("Bob")).Action(TEXT("Wave")).Do(TEXT("demo.wave")).Condition(TEXT("Is Bob"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Is(TEXT("name"), FHtnWorldValue::FromString(TEXT("bob")));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		FString Result;
		if (Domain.IsValid())
		{
			FHtnNativeWorldState State(Domain.ToSharedRef());
			static_cast<void>(State.Set(TEXT("name"), FHtnWorldValue::FromString(TEXT("bob"))));
			FHtnNativePlanner Planner(Domain.ToSharedRef());
			Result = PlanText(Planner, State, {FHtnNativeTaskRef::Compound(0)});
		}

		TestEqual(TEXT("Result"), Result, FString(TEXT("true")));
	});

	It(TEXT("Plan_FailingSecondRoot_CountsOnePlannedRoot"), [this]()
	{
		FHtnNativeDomainBuilder Builder(TEXT("D"));
		Builder.Compound(TEXT("Easy")).Method(TEXT("Do")).Action(TEXT("Step")).Do(TEXT("demo.step"));
		Builder.Compound(TEXT("Hard")).Method(TEXT("Never")).Condition(TEXT("Impossible"), [](FHtnNativeConditionListBuilder& Conditions)
		{
			Conditions.Is(TEXT("never"), FHtnWorldValue::FromBool(true));
		});
		const TSharedPtr<const FHtnNativeDomain> Domain = Build(Builder);
		int32 Planned = INDEX_NONE;
		if (Domain.IsValid())
		{
			const FHtnNativeWorldState State(Domain.ToSharedRef());
			FHtnNativePlanner Planner(Domain.ToSharedRef());
			static_cast<void>(Planner.Plan(State, {FHtnNativeTaskRef::Compound(0), FHtnNativeTaskRef::Compound(1)}));
			Planned = Planner.GetPlannedRoots();
		}

		TestEqual(TEXT("Planned roots"), Planned, 1);
	});
}

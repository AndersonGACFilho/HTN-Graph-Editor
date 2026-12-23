#include "Core/Native/HtnNativeTestDomains.h"
#include "Misc/AutomationTest.h"

BEGIN_DEFINE_SPEC(FHtnNativeWorldStateSpec, "HtnGraph.Core.NativeWorldState", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

TSharedPtr<const FHtnNativeDomain> Domain;

/** A domain with the given keys; adds an error when it does not build. */
TSharedRef<const FHtnNativeDomain> DomainWithKeys(const TArray<const TCHAR*>& Keys)
{
	using namespace UE::HtnGraph::Private::NativeTests;
	FHtnNativeDomainBuilder Builder(TEXT("D"));
	for (const TCHAR* Key : Keys)
	{
		Builder.Key(FName(Key));
	}
	FString Error;
	Domain = BuildOrNull(Builder, Error);
	if (!Domain.IsValid())
	{
		AddError(Error);
		FHtnNativeDomainBuilder Empty(TEXT("Empty"));
		Domain = BuildOrNull(Empty, Error);
	}
	return Domain.ToSharedRef();
}

/** The value of Key, or the text "missing". */
static FString ValueText(const FHtnNativeWorldState& State, const TCHAR* Key)
{
	FHtnWorldValue Value;
	return State.TryGet(FName(Key), Value) ? Value.ToString() : FString(TEXT("missing"));
}

END_DEFINE_SPEC(FHtnNativeWorldStateSpec)

void FHtnNativeWorldStateSpec::Define()
{
	It(TEXT("Set_Float_TryGetReturnsIt"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("speed")}));
		static_cast<void>(State.Set(TEXT("speed"), FHtnWorldValue::FromFloat(2.5)));
		FHtnWorldValue Value;
		State.TryGet(TEXT("speed"), Value);

		TestTrue(TEXT("2.5"), Value.StrictEquals(FHtnWorldValue::FromFloat(2.5)));
	});

	It(TEXT("TryGet_KeyNeverWritten_ReturnsFalse"), [this]()
	{
		const FHtnNativeWorldState State(DomainWithKeys({TEXT("speed")}));
		FHtnWorldValue Value;

		TestFalse(TEXT("Found"), State.TryGet(TEXT("speed"), Value));
	});

	It(TEXT("Set_RuntimeString_TryGetReturnsIt"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("name")}));
		static_cast<void>(State.Set(TEXT("name"), FHtnWorldValue::FromString(TEXT("bob"))));

		TestEqual(TEXT("Value"), ValueText(State, TEXT("name")), FString(TEXT("bob")));
	});

	It(TEXT("Set_UnknownKey_ReturnsInvalidArgumentError"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("speed")}));
		const FHtnVoidResult Result = State.Set(TEXT("ammo"), FHtnWorldValue::FromInt(1));

		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : FString(),
		          FString(TEXT("InvalidArgument: Unknown key 'ammo' for this domain.")));
	});

	It(TEXT("Set_KeysDifferingOnlyByCase_ShareOneEntry"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("HasA")}));
		static_cast<void>(State.Set(TEXT("HasA"), FHtnWorldValue::FromBool(true)));
		static_cast<void>(State.Set(TEXT("hasa"), FHtnWorldValue::FromBool(false)));

		TestEqual(TEXT("Count"), State.Num(), 1);
	});

	It(TEXT("Close_Uncommitted_RestoresOverwrittenValue"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a")}));
		static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(1)));
		{
			FHtnNativeTrialScope Trial = State.BeginTrial();
			static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(2)));
			static_cast<void>(Trial.Close());
		}

		TestEqual(TEXT("Value"), ValueText(State, TEXT("a")), FString(TEXT("1")));
	});

	It(TEXT("Close_OuterUncommittedAfterInnerCommitted_UndoesInnerWrites"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a")}));
		static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(1)));
		{
			FHtnNativeTrialScope Outer = State.BeginTrial();
			{
				FHtnNativeTrialScope Inner = State.BeginTrial();
				static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(3)));
				static_cast<void>(Inner.Commit());
			}
		}

		TestEqual(TEXT("Text"), State.ToString(), FString(TEXT("WorldState(a: 1)")));
	});

	It(TEXT("Close_OuterWhileInnerOpen_ReturnsTheCoreMessage"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a")}));
		FHtnNativeTrialScope Outer = State.BeginTrial();
		FHtnNativeTrialScope Inner = State.BeginTrial();
		const FHtnVoidResult Result = Outer.Close();

		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : FString(),
		          FString(TEXT("InvalidOperation: Trials must be disposed in reverse order of creation")));
	});

	It(TEXT("Commit_AfterClose_ReturnsTheCoreMessage"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a")}));
		FHtnNativeTrialScope Trial = State.BeginTrial();
		static_cast<void>(Trial.Close());
		const FHtnVoidResult Result = Trial.Commit();

		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : FString(), FString(TEXT("InvalidOperation: The trial is not open")));
	});

	It(TEXT("IsOpen_AfterClose_IsFalse"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a")}));
		FHtnNativeTrialScope Trial = State.BeginTrial();
		static_cast<void>(Trial.Close());

		TestFalse(TEXT("Open"), Trial.IsOpen());
	});

	It(TEXT("Version_RollbackWithWrites_IncrementsOnce"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a"), TEXT("b")}));
		{
			FHtnNativeTrialScope Trial = State.BeginTrial();
			static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(1)));
			static_cast<void>(State.Set(TEXT("b"), FHtnWorldValue::FromInt(2)));
		}

		TestEqual(TEXT("Version"), State.GetVersion(), static_cast<int64>(3));
	});

	It(TEXT("Copy_RuntimeString_KeepsTheText"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("name")}));
		static_cast<void>(State.Set(TEXT("name"), FHtnWorldValue::FromString(TEXT("bob"))));
		const FHtnNativeWorldState Copy = State.Copy();

		TestEqual(TEXT("Value"), ValueText(Copy, TEXT("name")), FString(TEXT("bob")));
	});

	It(TEXT("Copy_DuringTrial_HasNoOpenTrialAndVersionZero"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a")}));
		FHtnNativeTrialScope Trial = State.BeginTrial();
		static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(2)));
		const FHtnNativeWorldState Copy = State.Copy();

		TestEqual(TEXT("Depth plus version"), Copy.GetTrialDepth() + Copy.GetVersion(), static_cast<int64>(0));
	});

	It(TEXT("ToString_MixedValues_MatchesTheCSharpState"), [this]()
	{
		// The Unity test's keys b and B are one FName here (D-U4-1), so C replaces B; the text is the C# state's.
		FHtnNativeWorldState State(DomainWithKeys({TEXT("b"), TEXT("a"), TEXT("C"), TEXT("speed"), TEXT("name")}));
		static_cast<void>(State.Set(TEXT("b"), FHtnWorldValue::FromBool(true)));
		static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(-3)));
		static_cast<void>(State.Set(TEXT("C"), FHtnWorldValue::FromFloat(2.0)));
		static_cast<void>(State.Set(TEXT("speed"), FHtnWorldValue::FromFloat(1.0 / 3.0)));
		static_cast<void>(State.Set(TEXT("name"), FHtnWorldValue::FromString(TEXT("guard"))));

		TestEqual(TEXT("Text"), State.ToString(), FString(TEXT("WorldState(C: 2.0, a: -3, b: true, name: guard, speed: 0.33333333333333331)")));
	});

	It(TEXT("Count_TwoKeysWritten_IsTwo"), [this]()
	{
		FHtnNativeWorldState State(DomainWithKeys({TEXT("a"), TEXT("b"), TEXT("c")}));
		static_cast<void>(State.Set(TEXT("a"), FHtnWorldValue::FromInt(1)));
		static_cast<void>(State.Set(TEXT("b"), FHtnWorldValue::FromInt(1)));

		TestEqual(TEXT("Count"), State.Num(), 2);
	});
}

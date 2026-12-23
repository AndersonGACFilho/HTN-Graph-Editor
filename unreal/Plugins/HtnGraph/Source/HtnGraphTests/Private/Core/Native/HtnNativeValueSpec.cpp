#include "Core/Native/HtnNativeTestDomains.h"
#include "Misc/AutomationTest.h"

BEGIN_DEFINE_SPEC(FHtnNativeValueSpec, "HtnGraph.Core.NativeValue", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Writes Value into a native state and reads it back; Bool false with an error when that fails. */
FHtnWorldValue RoundTrip(const FHtnWorldValue& Value)
{
	using namespace UE::HtnGraph::Private::NativeTests;
	FHtnNativeDomainBuilder Builder(TEXT("D"));
	Builder.Key(TEXT("value"));
	FString Error;
	const TSharedPtr<const FHtnNativeDomain> Domain = BuildOrNull(Builder, Error);
	if (!Domain.IsValid())
	{
		AddError(Error);
		return FHtnWorldValue();
	}
	FHtnNativeWorldState State(Domain.ToSharedRef());
	static_cast<void>(State.Set(TEXT("value"), Value));
	FHtnWorldValue Read;
	State.TryGet(TEXT("value"), Read);
	return Read;
}

END_DEFINE_SPEC(FHtnNativeValueSpec)

void FHtnNativeValueSpec::Define()
{
	It(TEXT("Int_RoundTripsWithoutLoss"), [this]()
	{
		TestTrue(TEXT("Same Int"), RoundTrip(FHtnWorldValue::FromInt(MIN_int64)).StrictEquals(FHtnWorldValue::FromInt(MIN_int64)));
	});

	It(TEXT("Float_RoundTripsWithoutLoss"), [this]()
	{
		const double Value = 0.1 + 0.2;

		TestTrue(TEXT("Same bits"), RoundTrip(FHtnWorldValue::FromFloat(Value)).AsFloat() == Value);
	});

	It(TEXT("Bool_RoundTrips"), [this]()
	{
		TestTrue(TEXT("Same Bool"), RoundTrip(FHtnWorldValue::FromBool(true)).StrictEquals(FHtnWorldValue::FromBool(true)));
	});

	It(TEXT("String_RoundTrips"), [this]()
	{
		TestTrue(TEXT("Same String"), RoundTrip(FHtnWorldValue::FromString(TEXT("Guard Ñ"))).StrictEquals(FHtnWorldValue::FromString(TEXT("Guard Ñ"))));
	});

	It(TEXT("ToString_FloatWithoutFraction_MatchesCSharp"), [this]()
	{
		TestEqual(TEXT("Text"), FHtnWorldValue::FromFloat(2.0).ToString(), FString(TEXT("2.0")));
	});

	It(TEXT("Compare_BoolTrueAndIntOne_EqualIsFalse"), [this]()
	{
		const THtnResult<bool> Result = FHtnWorldValue::Compare(FHtnWorldValue::FromBool(true), EHtnConditionOperator::Equal, FHtnWorldValue::FromInt(1));

		TestTrue(TEXT("Not equal"), Result.HasValue() && !Result.GetValue());
	});

	It(TEXT("Compare_GreaterOnBool_ReturnsWorldValueError"), [this]()
	{
		const THtnResult<bool> Result = FHtnWorldValue::Compare(FHtnWorldValue::FromBool(true), EHtnConditionOperator::Greater, FHtnWorldValue::FromInt(1));

		TestEqual(TEXT("Error"), Result.HasError() ? Result.GetError().ToString() : FString(),
		          FString(TEXT("WorldValue: Operator '>' requires numeric values. Got Bool and Int.")));
	});

	It(TEXT("Apply_FloorDivideNegative_FloorsTowardNegativeInfinity"), [this]()
	{
		const THtnResult<FHtnWorldValue> Result = FHtnWorldValue::Apply(FHtnWorldValue::FromInt(-7), EHtnEffectOperator::FloorDivide, FHtnWorldValue::FromInt(2));

		TestTrue(TEXT("-4"), Result.HasValue() && Result.GetValue().StrictEquals(FHtnWorldValue::FromInt(-4)));
	});
}

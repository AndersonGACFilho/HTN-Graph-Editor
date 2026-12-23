#include "World/HtnWorldValue.h"

#include "Native/HtnNativeAccess.h"

#include <bit>
#include <string>

namespace UE::HtnGraph::Private::WorldValue
{
	const TCHAR* KindName(const EHtnWorldValueKind Kind)
	{
		switch (Kind)
		{
		case EHtnWorldValueKind::Bool:
			return TEXT("Bool");
		case EHtnWorldValueKind::Int:
			return TEXT("Int");
		case EHtnWorldValueKind::Float:
			return TEXT("Float");
		case EHtnWorldValueKind::String:
			return TEXT("String");
		}
		return TEXT("Undefined");
	}

	/** The value of a non-String core result; a String result is the operand of Set. */
	FHtnWorldValue FromScalar(const htn::Value& Value)
	{
		switch (Value.kind())
		{
		case htn::ValueKind::Bool:
			return FHtnWorldValue::FromBool(Value.as_bool());
		case htn::ValueKind::Int:
			return FHtnWorldValue::FromInt(Value.as_int());
		default:
			return FHtnWorldValue::FromFloat(Value.as_float());
		}
	}
} // namespace UE::HtnGraph::Private::WorldValue

FHtnWorldValue FHtnWorldValue::FromBool(const bool Value)
{
	FHtnWorldValue Result;
	Result.Kind = EHtnWorldValueKind::Bool;
	Result.Bits = Value ? 1 : 0;
	return Result;
}

FHtnWorldValue FHtnWorldValue::FromInt(const int64 Value)
{
	FHtnWorldValue Result;
	Result.Kind = EHtnWorldValueKind::Int;
	Result.Bits = Value;
	return Result;
}

FHtnWorldValue FHtnWorldValue::FromFloat(const double Value)
{
	FHtnWorldValue Result;
	Result.Kind = EHtnWorldValueKind::Float;
	Result.Bits = std::bit_cast<int64>(Value);
	return Result;
}

FHtnWorldValue FHtnWorldValue::FromString(FString Value)
{
	FHtnWorldValue Result;
	Result.Kind = EHtnWorldValueKind::String;
	Result.Text = MoveTemp(Value);
	return Result;
}

bool FHtnWorldValue::AsBool() const
{
	checkf(Kind == EHtnWorldValueKind::Bool, TEXT("Expected Bool but the value is %s."), UE::HtnGraph::Private::WorldValue::KindName(Kind));
	return Bits != 0;
}

int64 FHtnWorldValue::AsInt() const
{
	checkf(Kind == EHtnWorldValueKind::Int, TEXT("Expected Int but the value is %s."), UE::HtnGraph::Private::WorldValue::KindName(Kind));
	return Bits;
}

double FHtnWorldValue::AsFloat() const
{
	checkf(Kind == EHtnWorldValueKind::Float, TEXT("Expected Float but the value is %s."), UE::HtnGraph::Private::WorldValue::KindName(Kind));
	return std::bit_cast<double>(Bits);
}

const FString& FHtnWorldValue::AsString() const
{
	checkf(Kind == EHtnWorldValueKind::String, TEXT("Expected String but the value is %s."), UE::HtnGraph::Private::WorldValue::KindName(Kind));
	return Text;
}

THtnResult<bool> FHtnWorldValue::Compare(const FHtnWorldValue& Current, const EHtnConditionOperator Op, const FHtnWorldValue& Expected)
{
	using namespace UE::HtnGraph::Private;
	// The core compares Strings by interned id: equal text, equal id.
	const bool bSameText = Current.Kind == EHtnWorldValueKind::String && Expected.Kind == EHtnWorldValueKind::String && Current.Text.Equals(Expected.Text, ESearchCase::CaseSensitive);
	htn::ErrorInfo Error;
	bool bResult = false;
	if (htn::compare_values(ToNative(Current, 0), static_cast<htn::ConditionOp>(Op), ToNative(Expected, bSameText ? 0 : 1), bResult, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	return MakeValue(bResult);
}

THtnResult<FHtnWorldValue> FHtnWorldValue::Apply(const FHtnWorldValue& Current, const EHtnEffectOperator Op, const FHtnWorldValue& Operand)
{
	using namespace UE::HtnGraph::Private;
	htn::ErrorInfo Error;
	htn::Value Result;
	if (htn::apply_operator(ToNative(Current, 0), static_cast<htn::EffectOp>(Op), ToNative(Operand, 1), Result, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	return MakeValue(Result.kind() == htn::ValueKind::String ? Operand : WorldValue::FromScalar(Result));
}

bool FHtnWorldValue::StrictEquals(const FHtnWorldValue& Other) const
{
	if (Kind != Other.Kind)
	{
		return false;
	}
	if (Kind == EHtnWorldValueKind::String)
	{
		return Text.Equals(Other.Text, ESearchCase::CaseSensitive);
	}
	return UE::HtnGraph::Private::ToNative(*this).strict_equals(UE::HtnGraph::Private::ToNative(Other));
}

FString FHtnWorldValue::ToString() const
{
	std::string Result;
	switch (Kind)
	{
	case EHtnWorldValueKind::Bool:
		return Bits != 0 ? TEXT("true") : TEXT("false");
	case EHtnWorldValueKind::Int:
		htn::append_int(Result, Bits);
		break;
	case EHtnWorldValueKind::Float:
		htn::append_float(Result, std::bit_cast<double>(Bits));
		break;
	case EHtnWorldValueKind::String:
		return Text;
	}
	return UE::HtnGraph::Private::FromUtf8(Result);
}

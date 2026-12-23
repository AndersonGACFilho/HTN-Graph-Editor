#include "Native/HtnNativeAccess.h"

#include "Containers/StringConv.h"
#include "Native/HtnNativeErrors.h"
#include "Native/HtnNativeStatus.h"

namespace UE::HtnGraph::Private
{
	namespace
	{
		const TCHAR* StatusName(const htn::Status Status)
		{
			switch (Status)
			{
			case htn::Status::Ok:
				return TEXT("Ok");
			case htn::Status::NoPlan:
				return TEXT("NoPlan");
			case htn::Status::Argument:
				return TEXT("Argument");
			case htn::Status::Capacity:
				return TEXT("Capacity");
			case htn::Status::InvalidId:
				return TEXT("InvalidId");
			case htn::Status::DuplicateId:
				return TEXT("DuplicateId");
			case htn::Status::Type:
				return TEXT("Type");
			case htn::Status::MissingKey:
				return TEXT("MissingKey");
			case htn::Status::Overflow:
				return TEXT("Overflow");
			case htn::Status::Callback:
				return TEXT("Callback");
			case htn::Status::OutOfMemory:
				return TEXT("OutOfMemory");
			case htn::Status::Frozen:
				return TEXT("Frozen");
			case htn::Status::Unsupported:
				return TEXT("Unsupported");
			case htn::Status::Reentrant:
				return TEXT("Reentrant");
			case htn::Status::DivideByZero:
				return TEXT("DivideByZero");
			case htn::Status::InvalidOperation:
				return TEXT("InvalidOperation");
			case htn::Status::NotFound:
				return TEXT("NotFound");
			case htn::Status::Definition:
				return TEXT("Definition");
			case htn::Status::MethodOrdering:
				return TEXT("MethodOrdering");
			case htn::Status::UnknownTaskType:
				return TEXT("UnknownTaskType");
			}
			return TEXT("Undefined");
		}

		FString ElementText(const htn::ErrorInfo& Error, const htn::Domain& Domain)
		{
			switch (Error.element_kind)
			{
			case htn::ElementKind::Method:
				if (Domain.is_method(Error.element))
				{
					return TEXT("method '") + FromUtf8(Domain.method(Error.element).id) + TEXT("'");
				}
				break;
			case htn::ElementKind::Primitive:
				if (Domain.is_task(htn::TaskRef{htn::TaskKind::Primitive, Error.element}))
				{
					return TEXT("primitive '") + FromUtf8(Domain.primitive(Error.element).id) + TEXT("'");
				}
				break;
			case htn::ElementKind::Compound:
				if (Domain.is_task(htn::TaskRef{htn::TaskKind::Compound, Error.element}))
				{
					return TEXT("compound '") + FromUtf8(Domain.compound(Error.element).id) + TEXT("'");
				}
				break;
			default:
				break;
			}
			return TEXT("a native call");
		}

		// The C# core's text of a free-logic failure reported through its return value (the native core
		// leaves callback codes unworded); the same text as the Unity adapter's NativeErrors.
		FString CallbackText(const htn::ErrorInfo& Error, const htn::Domain* Domain)
		{
			const FString Code = FString::Printf(TEXT("%lld"), static_cast<long long>(Error.a));
			if (Domain != nullptr && Error.group_kind == htn::GroupKind::Constraint && Domain->constraints().contains(Error.group))
			{
				return FString::Printf(TEXT("Free-logic constraint '%s' failed with code %s."), *FromUtf8(Domain->constraints().at(Error.group).name()), *Code);
			}
			if (Domain != nullptr && Error.group_kind == htn::GroupKind::EffectSet && Domain->effect_sets().contains(Error.group))
			{
				return FString::Printf(TEXT("Free-logic effect set '%s' failed with code %s."), *FromUtf8(Domain->effect_sets().at(Error.group).name()), *Code);
			}
			return FString::Printf(TEXT("Free logic of %s failed with code %s."), Domain != nullptr ? *ElementText(Error, *Domain) : TEXT("a native call"), *Code);
		}

		// The text of a failure the native core leaves unworded, as the Unity adapter builds it.
		FString UnwordedText(const htn::ErrorInfo& Error, const htn::Domain* Domain)
		{
			switch (Error.code)
			{
			case htn::Status::Frozen:
				return FHtnNativeErrors::FrozenMessage;
			case htn::Status::Reentrant:
				return FHtnNativeErrors::ReentrantMessage;
			case htn::Status::Callback:
				return CallbackText(Error, Domain);
			case htn::Status::OutOfMemory:
				return TEXT("The native HTN core is out of memory.");
			case htn::Status::Unsupported:
				return TEXT("The native HTN core does not support this operation yet.");
			case htn::Status::UnknownTaskType:
				// The counterpart of the C# planner's UnknownTaskTypeException for a null root (#65 rule 4).
				return TEXT("Task '<none>' has unsupported type null; expected Primitive or Compound.");
			default:
				return FString::Printf(TEXT("Native HTN call failed with status %s."), StatusName(Error.code));
			}
		}
	} // namespace

	FHtnNativeDomainBuilder::FImpl& FNativeAccess::Impl(FHtnNativeDomainBuilder& Builder)
	{
		checkf(Builder.Impl.IsValid(), TEXT("The domain builder was moved from."));
		return *Builder.Impl;
	}

	FHtnNativeWorldState FNativeAccess::CopyState(const TSharedRef<const FHtnNativeDomain>& Domain, const htn::WorldState& Source)
	{
		std::unique_ptr<htn::WorldState> Target = std::make_unique<htn::WorldState>(Source.symbols());
		Target->assign(Source);
		return FHtnNativeWorldState(MakePimpl<FHtnNativeWorldState::FImpl>(Domain, std::move(Target)));
	}

	FHtnNativeUnsatisfiedCondition FNativeAccess::Unsatisfied(const htn::Unsatisfied& Entry, const htn::Domain& Domain, const htn::WorldState& State, const FHtnKeyTable& Keys)
	{
		const htn::Constraint& Constraint = Domain.constraints().at(Entry.constraint);
		FHtnNativeUnsatisfiedCondition Item;
		Item.Constraint = Entry.constraint;
		Item.Condition = Entry.condition;
		if (!Entry.is_opaque())
		{
			Item.Key = Keys.GetName(Constraint.conditions()[static_cast<std::size_t>(Entry.condition)].key);
		}
		if (Entry.has_actual)
		{
			Item.Actual = FromNative(Entry.actual, State);
		}
		std::string Text;
		htn::append_text(Text, Entry, Constraint, State);
		Item.Text = FromUtf8(Text);
		return Item;
	}

	TSharedRef<const FHtnNativeDomain> FNativeAccess::MakeDomain(std::unique_ptr<htn::Domain> Native, FHtnKeyTable Keys)
	{
		TPimplPtr<FHtnNativeDomain::FImpl> DomainImpl = MakePimpl<FHtnNativeDomain::FImpl>();
		DomainImpl->Native = std::move(Native);
		return TSharedRef<const FHtnNativeDomain>(new FHtnNativeDomain(MoveTemp(DomainImpl), MoveTemp(Keys)));
	}

	std::string ToUtf8(const FStringView Text)
	{
		const auto Converted = StringCast<UTF8CHAR>(Text.GetData(), Text.Len());
		return std::string(reinterpret_cast<const char*>(Converted.Get()), static_cast<std::size_t>(Converted.Length()));
	}

	std::string ToUtf8(const FName Name)
	{
		return ToUtf8(FStringView(Name.ToString()));
	}

	FString FromUtf8(const std::string_view Text)
	{
		const auto Converted = StringCast<TCHAR>(reinterpret_cast<const UTF8CHAR*>(Text.data()), static_cast<int32>(Text.size()));
		return FString::ConstructFromPtrSize(Converted.Get(), Converted.Length());
	}

	FName NameFromUtf8(const std::string_view Text)
	{
		return Text.empty() ? NAME_None : FName(*FromUtf8(Text));
	}

	htn::Value ToNative(const FHtnWorldValue& Value, const int32 StringId)
	{
		switch (Value.GetKind())
		{
		case EHtnWorldValueKind::Bool:
			return htn::Value::from_bool(Value.AsBool());
		case EHtnWorldValueKind::Int:
			return htn::Value::from_int(Value.AsInt());
		case EHtnWorldValueKind::Float:
			return htn::Value::from_float(Value.AsFloat());
		case EHtnWorldValueKind::String:
			return htn::Value::from_string(StringId);
		}
		checkf(false, TEXT("Undefined EHtnWorldValueKind %d."), static_cast<int32>(Value.GetKind()));
		return htn::Value();
	}

	FHtnWorldValue FromNative(const htn::Value& Value, const htn::WorldState& State)
	{
		switch (Value.kind())
		{
		case htn::ValueKind::Bool:
			return FHtnWorldValue::FromBool(Value.as_bool());
		case htn::ValueKind::Int:
			return FHtnWorldValue::FromInt(Value.as_int());
		case htn::ValueKind::Float:
			return FHtnWorldValue::FromFloat(Value.as_float());
		case htn::ValueKind::String:
			return FHtnWorldValue::FromString(FromUtf8(State.string_text(Value.as_string())));
		}
		return FHtnWorldValue();
	}

	FHtnWorldValue FromNativeLiteral(const htn::Value& Value, const htn::Symbols& Symbols)
	{
		if (Value.kind() == htn::ValueKind::String)
		{
			return FHtnWorldValue::FromString(FromUtf8(Symbols.strings.text(Value.as_string())));
		}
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

	FHtnError ToHtnError(const htn::ErrorInfo& Error, const htn::Domain* Domain, const FHtnKeyTable* Keys)
	{
		FHtnError Result = FHtnError::Make(FHtnNativeErrors::KindOf(static_cast<EHtnNativeStatus>(Error.code)), FromUtf8(Error.message));
		if (Result.Message.IsEmpty())
		{
			Result.Message = UnwordedText(Error, Domain);
		}
		if (Error.code == htn::Status::MissingKey && Error.key >= 0)
		{
			if (Keys != nullptr)
			{
				Result.Key = Keys->GetName(Error.key);
			}
			else if (Domain != nullptr && Domain->symbols().keys.contains(Error.key))
			{
				Result.Key = NameFromUtf8(Domain->symbols().keys.text(Error.key));
			}
		}
		return Result;
	}

	FHtnError ToBuildError(const htn::ErrorInfo& Error, const std::vector<std::string>& Problems)
	{
		if (Error.code != htn::Status::Definition)
		{
			return ToHtnError(Error, nullptr, nullptr);
		}
		TArray<FString> Texts;
		Texts.Reserve(static_cast<int32>(Problems.size()));
		for (const std::string& Problem : Problems)
		{
			Texts.Add(FromUtf8(Problem));
		}
		FHtnError Result = FHtnError::DomainDefinition(MoveTemp(Texts));
		if (!Error.message.empty())
		{
			Result.Message = FromUtf8(Error.message);
		}
		return Result;
	}
} // namespace UE::HtnGraph::Private

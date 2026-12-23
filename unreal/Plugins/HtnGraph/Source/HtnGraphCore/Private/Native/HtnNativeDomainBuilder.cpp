#include "Native/HtnNativeDomainBuilder.h"

#include "Native/HtnNativeAccess.h"
#include "Native/HtnNativeConditionListBuilder.h"
#include "Native/HtnNativeDomain.h"
#include "Native/HtnNativeEffectListBuilder.h"

namespace UE::HtnGraph::Private::DomainBuilder
{
	std::optional<std::string_view> OptionalId(const FName Id, std::string& Storage)
	{
		if (Id.IsNone())
		{
			return std::nullopt;
		}
		Storage = ToUtf8(Id);
		return std::string_view(Storage);
	}

	/** The origin of a TFunction: the caller's file and line. */
	struct FOrigin
	{
		explicit FOrigin(const UE::FSourceLocation& Location)
		    : File(Location.GetFileName()), Line(static_cast<int32_t>(Location.GetLine())) {}

		std::string File;
		int32_t Line;
	};
} // namespace UE::HtnGraph::Private::DomainBuilder

FHtnNativeDomainBuilder::FHtnNativeDomainBuilder(const FString& Name, const FName Id)
{
	using namespace UE::HtnGraph::Private;
	std::string IdText;
	const std::optional<std::string_view> IdView = DomainBuilder::OptionalId(Id, IdText);
	Impl = MakePimpl<FImpl>(ToUtf8(FStringView(Name)), IdView);
}

FHtnNativeDomainBuilder::FHtnNativeDomainBuilder(FHtnNativeDomainBuilder&& Other) = default;
FHtnNativeDomainBuilder& FHtnNativeDomainBuilder::operator=(FHtnNativeDomainBuilder&& Other) = default;
FHtnNativeDomainBuilder::~FHtnNativeDomainBuilder() = default;

int32 FHtnNativeDomainBuilder::Key(const FName Name)
{
	using namespace UE::HtnGraph::Private;
	checkf(!Name.IsNone(), TEXT("A world state key must not be NAME_None (D-U4-2)."));
	FImpl& State = FNativeAccess::Impl(*this);
	const int32 Known = State.Keys.Find(Name);
	if (Known != INDEX_NONE)
	{
		State.Keys.NoteSpelling(Name);
		return Known;
	}
	if (State.Builder.failed())
	{
		return INDEX_NONE;
	}
	const htn::KeyId Id = State.Builder.key(ToUtf8(Name));
	if (State.Builder.failed())
	{
		return INDEX_NONE;
	}
	State.Keys.Add(Name, Id);
	return Id;
}

FHtnNativeDomainBuilder& FHtnNativeDomainBuilder::AddConstraint(const FString& Name, const TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define)
{
	using namespace UE::HtnGraph::Private;
	FImpl& State = FNativeAccess::Impl(*this);
	htn::DomainRecorder& Recorder = State.Builder.recorder();
	if (State.Builder.failed() || !State.Builder.keep(Recorder.ensure_not_built()))
	{
		return *this;
	}
	htn::ConditionListBuilder Conditions(Recorder.symbols());
	FHtnNativeConditionListBuilder Adapter = FNativeAccess::MakeConditions(Conditions, *this);
	Define(Adapter);
	int32_t Object = -1;
	htn::ConstraintId Ignored = -1;
	if (State.Builder.keep(Recorder.new_constraint(ToUtf8(FStringView(Name)), Conditions, Object)))
	{
		State.Builder.keep(Recorder.register_constraint(Object, Ignored));
	}
	return *this;
}

FHtnNativeDomainBuilder& FHtnNativeDomainBuilder::AddCustomConstraint(const FString& Name, FHtnNativeConstraintFunction Check, const UE::FSourceLocation Location)
{
	using namespace UE::HtnGraph::Private;
	FImpl& State = FNativeAccess::Impl(*this);
	if (State.Builder.failed())
	{
		return *this;
	}
	const DomainBuilder::FOrigin Origin(Location);
	htn::ConstraintId Ignored = -1;
	State.Builder.keep(State.Builder.recorder().add_opaque_constraint(ToUtf8(FStringView(Name)), MakeConstraintLogic(MoveTemp(Check)),
	                                                                  htn::FreeLogicKind::Lambda, Origin.File, Origin.Line, Ignored));
	return *this;
}

FHtnNativeDomainBuilder& FHtnNativeDomainBuilder::AddEffectSet(const FString& Name, const EHtnEffectType Type, const TFunctionRef<void(FHtnNativeEffectListBuilder&)> Define)
{
	using namespace UE::HtnGraph::Private;
	FImpl& State = FNativeAccess::Impl(*this);
	htn::DomainRecorder& Recorder = State.Builder.recorder();
	if (State.Builder.failed() || !State.Builder.keep(Recorder.ensure_not_built()))
	{
		return *this;
	}
	htn::EffectListBuilder Effects(Recorder.symbols());
	FHtnNativeEffectListBuilder Adapter = FNativeAccess::MakeEffects(Effects, *this);
	Define(Adapter);
	int32_t Object = -1;
	htn::EffectSetId Ignored = -1;
	if (State.Builder.keep(Recorder.new_effect_set(ToUtf8(FStringView(Name)), static_cast<int32_t>(Type), Effects, Object)))
	{
		State.Builder.keep(Recorder.register_effect_set(Object, Ignored));
	}
	return *this;
}

FHtnNativeDomainBuilder& FHtnNativeDomainBuilder::AddCustomEffectSet(const FString& Name, const EHtnEffectType Type, FHtnNativeEffectFunction Apply, const UE::FSourceLocation Location)
{
	using namespace UE::HtnGraph::Private;
	FImpl& State = FNativeAccess::Impl(*this);
	if (State.Builder.failed())
	{
		return *this;
	}
	const DomainBuilder::FOrigin Origin(Location);
	htn::EffectSetId Ignored = -1;
	State.Builder.keep(State.Builder.recorder().add_opaque_effect_set(ToUtf8(FStringView(Name)), static_cast<int32_t>(Type),
	                                                                  MakeEffectLogic(MoveTemp(Apply)), htn::FreeLogicKind::Lambda, Origin.File, Origin.Line, Ignored));
	return *this;
}

FHtnNativeCompoundBuilder FHtnNativeDomainBuilder::Compound(const FString& Name, const FName Id)
{
	using namespace UE::HtnGraph::Private;
	std::string IdText;
	const htn::CompoundBuilder Declared = FNativeAccess::Impl(*this).Builder.compound(ToUtf8(FStringView(Name)), DomainBuilder::OptionalId(Id, IdText));
	return FHtnNativeCompoundBuilder(*this, Declared.index());
}

FHtnNativeDomainBuilder& FHtnNativeDomainBuilder::Include(const TSharedRef<const FHtnNativeDomain>& Other)
{
	using namespace UE::HtnGraph::Private;
	FNativeAccess::Impl(*this).Builder.include(FNativeAccess::Native(*Other));
	return *this;
}

THtnResult<TSharedRef<const FHtnNativeDomain>> FHtnNativeDomainBuilder::Build()
{
	using namespace UE::HtnGraph::Private;
	FImpl& State = FNativeAccess::Impl(*this);
	std::unique_ptr<htn::Domain> Native;
	if (State.Builder.build(Native) != htn::Status::Ok)
	{
		return MakeError(ToBuildError(State.Builder.error(), State.Builder.problems()));
	}
	return MakeValue(FNativeAccess::MakeDomain(std::move(Native), State.Keys));
}

FHtnNativeCompoundBuilder& FHtnNativeCompoundBuilder::Behavior()
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().set_behavior(Index));
	}
	return *this;
}

FHtnNativeMethodBuilder FHtnNativeCompoundBuilder::Method(const FString& Name, const FName Id)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	int32_t Declared = -1;
	if (!State.Builder.failed())
	{
		std::string IdText;
		State.Builder.keep(State.Builder.recorder().declare_method(Index, ToUtf8(FStringView(Name)), DomainBuilder::OptionalId(Id, IdText), Declared));
	}
	return FHtnNativeMethodBuilder(*Owner, Index, Declared);
}

FHtnNativeDomainBuilder& FHtnNativeCompoundBuilder::End()
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().ensure_not_built());
	}
	return *Owner;
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::Condition(const FString& ConstraintName)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().method_condition_named(Index, ToUtf8(FStringView(ConstraintName))));
	}
	return *this;
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::Condition(const FString& Name, const TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define)
{
	return AddConstraint(Name, Define, false);
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::Invariant(const FString& ConstraintName)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().method_invariant_named(Index, ToUtf8(FStringView(ConstraintName))));
	}
	return *this;
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::Invariant(const FString& Name, const TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define)
{
	return AddConstraint(Name, Define, true);
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::AddConstraint(const FString& Name, const TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define, const bool bInvariant)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	htn::DomainRecorder& Recorder = State.Builder.recorder();
	if (State.Builder.failed() || !State.Builder.keep(Recorder.ensure_not_built()))
	{
		return *this;
	}
	htn::ConditionListBuilder Conditions(Recorder.symbols());
	FHtnNativeConditionListBuilder Adapter = FNativeAccess::MakeConditions(Conditions, *Owner);
	Define(Adapter);
	int32_t Object = -1;
	htn::ConstraintId Ignored = -1;
	if (State.Builder.keep(Recorder.new_constraint(ToUtf8(FStringView(Name)), Conditions, Object)) && State.Builder.keep(Recorder.register_constraint(Object, Ignored)))
	{
		State.Builder.keep(bInvariant ? Recorder.method_invariant(Index, Object) : Recorder.method_condition(Index, Object));
	}
	return *this;
}

FHtnNativePrimitiveBuilder FHtnNativeMethodBuilder::Action(const FString& Name, const FName Id)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	int32_t Declared = -1;
	if (!State.Builder.failed())
	{
		std::string IdText;
		State.Builder.keep(State.Builder.recorder().declare_action(Index, ToUtf8(FStringView(Name)), DomainBuilder::OptionalId(Id, IdText), Declared));
	}
	return FHtnNativePrimitiveBuilder(*Owner, Compound, Index, Declared);
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::UsePrimitive(const FString& NameOrId)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().use_primitive(Index, ToUtf8(FStringView(NameOrId))));
	}
	return *this;
}

FHtnNativeMethodBuilder& FHtnNativeMethodBuilder::Call(const FString& CompoundNameOrId)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().call(Index, ToUtf8(FStringView(CompoundNameOrId))));
	}
	return *this;
}

FHtnNativeCompoundBuilder FHtnNativeMethodBuilder::End()
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().ensure_not_built());
	}
	return FHtnNativeCompoundBuilder(*Owner, Compound);
}

FHtnNativePrimitiveBuilder& FHtnNativePrimitiveBuilder::Do(const FName ActionId)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().bind_action(Index, ActionId.IsNone() ? std::string() : ToUtf8(ActionId)));
	}
	return *this;
}

FHtnNativePrimitiveBuilder& FHtnNativePrimitiveBuilder::Condition(const FString& ConstraintName)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().primitive_condition_named(Index, ToUtf8(FStringView(ConstraintName))));
	}
	return *this;
}

FHtnNativePrimitiveBuilder& FHtnNativePrimitiveBuilder::Condition(const FString& Name, const TFunctionRef<void(FHtnNativeConditionListBuilder&)> Define)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	htn::DomainRecorder& Recorder = State.Builder.recorder();
	if (State.Builder.failed() || !State.Builder.keep(Recorder.ensure_not_built()))
	{
		return *this;
	}
	htn::ConditionListBuilder Conditions(Recorder.symbols());
	FHtnNativeConditionListBuilder Adapter = FNativeAccess::MakeConditions(Conditions, *Owner);
	Define(Adapter);
	int32_t Object = -1;
	htn::ConstraintId Ignored = -1;
	if (State.Builder.keep(Recorder.new_constraint(ToUtf8(FStringView(Name)), Conditions, Object)) && State.Builder.keep(Recorder.register_constraint(Object, Ignored)))
	{
		State.Builder.keep(Recorder.primitive_condition(Index, Object));
	}
	return *this;
}

FHtnNativePrimitiveBuilder& FHtnNativePrimitiveBuilder::Effect(const FString& EffectSetName)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().primitive_effect_named(Index, ToUtf8(FStringView(EffectSetName))));
	}
	return *this;
}

FHtnNativePrimitiveBuilder& FHtnNativePrimitiveBuilder::Effect(const FString& Name, const EHtnEffectType Type, const TFunctionRef<void(FHtnNativeEffectListBuilder&)> Define)
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	htn::DomainRecorder& Recorder = State.Builder.recorder();
	if (State.Builder.failed() || !State.Builder.keep(Recorder.ensure_not_built()))
	{
		return *this;
	}
	htn::EffectListBuilder Effects(Recorder.symbols());
	FHtnNativeEffectListBuilder Adapter = FNativeAccess::MakeEffects(Effects, *Owner);
	Define(Adapter);
	int32_t Object = -1;
	htn::EffectSetId Ignored = -1;
	if (State.Builder.keep(Recorder.new_effect_set(ToUtf8(FStringView(Name)), static_cast<int32_t>(Type), Effects, Object)) && State.Builder.keep(Recorder.register_effect_set(Object, Ignored)))
	{
		State.Builder.keep(Recorder.primitive_effect(Index, Object));
	}
	return *this;
}

FHtnNativeMethodBuilder FHtnNativePrimitiveBuilder::End()
{
	using namespace UE::HtnGraph::Private;
	auto& State = FNativeAccess::Impl(*Owner);
	if (!State.Builder.failed())
	{
		State.Builder.keep(State.Builder.recorder().ensure_not_built());
	}
	return FHtnNativeMethodBuilder(*Owner, Compound, Method);
}

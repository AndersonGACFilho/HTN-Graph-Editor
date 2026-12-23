#include "Native/HtnNativeDomain.h"

#include "Domain/HtnValidationCodes.h"
#include "Native/HtnNativeAccess.h"

#include <string>
#include <utility>
#include <vector>

namespace UE::HtnGraph::Private::Domain
{
	FString OriginText(const htn::FreeLogicOrigin& Logic)
	{
		std::string Text;
		Logic.append_text(Text);
		return FromUtf8(Text);
	}

	FHtnNativeConstraint ConstraintInfo(const htn::Domain& Native, const FHtnKeyTable& Keys, const int32 Id)
	{
		const htn::Constraint& Constraint = Native.constraints().at(Id);
		FHtnNativeConstraint Info;
		Info.Id = Id;
		Info.Name = FromUtf8(Constraint.name());
		Info.bIsOpaque = Constraint.is_opaque();
		if (Info.bIsOpaque)
		{
			Info.Origin = OriginText(Constraint.origin());
		}
		for (const htn::Condition& Condition : Constraint.conditions())
		{
			FHtnNativeCondition& Item = Info.Conditions.AddDefaulted_GetRef();
			Item.Key = Keys.GetName(Condition.key);
			Item.Operator = static_cast<EHtnConditionOperator>(Condition.op);
			Item.Expected = FromNativeLiteral(Condition.expected, Native.symbols());
			std::string Text;
			htn::append_text(Text, Condition, Native.symbols());
			Item.Text = FromUtf8(Text);
		}
		return Info;
	}

	FHtnNativeEffectSet EffectSetInfo(const htn::Domain& Native, const FHtnKeyTable& Keys, const int32 Id)
	{
		const htn::EffectSet& EffectSet = Native.effect_sets().at(Id);
		FHtnNativeEffectSet Info;
		Info.Id = Id;
		Info.Name = FromUtf8(EffectSet.name());
		Info.Type = static_cast<EHtnEffectType>(EffectSet.type());
		Info.bIsOpaque = EffectSet.is_opaque();
		if (Info.bIsOpaque)
		{
			Info.Origin = OriginText(EffectSet.origin());
		}
		for (const htn::Effect& Effect : EffectSet.effects())
		{
			FHtnNativeEffect& Item = Info.Effects.AddDefaulted_GetRef();
			Item.Key = Keys.GetName(Effect.key);
			Item.Operator = static_cast<EHtnEffectOperator>(Effect.op);
			Item.Value = FromNativeLiteral(Effect.operand, Native.symbols());
			if (Effect.has_default)
			{
				Item.Default = FromNativeLiteral(Effect.default_value, Native.symbols());
			}
			std::string Text;
			htn::append_text(Text, Effect, Native.symbols());
			Item.Text = FromUtf8(Text);
		}
		return Info;
	}

	TArray<int32> Indices(const std::vector<int32_t>& Values)
	{
		TArray<int32> Result;
		Result.Reserve(static_cast<int32>(Values.size()));
		for (const int32_t Value : Values)
		{
			Result.Add(Value);
		}
		return Result;
	}

	FHtnNativeValidationIssue IssueInfo(const htn::ValidationIssue& Issue)
	{
		FHtnNativeValidationIssue Info;
		Info.Severity = static_cast<EHtnValidationSeverity>(Issue.severity);
		Info.Code = FromUtf8(Issue.code);
		Info.ElementKind = static_cast<EHtnValidationElementKind>(Issue.element_kind);
		Info.ElementId = FromUtf8(Issue.element_id);
		Info.Message = FromUtf8(Issue.message);
		Info.Text = FromUtf8(Issue.to_string());
		return Info;
	}
} // namespace UE::HtnGraph::Private::Domain

FHtnNativeDomain::FHtnNativeDomain(TPimplPtr<FImpl> InImpl, FHtnKeyTable InKeys)
    : Impl(MoveTemp(InImpl)), Keys(MoveTemp(InKeys))
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Native = *Impl->Native;
	Id = NameFromUtf8(Native.id());
	Name = FromUtf8(Native.name());

	// Keys interned through the builder keep their FName; included domains bring the others.
	const htn::StringPool& KeyNames = Native.symbols().keys;
	for (int32 Key = 0; Key < KeyNames.size(); ++Key)
	{
		if (Keys.GetName(Key).IsNone() && !KeyNames.text(Key).empty())
		{
			Keys.Add(NameFromUtf8(KeyNames.text(Key)), Key);
		}
	}

	for (int32 Constraint = 0; Constraint < Native.constraints().size(); ++Constraint)
	{
		Constraints.Add(Domain::ConstraintInfo(Native, Keys, Constraint));
	}
	for (int32 EffectSet = 0; EffectSet < Native.effect_sets().size(); ++EffectSet)
	{
		EffectSets.Add(Domain::EffectSetInfo(Native, Keys, EffectSet));
	}

	const int32 CompoundCount = static_cast<int32>(Native.compounds().size());
	for (int32 Index = 0; Index < CompoundCount; ++Index)
	{
		const htn::CompoundTask& Task = Native.compound(Index);
		FHtnNativeCompound& Info = Compounds.AddDefaulted_GetRef();
		Info.Index = Index;
		Info.Id = NameFromUtf8(Task.id);
		Info.Name = FromUtf8(Task.name);
		Info.bIsBehavior = Task.is_behavior;
		Info.Methods = Domain::Indices(Task.methods);
		CompoundsById.Add(Info.Id, Index);
	}

	const int32 MethodCount = static_cast<int32>(Native.methods().size());
	for (int32 Index = 0; Index < MethodCount; ++Index)
	{
		const htn::Method& Task = Native.method(Index);
		FHtnNativeMethod& Info = Methods.AddDefaulted_GetRef();
		Info.Index = Index;
		Info.Id = NameFromUtf8(Task.id);
		Info.Name = FromUtf8(Task.name);
		Info.Compound = Task.compound;
		Info.Preconditions = Domain::Indices(Task.preconditions);
		Info.Invariants = Domain::Indices(Task.invariants);
		for (const htn::TaskRef Subtask : Task.subtasks)
		{
			Info.Subtasks.Add({static_cast<EHtnTaskKind>(Subtask.kind), Subtask.index});
		}
		MethodsById.Add(Info.Id, Index);
	}

	const int32 PrimitiveCount = static_cast<int32>(Native.primitives().size());
	for (int32 Index = 0; Index < PrimitiveCount; ++Index)
	{
		const htn::PrimitiveTask& Task = Native.primitive(Index);
		FHtnNativePrimitive& Info = Primitives.AddDefaulted_GetRef();
		Info.Index = Index;
		Info.Id = NameFromUtf8(Task.id);
		Info.Name = FromUtf8(Task.name);
		Info.ActionId = Task.has_action ? NameFromUtf8(Task.action_id) : NAME_None;
		Info.Preconditions = Domain::Indices(Task.preconditions);
		Info.EffectSets = Domain::Indices(Task.effect_sets);
		PrimitivesById.Add(Info.Id, Index);
	}
}

FHtnNativeDomain::~FHtnNativeDomain() = default;

int32 FHtnNativeDomain::FindConstraint(const FString& ConstraintName) const
{
	return Impl->Native->constraints().find(UE::HtnGraph::Private::ToUtf8(FStringView(ConstraintName)));
}

THtnResult<int32> FHtnNativeDomain::GetConstraint(const FString& ConstraintName) const
{
	using namespace UE::HtnGraph::Private;
	htn::ConstraintId Found = -1;
	htn::ErrorInfo Error;
	if (Impl->Native->constraints().get(ToUtf8(FStringView(ConstraintName)), Found, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, Impl->Native.get(), &Keys));
	}
	return MakeValue(Found);
}

int32 FHtnNativeDomain::FindEffectSet(const FString& EffectSetName) const
{
	return Impl->Native->effect_sets().find(UE::HtnGraph::Private::ToUtf8(FStringView(EffectSetName)));
}

THtnResult<int32> FHtnNativeDomain::GetEffectSet(const FString& EffectSetName) const
{
	using namespace UE::HtnGraph::Private;
	htn::EffectSetId Found = -1;
	htn::ErrorInfo Error;
	if (Impl->Native->effect_sets().get(ToUtf8(FStringView(EffectSetName)), Found, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, Impl->Native.get(), &Keys));
	}
	return MakeValue(Found);
}

int32 FHtnNativeDomain::FindCompound(const FName TaskId) const
{
	const int32* Index = CompoundsById.Find(TaskId);
	return Index != nullptr ? *Index : INDEX_NONE;
}

int32 FHtnNativeDomain::FindPrimitive(const FName TaskId) const
{
	const int32* Index = PrimitivesById.Find(TaskId);
	return Index != nullptr ? *Index : INDEX_NONE;
}

int32 FHtnNativeDomain::FindMethod(const FName MethodId) const
{
	const int32* Index = MethodsById.Find(MethodId);
	return Index != nullptr ? *Index : INDEX_NONE;
}

FHtnNativeValidationReport FHtnNativeDomain::Validate() const
{
	return ValidateWith(nullptr);
}

FHtnNativeValidationReport FHtnNativeDomain::Validate(const TConstArrayView<FName> RegisteredActionIds) const
{
	return ValidateWith(&RegisteredActionIds);
}

FHtnNativeValidationReport FHtnNativeDomain::ValidateWith(const TConstArrayView<FName>* RegisteredActionIds) const
{
	using namespace UE::HtnGraph::Private;
	const htn::Domain& Native = *Impl->Native;
	htn::ActionIdSet Catalog;
	if (RegisteredActionIds != nullptr)
	{
		for (const FName ActionId : *RegisteredActionIds)
		{
			Catalog.add(ToUtf8(ActionId));
		}
	}
	const htn::DomainValidator Validator(RegisteredActionIds != nullptr ? &Catalog : nullptr);
	std::vector<htn::ValidationIssue> Issues = Validator.validate(Native).issues();

	// Unreal-only rule: FName keys compare case-insensitively, so spellings that differ only by case
	// are one key here and two keys in the other engines (D-U4-1).
	for (const TPair<FName, FName>& Collision : Keys.GetCaseCollisions())
	{
		const FString Message = FString::Printf(TEXT("Keys '%s' and '%s' differ only by case and are the same key in Unreal."),
		                                        *Collision.Key.ToString(), *Collision.Value.ToString());
		htn::ValidationIssue Issue;
		htn::ErrorInfo Error;
		if (htn::ValidationIssue::make(htn::Severity::Warning, ToUtf8(FStringView(FHtnValidationCodes::KeyCaseCollision)),
		                               htn::ValidationElementKind::Domain, Native.id(), ToUtf8(FStringView(Message)), Issue, Error) == htn::Status::Ok)
		{
			Issues.push_back(std::move(Issue));
		}
	}

	const htn::ValidationReport Report(std::move(Issues));
	FHtnNativeValidationReport Result;
	for (const htn::ValidationIssue& Issue : Report.issues())
	{
		Result.Issues.Add(Domain::IssueInfo(Issue));
	}
	Result.Text = FromUtf8(Report.to_string());
	return Result;
}

FString FHtnNativeDomain::ToString() const
{
	return UE::HtnGraph::Private::FromUtf8(Impl->Native->to_string());
}

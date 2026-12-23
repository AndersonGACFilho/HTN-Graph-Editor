#include "Native/HtnNativeErrors.h"

#include "Conditions/HtnConditionOperator.h"
#include "Domain/HtnTaskKind.h"
#include "Domain/HtnValidationElementKind.h"
#include "Domain/HtnValidationSeverity.h"
#include "Effects/HtnEffectOperator.h"
#include "Effects/HtnEffectType.h"
#include "Native/HtnNativeCore.h"
#include "World/HtnWorldValueKind.h"

namespace UE::HtnGraph::Private::NativeErrors
{
	template <typename AdapterType, typename CoreType>
	constexpr bool SameValue(const AdapterType Adapter, const CoreType Core)
	{
		return static_cast<int32>(Adapter) == static_cast<int32>(Core);
	}

	static_assert(SameValue(EHtnNativeStatus::Ok, htn::Status::Ok) && SameValue(EHtnNativeStatus::NoPlan, htn::Status::NoPlan) && SameValue(EHtnNativeStatus::Argument, htn::Status::Argument) && SameValue(EHtnNativeStatus::Capacity, htn::Status::Capacity) && SameValue(EHtnNativeStatus::InvalidId, htn::Status::InvalidId) && SameValue(EHtnNativeStatus::DuplicateId, htn::Status::DuplicateId) && SameValue(EHtnNativeStatus::Type, htn::Status::Type) && SameValue(EHtnNativeStatus::MissingKey, htn::Status::MissingKey) && SameValue(EHtnNativeStatus::Overflow, htn::Status::Overflow) && SameValue(EHtnNativeStatus::Callback, htn::Status::Callback) && SameValue(EHtnNativeStatus::OutOfMemory, htn::Status::OutOfMemory) && SameValue(EHtnNativeStatus::Frozen, htn::Status::Frozen) && SameValue(EHtnNativeStatus::Unsupported, htn::Status::Unsupported) && SameValue(EHtnNativeStatus::Reentrant, htn::Status::Reentrant) && SameValue(EHtnNativeStatus::DivideByZero, htn::Status::DivideByZero) && SameValue(EHtnNativeStatus::InvalidOperation, htn::Status::InvalidOperation) && SameValue(EHtnNativeStatus::NotFound, htn::Status::NotFound) && SameValue(EHtnNativeStatus::Definition, htn::Status::Definition) && SameValue(EHtnNativeStatus::MethodOrdering, htn::Status::MethodOrdering) && SameValue(EHtnNativeStatus::UnknownTaskType, htn::Status::UnknownTaskType),
	              "EHtnNativeStatus must equal htn::Status");
	static_assert(SameValue(EHtnWorldValueKind::Bool, htn::ValueKind::Bool) && SameValue(EHtnWorldValueKind::Int, htn::ValueKind::Int) && SameValue(EHtnWorldValueKind::Float, htn::ValueKind::Float) && SameValue(EHtnWorldValueKind::String, htn::ValueKind::String),
	              "EHtnWorldValueKind must equal htn::ValueKind");
	static_assert(SameValue(EHtnConditionOperator::Equal, htn::ConditionOp::Equal) && SameValue(EHtnConditionOperator::NotEqual, htn::ConditionOp::NotEqual) && SameValue(EHtnConditionOperator::Greater, htn::ConditionOp::Greater) && SameValue(EHtnConditionOperator::Less, htn::ConditionOp::Less) && SameValue(EHtnConditionOperator::GreaterOrEqual, htn::ConditionOp::GreaterOrEqual) && SameValue(EHtnConditionOperator::LessOrEqual, htn::ConditionOp::LessOrEqual),
	              "EHtnConditionOperator must equal htn::ConditionOp");
	static_assert(SameValue(EHtnEffectOperator::Set, htn::EffectOp::Set) && SameValue(EHtnEffectOperator::Add, htn::EffectOp::Add) && SameValue(EHtnEffectOperator::Subtract, htn::EffectOp::Subtract) && SameValue(EHtnEffectOperator::Multiply, htn::EffectOp::Multiply) && SameValue(EHtnEffectOperator::Divide, htn::EffectOp::Divide) && SameValue(EHtnEffectOperator::Modulo, htn::EffectOp::Modulo) && SameValue(EHtnEffectOperator::Power, htn::EffectOp::Power) && SameValue(EHtnEffectOperator::FloorDivide, htn::EffectOp::FloorDivide) && SameValue(EHtnEffectOperator::Not, htn::EffectOp::Not),
	              "EHtnEffectOperator must equal htn::EffectOp");
	static_assert(SameValue(EHtnEffectType::PlanOnly, htn::EffectType::PlanOnly) && SameValue(EHtnEffectType::PlanAndExecute, htn::EffectType::PlanAndExecute),
	              "EHtnEffectType must equal htn::EffectType");
	static_assert(SameValue(EHtnTaskKind::Primitive, htn::TaskKind::Primitive) && SameValue(EHtnTaskKind::Compound, htn::TaskKind::Compound),
	              "EHtnTaskKind must equal htn::TaskKind");
	static_assert(SameValue(EHtnValidationSeverity::Error, htn::Severity::Error) && SameValue(EHtnValidationSeverity::Warning, htn::Severity::Warning) && SameValue(EHtnValidationSeverity::Info, htn::Severity::Info),
	              "EHtnValidationSeverity must equal htn::Severity");
	static_assert(SameValue(EHtnValidationElementKind::Domain, htn::ValidationElementKind::Domain) && SameValue(EHtnValidationElementKind::Compound, htn::ValidationElementKind::Compound) && SameValue(EHtnValidationElementKind::Method, htn::ValidationElementKind::Method) && SameValue(EHtnValidationElementKind::Primitive, htn::ValidationElementKind::Primitive) && SameValue(EHtnValidationElementKind::Constraint, htn::ValidationElementKind::Constraint) && SameValue(EHtnValidationElementKind::EffectSet, htn::ValidationElementKind::EffectSet),
	              "EHtnValidationElementKind must equal htn::ValidationElementKind");
} // namespace UE::HtnGraph::Private::NativeErrors

EHtnErrorKind FHtnNativeErrors::KindOf(const EHtnNativeStatus Status)
{
	switch (Status)
	{
	case EHtnNativeStatus::Argument:
	case EHtnNativeStatus::Capacity:
		return EHtnErrorKind::InvalidArgument;
	case EHtnNativeStatus::InvalidId:
		return EHtnErrorKind::InvalidId;
	case EHtnNativeStatus::DuplicateId:
		return EHtnErrorKind::DuplicateId;
	case EHtnNativeStatus::Type:
		return EHtnErrorKind::WorldValue;
	case EHtnNativeStatus::MissingKey:
		return EHtnErrorKind::MissingWorldKey;
	case EHtnNativeStatus::Overflow:
		return EHtnErrorKind::Overflow;
	case EHtnNativeStatus::Callback:
		return EHtnErrorKind::Callback;
	case EHtnNativeStatus::OutOfMemory:
		return EHtnErrorKind::OutOfMemory;
	case EHtnNativeStatus::Frozen:
	case EHtnNativeStatus::Reentrant:
	case EHtnNativeStatus::InvalidOperation:
		return EHtnErrorKind::InvalidOperation;
	case EHtnNativeStatus::Unsupported:
		return EHtnErrorKind::Unsupported;
	case EHtnNativeStatus::DivideByZero:
		return EHtnErrorKind::DivideByZero;
	case EHtnNativeStatus::NotFound:
		return EHtnErrorKind::NotFound;
	case EHtnNativeStatus::Definition:
		return EHtnErrorKind::DomainDefinition;
	case EHtnNativeStatus::MethodOrdering:
		return EHtnErrorKind::MethodOrdering;
	case EHtnNativeStatus::UnknownTaskType:
		return EHtnErrorKind::UnknownTaskType;
	case EHtnNativeStatus::Ok:
	case EHtnNativeStatus::NoPlan:
		break;
	}
	checkf(false, TEXT("Native status %d is not a failure."), static_cast<int32>(Status));
	return EHtnErrorKind::InvalidOperation;
}

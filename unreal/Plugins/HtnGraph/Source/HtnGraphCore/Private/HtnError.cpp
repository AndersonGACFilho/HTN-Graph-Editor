#include "HtnError.h"

const TCHAR* LexToString(const EHtnErrorKind Kind)
{
	switch (Kind)
	{
	case EHtnErrorKind::WorldValue:
		return TEXT("WorldValue");
	case EHtnErrorKind::MissingWorldKey:
		return TEXT("MissingWorldKey");
	case EHtnErrorKind::DivideByZero:
		return TEXT("DivideByZero");
	case EHtnErrorKind::DomainDefinition:
		return TEXT("DomainDefinition");
	case EHtnErrorKind::UnknownTaskType:
		return TEXT("UnknownTaskType");
	case EHtnErrorKind::MethodOrdering:
		return TEXT("MethodOrdering");
	case EHtnErrorKind::Overflow:
		return TEXT("Overflow");
	case EHtnErrorKind::InvalidArgument:
		return TEXT("InvalidArgument");
	case EHtnErrorKind::InvalidOperation:
		return TEXT("InvalidOperation");
	case EHtnErrorKind::NotFound:
		return TEXT("NotFound");
	case EHtnErrorKind::Unsupported:
		return TEXT("Unsupported");
	case EHtnErrorKind::OutOfMemory:
		return TEXT("OutOfMemory");
	case EHtnErrorKind::Callback:
		return TEXT("Callback");
	case EHtnErrorKind::InvalidId:
		return TEXT("InvalidId");
	case EHtnErrorKind::DuplicateId:
		return TEXT("DuplicateId");
	}
	checkf(false, TEXT("Undefined EHtnErrorKind %d."), static_cast<int32>(Kind));
	return TEXT("");
}

FHtnError FHtnError::Make(const EHtnErrorKind InKind, FString InMessage)
{
	FHtnError Error;
	Error.Kind = InKind;
	Error.Message = MoveTemp(InMessage);
	return Error;
}

FHtnError FHtnError::DomainDefinition(TArray<FString> InProblems)
{
	FHtnError Error;
	Error.Kind = EHtnErrorKind::DomainDefinition;
	Error.Message = TEXT("Domain definition is invalid:");
	for (const FString& Problem : InProblems)
	{
		Error.Message += TEXT("\n- ") + Problem;
	}
	Error.Problems = MoveTemp(InProblems);
	return Error;
}

FHtnError FHtnError::WithPrefix(const FString& Prefix) &&
{
	Message = Prefix + Message;
	return MoveTemp(*this);
}

FString FHtnError::ToString() const
{
	return FString::Printf(TEXT("%s: %s"), LexToString(Kind), *Message);
}

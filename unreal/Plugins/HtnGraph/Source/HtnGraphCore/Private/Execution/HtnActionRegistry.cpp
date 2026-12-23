#include "Execution/HtnActionRegistry.h"

#include "Execution/HtnExecutionAccess.h"

#include <string>

FHtnActionRegistry::FHtnActionRegistry() : Impl(MakePimpl<FImpl>())
{
}

FHtnActionRegistry::~FHtnActionRegistry() = default;

FHtnVoidResult FHtnActionRegistry::Register(const FName ActionId, FHtnActionFactory Factory)
{
	using namespace UE::HtnGraph::Private;
	checkf(Factory, TEXT("Register requires a bound factory."));
	const std::string Id = ActionId.IsNone() ? std::string() : ToUtf8(ActionId);
	int32_t Index = INDEX_NONE;
	htn::ErrorInfo Error;
	if (Impl->Native.add(Id, htn::ActionCallback{&DispatchAction, nullptr}, Index, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	Impl->Ids.Add(ActionId);
	Impl->Factories.Add(MoveTemp(Factory));
	return MakeValue();
}

bool FHtnActionRegistry::Contains(const FName ActionId) const
{
	return Impl->Ids.Contains(ActionId);
}

int32 FHtnActionRegistry::Num() const
{
	return Impl->Ids.Num();
}

TConstArrayView<FName> FHtnActionRegistry::GetActionIds() const
{
	return Impl->Ids;
}

THtnResult<TUniquePtr<FHtnAction>> FHtnActionRegistry::Create(const FName ActionId) const
{
	const int32 Index = Impl->Ids.IndexOfByKey(ActionId);
	if (Index == INDEX_NONE)
	{
		return MakeError(FHtnError::Make(EHtnErrorKind::NotFound, FString::Printf(TEXT("No action is registered with id '%s'."), *ActionId.ToString())));
	}
	TUniquePtr<FHtnAction> Instance = Impl->Factories[Index]();
	checkf(Instance.IsValid(), TEXT("The factory of action '%s' returned no instance."), *ActionId.ToString());
	return MakeValue(MoveTemp(Instance));
}

namespace UE::HtnGraph::Private
{
	FActionInstancePool::FActionInstancePool(const FHtnActionRegistry& InRegistry, const int32 InCapacity) : Registry(InRegistry), Capacity(InCapacity)
	{
	}

	TUniquePtr<FHtnAction> FActionInstancePool::Rent(const int32 Action)
	{
		if (TArray<TUniquePtr<FHtnAction>>* Stack = Idle.Find(Action); Stack != nullptr && !Stack->IsEmpty())
		{
			return Stack->Pop(EAllowShrinking::No);
		}
		auto& Actions = FExecutionAccess::Impl(Registry);
		TUniquePtr<FHtnAction> Instance = Actions.Factories[Action]();
		checkf(Instance.IsValid(), TEXT("The factory of action '%s' returned no instance."), *Actions.Ids[Action].ToString());
		return Instance;
	}

	void FActionInstancePool::Return(const int32 Action, TUniquePtr<FHtnAction> Instance)
	{
		TArray<TUniquePtr<FHtnAction>>& Stack = Idle.FindOrAdd(Action);
		if (Stack.Num() < Capacity)
		{
			Stack.Push(MoveTemp(Instance));
		}
	}

	int32_t DispatchAction(const htn::ActionCall& Call, void*, void* Context, int32_t* OutStatus)
	{
		FAgentCallContext& Agent = FAgentCallContext::From(Context);
		FHtnAgentContext& AgentContext = *Agent.AgentContext;
		FExecutionAccess::SetTickIndex(AgentContext, Call.tick_index);
		switch (Call.phase)
		{
		case htn::ActionPhase::Rent:
			// An instance still held belongs to an execution dropped before it started, which gets no Return.
			Agent.Current = Agent.Pool->Rent(Call.action);
			break;
		case htn::ActionPhase::Start:
			Agent.Current->OnStart(AgentContext);
			break;
		case htn::ActionPhase::Tick:
			*OutStatus = static_cast<int32_t>(Agent.Current->Tick(AgentContext));
			break;
		case htn::ActionPhase::End:
			Agent.Current->OnEnd(AgentContext, static_cast<EHtnTaskStatus>(Call.status));
			break;
		case htn::ActionPhase::Abort:
			Agent.Current->OnAbort(AgentContext);
			break;
		case htn::ActionPhase::Return:
			Agent.Pool->Return(Call.action, MoveTemp(Agent.Current));
			break;
		}
		return 0;
	}
} // namespace UE::HtnGraph::Private

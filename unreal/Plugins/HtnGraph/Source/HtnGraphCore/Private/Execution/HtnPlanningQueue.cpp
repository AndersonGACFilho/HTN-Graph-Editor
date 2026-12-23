#include "Execution/HtnPlanningQueue.h"

#include "Execution/HtnExecutionAccess.h"
#include "HAL/PlatformTime.h"
#include "Math/UnrealMathUtility.h"
#include "Planning/HtnPlanner.h"

/** The core queue (created after this struct, which its clock refers to), the clock and the attached agents. */
struct FHtnPlanningQueue::FImpl
{
	std::unique_ptr<htn::PlanningQueue> Native;
	TFunction<double()> ClockSeconds;
	THtnEvent<FHtnPlanningQueueFrame> FrameProcessed;
	htn::EventSubscription FrameSubscription;
	/** Agents created with this queue, in creation order. */
	TArray<UE::HtnGraph::Private::FAgentCallContext*> Agents;

	/** The core clock: the engine clock in 100 ns ticks. */
	static int64_t Now(void* User)
	{
		const double Seconds = static_cast<FImpl*>(User)->ClockSeconds();
		return static_cast<int64_t>(FMath::RoundToDouble(Seconds * 1.0e7));
	}
};

FHtnPlanningQueue::FHtnPlanningQueue() : Impl(MakePimpl<FImpl>())
{
}

FHtnPlanningQueue::~FHtnPlanningQueue() = default;

THtnResult<TSharedRef<FHtnPlanningQueue>> FHtnPlanningQueue::Make(const int32 MaxPlansPerFrame, const double MaxMillisecondsPerFrame, TFunction<double()> ClockSeconds)
{
	using namespace UE::HtnGraph::Private;
	TSharedRef<FHtnPlanningQueue> Queue = MakeShareable(new FHtnPlanningQueue());
	Queue->Impl->ClockSeconds = ClockSeconds ? MoveTemp(ClockSeconds) : TFunction<double()>([]()
	{
		return FPlatformTime::Seconds();
	});
	htn::ErrorInfo Error;
	if (htn::PlanningQueue::make(MaxPlansPerFrame, MaxMillisecondsPerFrame, htn::QueueClock{&FImpl::Now, Queue->Impl.Get()}, Queue->Impl->Native, Error) != htn::Status::Ok)
	{
		return MakeError(ToHtnError(Error, nullptr, nullptr));
	}
	return MakeValue(MoveTemp(Queue));
}

int32 FHtnPlanningQueue::GetPendingCount() const
{
	return Impl->Native->pending_count();
}

bool FHtnPlanningQueue::IsQueued(const FHtnAgent& Agent) const
{
	return Impl->Native->is_queued(UE::HtnGraph::Private::FExecutionAccess::Native(Agent));
}

int32 FHtnPlanningQueue::GetMaxPlansPerFrame() const
{
	return Impl->Native->max_plans_per_frame();
}

double FHtnPlanningQueue::GetMaxMillisecondsPerFrame() const
{
	return Impl->Native->max_milliseconds_per_frame();
}

THtnEvent<FHtnPlanningQueueFrame>& FHtnPlanningQueue::OnFrameProcessed()
{
	return Impl->FrameProcessed;
}

THtnResult<int32> FHtnPlanningQueue::ProcessFrame()
{
	using namespace UE::HtnGraph::Private;
	for (FAgentCallContext* Agent : Impl->Agents)
	{
		Agent->CallbackError.Reset();
		FNativeAccess::SyncForAgent(*Agent->Planner);
	}
	// Subscriber presence is read once, at the start of the call.
	if (Impl->FrameProcessed.HasSubscribers() && !Impl->FrameSubscription.is_active())
	{
		Impl->FrameSubscription = Impl->Native->frame_processed().subscribe([this](const htn::PlanningQueueFrame& Frame)
		{
			Impl->FrameProcessed.Invoke(FHtnPlanningQueueFrame{Frame.plans_built, Frame.deferred, FTimespan(Frame.elapsed_ticks)});
		});
	}
	else if (!Impl->FrameProcessed.HasSubscribers() && Impl->FrameSubscription.is_active())
	{
		Impl->FrameSubscription.reset();
	}
	int32_t Built = 0;
	htn::ErrorInfo Error;
	if (Impl->Native->process_frame(Built, Error) != htn::Status::Ok)
	{
		const htn::Agent* Failed = Impl->Native->failed_agent();
		if (Failed == nullptr)
		{
			return MakeError(ToHtnError(Error, nullptr, nullptr));
		}
		FAgentCallContext& Agent = FAgentCallContext::From(Failed->context());
		if (Agent.CallbackError.IsSet())
		{
			FHtnError Callback = MoveTemp(Agent.CallbackError.GetValue());
			Agent.CallbackError.Reset();
			return MakeError(MoveTemp(Callback));
		}
		return MakeError(ToHtnError(Error, &FNativeAccess::Native(*Agent.Domain), &Agent.Domain->GetKeys()));
	}
	return MakeValue(static_cast<int32>(Built));
}

namespace UE::HtnGraph::Private
{
	htn::PlanningQueue& FExecutionAccess::Native(FHtnPlanningQueue& Queue)
	{
		return *Queue.Impl->Native;
	}

	void FExecutionAccess::Attach(FHtnPlanningQueue& Queue, FAgentCallContext& Agent)
	{
		Queue.Impl->Agents.Add(&Agent);
	}

	void FExecutionAccess::Detach(FHtnPlanningQueue& Queue, FAgentCallContext& Agent)
	{
		Queue.Impl->Agents.RemoveSingle(&Agent);
	}
} // namespace UE::HtnGraph::Private

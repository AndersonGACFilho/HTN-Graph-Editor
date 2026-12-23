#include "Native/HtnNativeAccess.h"

#include <memory>

// The core's logic interfaces declare check(), which the engine's check() macro would expand.
#pragma push_macro("check")
#undef check

namespace UE::HtnGraph::Private
{
	namespace
	{
		/** A free-logic constraint written as a TFunction; the core calls it directly, no callback crossing. */
		class FConstraintFunctionLogic final : public htn::ConstraintLogic
		{
		public:
			explicit FConstraintFunctionLogic(FHtnNativeConstraintFunction InCheck) : Check(MoveTemp(InCheck)) {}

			int32_t check(const htn::WorldState& State, void* Context) const override
			{
				const FCallContext* Call = static_cast<const FCallContext*>(Context);
				if (Call == nullptr || Call->Keys == nullptr)
				{
					return -1;
				}
				return Check(FNativeAccess::MakeView(State, *Call->Keys)) ? 1 : 0;
			}

			// The same TFunction object only: C++ functions have no delegate equality.
			bool equals(const htn::ConstraintLogic& Other) const override { return this == &Other; }

		private:
			FHtnNativeConstraintFunction Check;
		};

		/** A free-logic effect set written as a TFunction; false aborts the call with a Callback error. */
		class FEffectFunctionLogic final : public htn::EffectLogic
		{
		public:
			explicit FEffectFunctionLogic(FHtnNativeEffectFunction InApply) : Apply(MoveTemp(InApply)) {}

			int32_t apply(htn::WorldState& State, void* Context) const override
			{
				const FCallContext* Call = static_cast<const FCallContext*>(Context);
				if (Call == nullptr || Call->Keys == nullptr)
				{
					return -1;
				}
				FHtnNativeWorldStateWriter Writer = FNativeAccess::MakeWriter(State, *Call->Keys);
				return Apply(Writer) ? 0 : -1;
			}

			bool equals(const htn::EffectLogic& Other) const override { return this == &Other; }

		private:
			FHtnNativeEffectFunction Apply;
		};
	} // namespace

	std::shared_ptr<const htn::ConstraintLogic> MakeConstraintLogic(FHtnNativeConstraintFunction Check)
	{
		return std::make_shared<const FConstraintFunctionLogic>(MoveTemp(Check));
	}

	std::shared_ptr<const htn::EffectLogic> MakeEffectLogic(FHtnNativeEffectFunction Apply)
	{
		return std::make_shared<const FEffectFunctionLogic>(MoveTemp(Apply));
	}
} // namespace UE::HtnGraph::Private

#pragma pop_macro("check")

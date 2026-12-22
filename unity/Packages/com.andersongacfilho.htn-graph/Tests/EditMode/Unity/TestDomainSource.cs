namespace HtnGraph.Tests.Unity
{
    using HtnGraph.Domain;
    using HtnGraph.Execution;
    using HtnGraph.Tests.Support;
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Domain source "work": step_one (a lambda probing the context) then step_two (ProbeAction).</summary>
    public sealed class TestDomainSource : DomainSource
    {
        /// <inheritdoc/>
        protected override Domain BuildDomain()
        {
            var builder = CreateBuilder("unity_test");
            builder.Compound("work")
                .Method("steps")
                .Action("step_one").Do(StepOne).End()
                .Action("step_two").Do(ProbeAction.Id).End();
            return builder.Build();
        }

        private static TaskStatus StepOne(AgentContext context)
        {
            context.Blackboard.Set("sensed_at_tick", context.Blackboard.ContainsKey("sensed"));
            context.Blackboard.Set("transform_name", context.Get<Transform>().name);
            context.Blackboard.Set("found_sensor", context.TryGet<TestSensor>(out _));
            return TaskStatus.Success;
        }
    }
}

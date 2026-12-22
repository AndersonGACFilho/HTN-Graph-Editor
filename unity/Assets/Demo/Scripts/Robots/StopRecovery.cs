namespace HtnGraph.Demo.Robots
{
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>
    /// Resumes a stopped agent (stalled, no plan) after a pause, so a robot with fixed roots keeps living after a fall
    /// or a run of failed actions. Robots B do not need it: their Behavior Tree resumes them.
    /// </summary>
    [RequireComponent(typeof(HtnAgentBehaviour))]
    public sealed class StopRecovery : MonoBehaviour
    {
        [SerializeField]
        private float _resumeSeconds = 1.5f;

        private HtnAgentBehaviour _behaviour;
        private float _stoppedFor;

        /// <summary>Seconds a stopped agent waits before it resumes.</summary>
        public float ResumeSeconds => _resumeSeconds;

        /// <summary>Advances the pause; resumes the agent once it has been stopped for <see cref="ResumeSeconds"/>.</summary>
        /// <param name="deltaTime">Seconds since the last step.</param>
        /// <returns>Whether the agent was resumed.</returns>
        public bool Step(float deltaTime)
        {
            _behaviour = _behaviour != null ? _behaviour : GetComponent<HtnAgentBehaviour>();
            var agent = _behaviour != null ? _behaviour.Agent : null;
            if (agent == null || !agent.IsStopped)
            {
                _stoppedFor = 0f;
                return false;
            }

            _stoppedFor += deltaTime;
            if (_stoppedFor < _resumeSeconds)
            {
                return false;
            }

            _stoppedFor = 0f;
            agent.Resume();
            return true;
        }

        private void Update()
        {
            Step(Time.deltaTime);
        }
    }
}

namespace HtnGraph.Unity
{
    using HtnGraph.World;
    using UnityEngine;

    /// <summary>Base class of components that write game facts into an agent's blackboard.</summary>
    public abstract class HtnSensor : MonoBehaviour
    {
        /// <summary>Reads the game and writes facts; called before each agent tick.</summary>
        /// <param name="blackboard">The agent's blackboard.</param>
        public abstract void Sense(WorldState blackboard);
    }
}

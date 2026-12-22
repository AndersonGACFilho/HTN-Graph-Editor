namespace HtnGraph.Demo
{
    using HtnGraph.Unity;
    using UnityEngine;

    /// <summary>Door A: a barrier shown while closed; every change is published as door_a_open on the world's shared-fact channel (#23).</summary>
    public sealed class CourierDoor : MonoBehaviour
    {
        [SerializeField]
        private HtnWorldBehaviour _world;

        [SerializeField]
        private GameObject _barrier;

        [SerializeField]
        private bool _open = true;

        /// <summary>Whether the door is open.</summary>
        public bool IsOpen => _open;

        /// <summary>Sets the world and barrier; the scene builder calls it.</summary>
        /// <param name="world">The world whose channel carries the fact.</param>
        /// <param name="barrier">Object shown while the door is closed.</param>
        public void Configure(HtnWorldBehaviour world, GameObject barrier)
        {
            _world = world;
            _barrier = barrier;
        }

        /// <summary>Opens or closes the door and publishes the fact.</summary>
        /// <param name="open">The new state.</param>
        public void SetOpen(bool open)
        {
            _open = open;
            if (_barrier != null)
            {
                _barrier.SetActive(!open);
            }

            if (_world != null)
            {
                _world.RaiseFact(CourierFacts.DoorAOpen, open);
            }
        }

        private void Start()
        {
            SetOpen(_open);
        }
    }
}

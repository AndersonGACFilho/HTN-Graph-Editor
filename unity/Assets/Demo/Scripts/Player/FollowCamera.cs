namespace HtnGraph.Demo.Player
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>Camera that follows the player or a selected robot; Tab cycles robots, Esc returns to the player.</summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField]
        private Transform _player;

        [SerializeField]
        private Vector3 _offset = new Vector3(0f, 7f, -8f);

        [SerializeField]
        private float _smoothing = 6f;

        [SerializeField]
        private Material _highlight;

        private readonly List<HtnAgentBehaviour> _robots = new List<HtnAgentBehaviour>();
        private int _robotIndex = -1;
        private Renderer[] _highlighted = new Renderer[0];
        private Material[] _originalMaterials = new Material[0];

        /// <summary>The robot the camera follows, or null when it follows the player.</summary>
        public HtnAgentBehaviour Followed => _robotIndex >= 0 && _robotIndex < _robots.Count ? _robots[_robotIndex] : null;

        /// <summary>The player.</summary>
        public Transform Player => _player;

        private Transform Target => _robotIndex >= 0 && _robotIndex < _robots.Count && _robots[_robotIndex] != null ? _robots[_robotIndex].transform : _player;

        private void Start()
        {
            _robots.AddRange(FindObjectsByType<HtnAgentBehaviour>().OrderBy(robot => robot.name, System.StringComparer.Ordinal));
        }

        private void LateUpdate()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.tabKey.wasPressedThisFrame && _robots.Count > 0)
            {
                Select((_robotIndex + 1) % _robots.Count);
            }
            else if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Select(-1);
            }

            var target = Target;
            if (target == null)
            {
                return;
            }

            var desired = target.position + _offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-_smoothing * Time.deltaTime));
            transform.LookAt(target.position + Vector3.up);
        }

        private void Select(int index)
        {
            for (var i = 0; i < _highlighted.Length; i++)
            {
                if (_highlighted[i] != null)
                {
                    _highlighted[i].sharedMaterial = _originalMaterials[i];
                }
            }

            _robotIndex = index;
            _highlighted = index >= 0 && _highlight != null ? _robots[index].GetComponentsInChildren<Renderer>() : new Renderer[0];
            _originalMaterials = new Material[_highlighted.Length];
            for (var i = 0; i < _highlighted.Length; i++)
            {
                _originalMaterials[i] = _highlighted[i].sharedMaterial;
                _highlighted[i].sharedMaterial = _highlight;
            }
        }
    }
}

namespace HtnGraph.Demo.Player
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>
    /// First-person camera at the player's eyes (click locks the cursor for mouse look, Esc frees it); Tab follows the
    /// next robot from behind, Esc returns to the player.
    /// </summary>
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

        [SerializeField]
        private float _eyeHeight = 1.1f;

        [SerializeField]
        private float _mouseDegreesPerPixel = 0.12f;

        private readonly List<HtnAgentBehaviour> _robots = new List<HtnAgentBehaviour>();
        private int _robotIndex = -1;
        private Renderer[] _highlighted = new Renderer[0];
        private Material[] _originalMaterials = new Material[0];
        private Renderer[] _playerRenderers = new Renderer[0];
        private float _pitch;

        /// <summary>The robot the camera follows, or null when it follows the player.</summary>
        public HtnAgentBehaviour Followed => _robotIndex >= 0 && _robotIndex < _robots.Count ? _robots[_robotIndex] : null;

        /// <summary>The player.</summary>
        public Transform Player => _player;

        private Transform Target => _robotIndex >= 0 && _robotIndex < _robots.Count && _robots[_robotIndex] != null ? _robots[_robotIndex].transform : _player;

        private void Start()
        {
            _robots.AddRange(FindObjectsByType<HtnAgentBehaviour>().OrderBy(robot => robot.name, System.StringComparer.Ordinal));
            _playerRenderers = _player != null ? _player.GetComponentsInChildren<Renderer>() : new Renderer[0];
            ShowPlayerBody(false);
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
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
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            var target = Target;
            if (target == null)
            {
                return;
            }

            if (target == _player)
            {
                FirstPerson();
                return;
            }

            var desired = target.position + _offset;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-_smoothing * Time.deltaTime));
            transform.LookAt(target.position + Vector3.up);
        }

        private void FirstPerson()
        {
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                _pitch = Mathf.Clamp(_pitch - (mouse.delta.ReadValue().y * _mouseDegreesPerPixel), -80f, 80f);
            }

            transform.SetPositionAndRotation(_player.position + (Vector3.up * _eyeHeight), Quaternion.Euler(_pitch, _player.eulerAngles.y, 0f));
        }

        private void ShowPlayerBody(bool visible)
        {
            foreach (var body in _playerRenderers)
            {
                if (body != null)
                {
                    body.shadowCastingMode = visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                }
            }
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
            ShowPlayerBody(index >= 0);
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

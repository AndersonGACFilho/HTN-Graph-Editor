namespace HtnGraph.Demo.Player
{
    using System.Collections.Generic;
    using System.Linq;
    using HtnGraph.Unity;
    using UnityEngine;
    using UnityEngine.InputSystem;
    using UnityEngine.Rendering;

    /// <summary>
    /// Player camera. In first person it sits at the player's eyes (click locks the cursor for mouse look, Esc frees
    /// it) and the player's body only casts a shadow. Tab possesses the next robot: an orthographic isometric view
    /// follows it (right-drag or A/D and the arrows rotate, right-drag up and down tilts, the wheel zooms, the cursor
    /// is free for the panel); past the last robot, or with Q or Esc, the camera returns to the player. The player
    /// stands still while a robot is possessed.
    /// </summary>
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField]
        private Transform _player;

        [SerializeField]
        private float _eyeHeight = 1.1f;

        [SerializeField]
        private Vector3 _isometricAngles = new Vector3(35.264f, 45f, 0f);

        [SerializeField]
        private float _isometricDistance = 30f;

        [SerializeField]
        private float _isometricSize = 9f;

        [SerializeField]
        private Vector2 _isometricSizeRange = new Vector2(4f, 20f);

        [SerializeField]
        private float _zoomPerWheelStep = 0.1f;

        [SerializeField]
        private float _smoothing = 8f;

        [SerializeField]
        private float _rotateDegreesPerSecond = 90f;

        [SerializeField]
        private Vector2 _isometricPitchRange = new Vector2(15f, 75f);

        [SerializeField]
        private float _mouseDegreesPerPixel = 0.12f;

        private readonly List<HtnAgentBehaviour> _robots = new List<HtnAgentBehaviour>();
        private int _robotIndex = -1;
        private Renderer[] _playerBody = new Renderer[0];
        private PlayerController _controller;
        private Camera _camera;
        private float _pitch;
        private float _fieldOfView = 60f;
        private Vector2 _orbit;

        /// <summary>The possessed robot, or null when the camera is the player's.</summary>
        public HtnAgentBehaviour Followed => _robotIndex >= 0 && _robotIndex < _robots.Count ? _robots[_robotIndex] : null;

        /// <summary>The player.</summary>
        public Transform Player => _player;

        private void Start()
        {
            _robots.AddRange(FindObjectsByType<HtnAgentBehaviour>().OrderBy(robot => robot.name, System.StringComparer.Ordinal));
            _controller = _player != null ? _player.GetComponent<PlayerController>() : null;
            _playerBody = _player != null ? _player.GetComponentsInChildren<Renderer>() : new Renderer[0];
            _camera = GetComponent<Camera>();
            _fieldOfView = _camera != null ? _camera.fieldOfView : _fieldOfView;
            Select(-1);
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
                Select(_robotIndex + 1 < _robots.Count ? _robotIndex + 1 : -1);
            }
            else if (keyboard != null && (keyboard.qKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) && _robotIndex >= 0)
            {
                Select(-1);
            }
            else if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            if (Followed == null && _robotIndex >= 0)
            {
                Select(-1);
            }

            if (Followed != null)
            {
                Isometric(Followed.transform);
                return;
            }

            Look();
            if (_player != null)
            {
                transform.SetPositionAndRotation(_player.position + (Vector3.up * _eyeHeight), Quaternion.Euler(_pitch, _player.eulerAngles.y, 0f));
            }
        }

        private void Isometric(Transform robot)
        {
            var mouse = Mouse.current;
            if (mouse != null && _camera != null)
            {
                // Scroll units differ per platform, so each wheel event zooms by a fixed fraction.
                var scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    var size = _camera.orthographicSize * (1f - (Mathf.Sign(scroll) * _zoomPerWheelStep));
                    _camera.orthographicSize = Mathf.Clamp(size, _isometricSizeRange.x, _isometricSizeRange.y);
                }
            }

            Orbit(mouse);
            var rotation = Quaternion.Euler(_orbit.x, _orbit.y, 0f);
            var desired = robot.position - (rotation * Vector3.forward * _isometricDistance);
            transform.rotation = rotation;
            transform.position = Vector3.Lerp(transform.position, desired, 1f - Mathf.Exp(-_smoothing * Time.deltaTime));
        }

        private void Orbit(Mouse mouse)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                var turn = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                _orbit.y += turn * _rotateDegreesPerSecond * Time.deltaTime;
            }

            if (mouse != null && mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue() * _mouseDegreesPerPixel;
                _orbit.y += delta.x;
                _orbit.x = Mathf.Clamp(_orbit.x - delta.y, _isometricPitchRange.x, _isometricPitchRange.y);
            }
        }

        private void Look()
        {
            var mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                return;
            }

            _pitch = Mathf.Clamp(_pitch - (mouse.delta.ReadValue().y * _mouseDegreesPerPixel), -80f, 80f);
        }

        private void Select(int index)
        {
            _robotIndex = index;
            var possessing = Followed != null;
            Hide(_playerBody, !possessing);

            if (_controller != null)
            {
                _controller.InputEnabled = !possessing;
            }

            if (_camera != null)
            {
                if (possessing && !_camera.orthographic)
                {
                    _camera.orthographic = true;
                    _camera.orthographicSize = _isometricSize;
                    _orbit = new Vector2(_isometricAngles.x, _isometricAngles.y);
                    transform.position = Followed.transform.position - (Quaternion.Euler(_isometricAngles) * Vector3.forward * _isometricDistance);
                }
                else if (!possessing)
                {
                    _camera.orthographic = false;
                    _camera.fieldOfView = _fieldOfView;
                    _pitch = 0f;
                }
            }

            if (possessing)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private static void Hide(Renderer[] renderers, bool hidden)
        {
            foreach (var renderer in renderers)
            {
                if (renderer != null)
                {
                    renderer.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
        }
    }
}

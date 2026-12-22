namespace HtnGraph.Demo.Player
{
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>First-person player: the mouse turns (while the cursor is locked), WASD moves, Space jumps, coins are collected (Input System).</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField]
        private InputActionAsset _controls;

        [SerializeField]
        private CoinField _coins;

        [SerializeField]
        private float _speed = 5f;

        [SerializeField]
        private float _jumpHeight = 1.4f;

        [SerializeField]
        private float _gravity = -20f;

        [SerializeField]
        private float _mouseDegreesPerPixel = 0.12f;

        [SerializeField]
        private float _groundedFallSpeed = -1f;

        private CharacterController _controller;

        /// <summary>Whether move, jump and mouse turn read input; the camera turns it off while a robot is possessed.</summary>
        public bool InputEnabled { get; set; } = true;
        private InputAction _move;
        private InputAction _jump;
        private float _verticalSpeed;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (_controls != null)
            {
                _move = _controls.FindAction("Player/Move");
                _jump = _controls.FindAction("Player/Jump");
            }
        }

        private void OnEnable()
        {
            _controls?.Enable();
        }

        private void OnDisable()
        {
            _controls?.Disable();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (InputEnabled && mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                transform.Rotate(0f, mouse.delta.ReadValue().x * _mouseDegreesPerPixel, 0f);
            }

            var input = InputEnabled && _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            var horizontal = ((transform.forward * input.y) + (transform.right * input.x)) * _speed;
            if (_controller.isGrounded)
            {
                _verticalSpeed = InputEnabled && _jump != null && _jump.WasPressedThisFrame() ? Mathf.Sqrt(-2f * _gravity * _jumpHeight) : _groundedFallSpeed;
            }
            else
            {
                _verticalSpeed += _gravity * Time.deltaTime;
            }

            _controller.Move((horizontal + (Vector3.up * _verticalSpeed)) * Time.deltaTime);
            if (_coins == null)
            {
                return;
            }

            foreach (var coin in _coins.Coins)
            {
                coin?.TryCollect(gameObject);
            }
        }
    }
}

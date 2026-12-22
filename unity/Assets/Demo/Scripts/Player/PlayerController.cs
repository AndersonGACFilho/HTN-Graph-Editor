namespace HtnGraph.Demo.Player
{
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;
    using UnityEngine.InputSystem;

    /// <summary>Third-person player: move, jump, collect coins (Input System).</summary>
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
        private float _turnSpeed = 12f;

        [SerializeField]
        private float _groundedFallSpeed = -1f;

        private CharacterController _controller;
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
            var input = _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;
            var camera = Camera.main != null ? Camera.main.transform : transform;
            var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(camera.right, Vector3.up).normalized;
            var horizontal = ((forward * input.y) + (right * input.x)) * _speed;
            if (horizontal.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(horizontal), _turnSpeed * Time.deltaTime);
            }

            if (_controller.isGrounded)
            {
                _verticalSpeed = _jump != null && _jump.WasPressedThisFrame() ? Mathf.Sqrt(-2f * _gravity * _jumpHeight) : _groundedFallSpeed;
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

namespace HtnGraph.Demo.Robots
{
    using UnityEngine;

    /// <summary>Raises the alarm when this robot sees the player: within 12 m, 60 degrees of its forward axis, in line of sight.</summary>
    public sealed class PlayerSpotter : MonoBehaviour
    {
        [SerializeField]
        private float _range = 12f;

        [SerializeField]
        private float _halfAngle = 60f;

        [SerializeField]
        private float _intervalSeconds = 0.2f;

        [SerializeField]
        private float _eyeHeight = 0.9f;

        [SerializeField]
        private float _playerAimHeight = 0.6f;

        private RobotServices _services;
        private float _timer;

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f)
            {
                return;
            }

            _timer = _intervalSeconds;
            _services = _services != null ? _services : GetComponent<RobotServices>();
            if (_services == null || _services.Player == null || _services.Alarm == null)
            {
                return;
            }

            var eye = transform.position + (Vector3.up * _eyeHeight);
            var toPlayer = (_services.Player.position + (Vector3.up * _playerAimHeight)) - eye;
            if (toPlayer.magnitude > _range || Vector3.Angle(transform.forward, toPlayer) > _halfAngle)
            {
                return;
            }

            if (!Physics.Raycast(eye, toPlayer.normalized, out var hit, toPlayer.magnitude) || hit.transform.IsChildOf(_services.Player))
            {
                _services.Alarm.Raise(_services.Player.position);
            }
        }
    }
}

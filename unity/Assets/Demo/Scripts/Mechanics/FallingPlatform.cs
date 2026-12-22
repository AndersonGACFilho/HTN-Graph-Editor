namespace HtnGraph.Demo.Mechanics
{
    using System;
    using System.Collections.Generic;
    using global::Unity.AI.Navigation;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Platform that shakes, falls and respawns after something stands on it.</summary>
    public sealed class FallingPlatform : MonoBehaviour
    {
        [SerializeField]
        private float _standSeconds = 0.4f;

        [SerializeField]
        private float _shakeSeconds = 0.8f;

        [SerializeField]
        private float _respawnSeconds = 4f;

        [SerializeField]
        private float _shakeAmplitude = 0.05f;

        [SerializeField]
        private Vector3 _standAreaHalfExtents = new Vector3(1f, 0.5f, 1f);

        [SerializeField]
        private float _standAreaLift = 0.2f;

        [SerializeField]
        private List<NavMeshLink> _links = new List<NavMeshLink>();

        private readonly Collider[] _overlaps = new Collider[8];
        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private float _standTimer;
        private float _sinceDestabilized;
        private Rigidbody _body;

        /// <summary>Raised when the platform starts to fall.</summary>
        public event Action<FallingPlatform> Destabilized;

        /// <summary>Raised when the platform is back in place.</summary>
        public event Action<FallingPlatform> Restored;

        /// <summary>False from Destabilized until Restored.</summary>
        public bool IsStable { get; private set; } = true;

        /// <summary>Links disabled while the platform is not stable.</summary>
        public List<NavMeshLink> Links => _links;

        /// <summary>Starts the fall sequence now (debug control and scripted traps).</summary>
        public void Destabilize()
        {
            if (!IsStable)
            {
                return;
            }

            IsStable = false;
            _sinceDestabilized = 0f;
            SetLinks(false);
            Destabilized?.Invoke(this);
        }

        /// <summary>Puts the platform back at its original pose and re-enables its links; called by its respawn timer.</summary>
        public void Restore()
        {
            if (_body != null)
            {
                _body.isKinematic = true;
                _body.useGravity = false;
            }

            transform.SetPositionAndRotation(_homePosition, _homeRotation);
            IsStable = true;
            _standTimer = 0f;
            SetLinks(true);
            Restored?.Invoke(this);
        }

        private void Awake()
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
        }

        private void SetLinks(bool enabled)
        {
            foreach (var link in _links)
            {
                if (link != null)
                {
                    link.enabled = enabled;
                }
            }
        }

        private void Update()
        {
            if (IsStable)
            {
                _standTimer = SomethingStandsOnTop() ? _standTimer + Time.deltaTime : 0f;
                if (_standTimer >= _standSeconds)
                {
                    Destabilize();
                }

                return;
            }

            _sinceDestabilized += Time.deltaTime;
            if (_sinceDestabilized < _shakeSeconds)
            {
                transform.position = _homePosition + (UnityEngine.Random.insideUnitSphere * _shakeAmplitude);
            }
            else if (_body == null || _body.isKinematic)
            {
                _body = _body != null ? _body : gameObject.AddComponent<Rigidbody>();
                _body.isKinematic = false;
                _body.useGravity = true;
            }

            if (_sinceDestabilized >= _respawnSeconds)
            {
                Restore();
            }
        }

        private bool SomethingStandsOnTop()
        {
            var center = transform.position + (Vector3.up * (_standAreaHalfExtents.y + _standAreaLift));
            var count = Physics.OverlapBoxNonAlloc(center, _standAreaHalfExtents, _overlaps, transform.rotation);
            for (var i = 0; i < count; i++)
            {
                var other = _overlaps[i];
                if (other.GetComponentInParent<CharacterController>() != null || other.GetComponentInParent<NavMeshAgent>() != null)
                {
                    return true;
                }
            }

            return false;
        }
    }
}

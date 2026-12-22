namespace HtnGraph.Demo.Mechanics
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>
    /// Scene registry of coins: queries, waves and reservations. A reservation is an exclusive lease of one coin by
    /// one collector, renewed while it walks to the coin, so two robots never head for the same coin.
    /// </summary>
    public sealed class CoinField : MonoBehaviour
    {
        [SerializeField]
        private List<Coin> _coins = new List<Coin>();

        [SerializeField]
        private float _respawnSeconds = 8f;

        [SerializeField]
        private float _reservationSeconds = 10f;

        private readonly Dictionary<Coin, (GameObject Owner, float Until)> _reservations = new Dictionary<Coin, (GameObject Owner, float Until)>();

        private NavMeshPath _path;
        private float _respawnTimer = -1f;

        /// <summary>Raised when the last coin of a wave is collected.</summary>
        public event Action WaveCleared;

        /// <summary>Every coin of the field.</summary>
        public IReadOnlyList<Coin> Coins => _coins;

        /// <summary>Number of coins that can be collected now.</summary>
        public int ActiveCount
        {
            get
            {
                var count = 0;
                foreach (var coin in _coins)
                {
                    count += coin != null && coin.IsActive ? 1 : 0;
                }

                return count;
            }
        }

        /// <summary>Whether <paramref name="coin"/> is active and not reserved by anyone but <paramref name="owner"/>.</summary>
        /// <param name="coin">The coin.</param>
        /// <param name="owner">The collector asking, or null.</param>
        /// <param name="now">Current time.</param>
        /// <returns>Whether the collector may head for it.</returns>
        public bool IsFreeFor(Coin coin, GameObject owner, float now)
        {
            return coin != null && coin.IsActive
                && (!_reservations.TryGetValue(coin, out var lease) || lease.Owner == owner || lease.Owner == null || now >= lease.Until);
        }

        /// <summary>Number of coins free for <paramref name="owner"/>.</summary>
        /// <param name="owner">The collector.</param>
        /// <param name="now">Current time.</param>
        /// <returns>The count.</returns>
        public int FreeCount(GameObject owner, float now)
        {
            var count = 0;
            foreach (var coin in _coins)
            {
                count += IsFreeFor(coin, owner, now) ? 1 : 0;
            }

            return count;
        }

        /// <summary>Reserves <paramref name="coin"/> for <paramref name="owner"/>, or renews its lease; drops the owner's other reservation.</summary>
        /// <param name="coin">The coin.</param>
        /// <param name="owner">The collector.</param>
        /// <param name="now">Current time.</param>
        /// <returns>False when someone else holds the coin.</returns>
        public bool TryReserve(Coin coin, GameObject owner, float now)
        {
            if (owner == null || !IsFreeFor(coin, owner, now))
            {
                return false;
            }

            var held = ReservedBy(owner, now);
            if (held != null && held != coin)
            {
                _reservations.Remove(held);
            }

            _reservations[coin] = (owner, now + _reservationSeconds);
            return true;
        }

        /// <summary>The active coin <paramref name="owner"/> holds a live reservation on, or null.</summary>
        /// <param name="owner">The collector.</param>
        /// <param name="now">Current time.</param>
        /// <returns>The coin, or null.</returns>
        public Coin ReservedBy(GameObject owner, float now)
        {
            foreach (var reservation in _reservations)
            {
                if (reservation.Value.Owner == owner && owner != null && now < reservation.Value.Until && reservation.Key != null && reservation.Key.IsActive)
                {
                    return reservation.Key;
                }
            }

            return null;
        }

        /// <summary>Drops every reservation of <paramref name="owner"/>.</summary>
        /// <param name="owner">The collector.</param>
        public void Release(GameObject owner)
        {
            Coin held = null;
            foreach (var reservation in _reservations)
            {
                if (reservation.Value.Owner == owner)
                {
                    held = reservation.Key;
                }
            }

            if (held != null)
            {
                _reservations.Remove(held);
            }
        }

        /// <summary>Nearest active coin by NavMesh path length from <paramref name="from"/>, or null; coins without a complete path are skipped.</summary>
        /// <param name="from">Start of the paths.</param>
        /// <returns>The coin, or null.</returns>
        public Coin FindNearest(Vector3 from)
        {
            return FindNearest(from, null, float.NegativeInfinity, false);
        }

        /// <summary>Nearest coin free for <paramref name="owner"/> by NavMesh path length, or null.</summary>
        /// <param name="from">Start of the paths.</param>
        /// <param name="owner">The collector; coins others reserved are skipped.</param>
        /// <param name="now">Current time.</param>
        /// <returns>The coin, or null.</returns>
        public Coin FindNearestFree(Vector3 from, GameObject owner, float now)
        {
            return FindNearest(from, owner, now, true);
        }

        private Coin FindNearest(Vector3 from, GameObject owner, float now, bool skipReserved)
        {
            Coin best = null;
            var bestLength = float.PositiveInfinity;
            var path = _path ??= new NavMeshPath();
            foreach (var coin in _coins)
            {
                if (coin == null || !coin.IsActive || (skipReserved && !IsFreeFor(coin, owner, now)))
                {
                    continue;
                }

                if (!NavMesh.CalculatePath(from, coin.transform.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
                {
                    continue;
                }

                var length = PathLength(path);
                if (length < bestLength)
                {
                    bestLength = length;
                    best = coin;
                }
            }

            return best;
        }

        /// <summary>Registers coins placed after Awake (the level builder fills the list in the editor).</summary>
        /// <param name="coin">The coin.</param>
        public void Add(Coin coin)
        {
            if (coin != null && !_coins.Contains(coin))
            {
                _coins.Add(coin);
                coin.Collected += OnCollected;
            }
        }

        private static float PathLength(NavMeshPath path)
        {
            var corners = path.corners;
            var length = 0f;
            for (var i = 1; i < corners.Length; i++)
            {
                length += Vector3.Distance(corners[i - 1], corners[i]);
            }

            return length;
        }

        private void Awake()
        {
            foreach (var coin in _coins)
            {
                if (coin != null)
                {
                    coin.Collected += OnCollected;
                }
            }
        }

        private void OnCollected(Coin coin, GameObject collector)
        {
            _reservations.Remove(coin);
            if (ActiveCount == 0)
            {
                _respawnTimer = _respawnSeconds;
                WaveCleared?.Invoke();
            }
        }

        private void Update()
        {
            if (_respawnTimer < 0f)
            {
                return;
            }

            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer <= 0f)
            {
                _respawnTimer = -1f;
                foreach (var coin in _coins)
                {
                    coin?.Respawn();
                }
            }
        }
    }
}

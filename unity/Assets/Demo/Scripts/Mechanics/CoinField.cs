namespace HtnGraph.Demo.Mechanics
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.AI;

    /// <summary>Scene registry of coins: queries and waves.</summary>
    public sealed class CoinField : MonoBehaviour
    {
        [SerializeField]
        private List<Coin> _coins = new List<Coin>();

        [SerializeField]
        private float _respawnSeconds = 8f;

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

        /// <summary>Nearest active coin by NavMesh path length from <paramref name="from"/>, or null; coins without a complete path are skipped.</summary>
        /// <param name="from">Start of the paths.</param>
        /// <returns>The coin, or null.</returns>
        public Coin FindNearest(Vector3 from)
        {
            Coin best = null;
            var bestLength = float.PositiveInfinity;
            var path = _path ??= new NavMeshPath();
            foreach (var coin in _coins)
            {
                if (coin == null || !coin.IsActive)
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

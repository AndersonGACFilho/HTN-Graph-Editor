namespace HtnGraph.Demo.Robots
{
    using System.Collections.Generic;
    using HtnGraph.Demo.Mechanics;
    using UnityEngine;

    /// <summary>A robot's social memory: whom it greeted, its current partner, the coin it claims and the claims it learned.</summary>
    public sealed class RobotSocial : MonoBehaviour
    {
        [SerializeField]
        private float _greetRadius = 4f;

        [SerializeField]
        private float _playerRadius = 3f;

        [SerializeField]
        private float _cooldownSeconds = 20f;

        [SerializeField]
        private float _greetingTimeoutSeconds = 10f;

        private readonly Dictionary<RobotSocial, float> _lastGreeted = new Dictionary<RobotSocial, float>();
        private readonly Dictionary<RobotSocial, Coin> _knownClaims = new Dictionary<RobotSocial, Coin>();
        private float _lastPlayerGreeting = float.NegativeInfinity;
        private float _partnerSince;

        /// <summary>The robot this one is greeting, or null.</summary>
        public RobotSocial Partner { get; private set; }

        /// <summary>The coin this robot walks to.</summary>
        public Coin Claim { get; set; }

        /// <summary>Claims learned from other robots.</summary>
        public IReadOnlyDictionary<RobotSocial, Coin> KnownClaims => _knownClaims;

        /// <summary>Whether the player stands close and was not greeted recently.</summary>
        /// <param name="player">The player.</param>
        /// <param name="now">Current time.</param>
        /// <returns>Whether to greet the player.</returns>
        public bool ShouldGreetPlayer(Transform player, float now)
        {
            return player != null && now - _lastPlayerGreeting >= _cooldownSeconds
                && Vector3.Distance(player.position, transform.position) <= _playerRadius;
        }

        /// <summary>
        /// Picks the nearest robot within reach that neither greeted recently; null when none. A greeting that did not
        /// finish within the timeout (the plan was interrupted) is dropped first.
        /// </summary>
        /// <param name="robots">Every robot of the scene.</param>
        /// <param name="now">Current time.</param>
        /// <returns>The partner, or null.</returns>
        public RobotSocial FindPartner(IReadOnlyList<RobotSocial> robots, float now)
        {
            if (Partner != null && now - _partnerSince > _greetingTimeoutSeconds)
            {
                CancelGreeting();
            }

            if (Partner != null)
            {
                return Partner;
            }

            RobotSocial best = null;
            var bestDistance = _greetRadius;
            foreach (var other in robots)
            {
                if (other == null || other == this || !CanGreet(other, now) || !other.CanGreet(this, now))
                {
                    continue;
                }

                var distance = Vector3.Distance(other.transform.position, transform.position);
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    best = other;
                }
            }

            return best;
        }

        /// <summary>Starts greeting <paramref name="other"/>.</summary>
        /// <param name="other">The partner.</param>
        /// <param name="now">Current time.</param>
        public void BeginGreeting(RobotSocial other, float now)
        {
            Partner = other;
            _partnerSince = now;
        }

        /// <summary>Drops the current partner without recording a greeting.</summary>
        public void CancelGreeting()
        {
            Partner = null;
        }

        /// <summary>Ends the greeting with the partner and exchanges coin claims with it.</summary>
        /// <param name="now">Current time.</param>
        public void FinishGreeting(float now)
        {
            if (Partner != null)
            {
                _lastGreeted[Partner] = now;
                if (Partner.Claim != null)
                {
                    _knownClaims[Partner] = Partner.Claim;
                }
            }

            Partner = null;
        }

        /// <summary>Records that the player was greeted.</summary>
        /// <param name="now">Current time.</param>
        public void GreetedPlayer(float now)
        {
            _lastPlayerGreeting = now;
        }

        /// <summary>Whether another robot is known to walk to <paramref name="coin"/>.</summary>
        /// <param name="coin">The coin.</param>
        /// <returns>Whether it is claimed by someone else this robot met.</returns>
        public bool IsClaimedByOthers(Coin coin)
        {
            foreach (var claim in _knownClaims)
            {
                if (claim.Key != null && claim.Value == coin && claim.Key.Claim == coin)
                {
                    return true;
                }
            }

            return false;
        }

        private bool CanGreet(RobotSocial other, float now)
        {
            return (Partner == null || Partner == other)
                && (!_lastGreeted.TryGetValue(other, out var last) || now - last >= _cooldownSeconds);
        }
    }
}

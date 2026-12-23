namespace HtnGraph.Native
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Text;

    /// <summary>
    /// Orders feasible methods by scores declared per method ID (the C# core's
    /// <c>DeclaredHeuristicStrategy</c>) in the native core: unscored methods score 0, ties keep port
    /// order, a NaN score throws. One ordering call at a time.
    /// </summary>
    public sealed class NativeDeclaredHeuristicStrategy : NativeStrategy
    {
        /// <summary>Score given to a method without a declared score.</summary>
        public const double UnscoredValue = 0.0;

        private readonly List<GCHandle> _registrations = new List<GCHandle>();

        /// <summary>Creates the strategy from scores keyed by method ID; the dictionary is copied.</summary>
        /// <param name="scores">Scores by method ID.</param>
        /// <exception cref="ArgumentNullException"><paramref name="scores"/> or one of its values is null.</exception>
        /// <exception cref="OutOfMemoryException">The native side could not allocate it.</exception>
        public NativeDeclaredHeuristicStrategy(IReadOnlyDictionary<string, NativeMethodScore> scores)
            : base(HtnNative.StrategyCreateDeclaredHeuristic())
        {
            try
            {
                if (scores == null)
                {
                    throw new ArgumentNullException(nameof(scores));
                }

                foreach (var entry in scores)
                {
                    Add(entry.Key, entry.Value ?? throw new ArgumentNullException(nameof(scores), "Score of method '" + entry.Key + "' is null."));
                }

                var ids = new string[HtnNative.HeuristicScoredCount(Handle)];
                for (var i = 0; i < ids.Length; i++)
                {
                    var index = i;
                    ids[i] = NativeValues.ReadText((byte[] buffer, int capacity, out int length)
                        => HtnNative.HeuristicScoredIdUtf8(Handle, index, buffer, capacity, out length));
                }

                ScoredMethodIds = ids;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>IDs of the methods that have a declared score, in declaration order.</summary>
        public IReadOnlyCollection<string> ScoredMethodIds { get; }

        /// <summary>The scores of the last ordering call, one per method in returned order (the debugger's values).</summary>
        public IReadOnlyList<double> LastScores => ReadValues((handle, buffer, capacity) =>
        {
            var status = HtnNative.StrategyLastScores(handle, buffer, capacity, out var count);
            return (status, count);
        });

        /// <summary>Returns the scored IDs that match no method of <paramref name="domain"/>, sorted ordinally.</summary>
        /// <param name="domain">The domain to check against; built if it is not yet.</param>
        /// <returns>The unknown IDs.</returns>
        /// <exception cref="ArgumentNullException">domain is null.</exception>
        public IReadOnlyList<string> FindUnknownMethodIds(NativeDomain domain)
        {
            if (domain == null)
            {
                throw new ArgumentNullException(nameof(domain));
            }

            var native = domain.Built();
            var buffer = new byte[0];
            int status;
            int length;
            int count;
            while ((status = HtnNative.HeuristicFindUnknownMethodIds(Handle, native, buffer, buffer.Length, out length, out count)) == (int)HtnNativeStatus.Capacity)
            {
                buffer = new byte[length];
            }

            ThrowIfFailed(status);
            var ids = new List<string>(count);
            var start = 0;
            for (var i = 0; i < length; i++)
            {
                if (buffer[i] == 0)
                {
                    ids.Add(Encoding.UTF8.GetString(buffer, start, i - start));
                    start = i + 1;
                }
            }

            return ids;
        }

        /// <inheritdoc/>
        private protected override void ReleaseRegistrations()
        {
            foreach (var registration in _registrations)
            {
                registration.Free();
            }

            _registrations.Clear();
        }

        private void Add(string methodId, NativeMethodScore score)
        {
            var id = NativeValues.Utf8(methodId);
            switch (score.Kind)
            {
                case NativeMethodScoreKind.Constant:
                    ThrowIfFailed(HtnNative.HeuristicAddConstant(Handle, id, score.Value));
                    break;
                case NativeMethodScoreKind.Key:
                    ThrowIfFailed(HtnNative.HeuristicAddKey(Handle, id, NativeValues.Utf8(score.Key)));
                    break;
                default:
                    var registration = GCHandle.Alloc(new ScoreRegistration(score.Score));
                    _registrations.Add(registration);
                    ThrowIfFailed(HtnNative.HeuristicAddCallback(Handle, id, StrategyCallbacks.ScorePointer, GCHandle.ToIntPtr(registration)));
                    break;
            }
        }
    }
}

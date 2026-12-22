namespace HtnGraph.Unity
{
    using System;

    /// <summary>Constant score of one method, edited in the inspector.</summary>
    [Serializable]
    public struct MethodScoreEntry
    {
        /// <summary>Method id, for example "collect.nearest".</summary>
        public string MethodId;

        /// <summary>Constant score; lower is tried first.</summary>
        public double Score;
    }
}

namespace HtnGraph.Hddl
{
    using HtnGraph.Effects;

    /// <summary>Import settings.</summary>
    public sealed class HddlImportOptions
    {
        /// <summary>Creates the settings.</summary>
        /// <param name="defaultEffectType">Type given to imported effect sets that no structured comment restores.</param>
        /// <param name="readStructuredComments">Use "; @htn" comments to restore lost data.</param>
        public HddlImportOptions(EffectType defaultEffectType = EffectType.PlanOnly, bool readStructuredComments = true)
        {
            DefaultEffectType = defaultEffectType;
            ReadStructuredComments = readStructuredComments;
        }

        /// <summary>Type given to imported effect sets that no structured comment restores.</summary>
        public EffectType DefaultEffectType { get; }

        /// <summary>Whether "; @htn" comments restore lost data.</summary>
        public bool ReadStructuredComments { get; }
    }
}

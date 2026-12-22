namespace HtnGraph.Hddl
{
    /// <summary>Export settings.</summary>
    public sealed class HddlExportOptions
    {
        /// <summary>Creates settings.</summary>
        /// <param name="writeStructuredComments">Write "; @htn" comments that let the plugin's importer restore lost data.</param>
        public HddlExportOptions(bool writeStructuredComments = true)
        {
            WriteStructuredComments = writeStructuredComments;
        }

        /// <summary>Whether "; @htn" comments are written.</summary>
        public bool WriteStructuredComments { get; }
    }
}

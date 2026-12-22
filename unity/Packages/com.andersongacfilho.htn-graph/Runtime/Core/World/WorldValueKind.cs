namespace HtnGraph.World
{
    /// <summary>Kind of a world value.</summary>
    public enum WorldValueKind
    {
        /// <summary>Boolean; never treated as a number.</summary>
        Bool,

        /// <summary>64-bit signed integer.</summary>
        Int,

        /// <summary>IEEE 754 double.</summary>
        Float,

        /// <summary>Non-null string, compared ordinally.</summary>
        String,
    }
}

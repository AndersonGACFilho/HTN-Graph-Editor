namespace HtnGraph.Hddl
{
    /// <summary>Kind of an HDDL token.</summary>
    internal enum HddlTokenKind
    {
        Open,
        Close,
        Atom,
        Comment,
    }

    /// <summary>One token: its text (atoms lower case, comments verbatim) and 1-based position.</summary>
    internal readonly struct HddlToken
    {
        public HddlToken(HddlTokenKind kind, string text, int line, int column, int offset)
        {
            Kind = kind;
            Text = text;
            Line = line;
            Column = column;
            Offset = offset;
        }

        public HddlTokenKind Kind { get; }

        public string Text { get; }

        public int Line { get; }

        public int Column { get; }

        /// <summary>Index of the first character in the text.</summary>
        public int Offset { get; }
    }
}

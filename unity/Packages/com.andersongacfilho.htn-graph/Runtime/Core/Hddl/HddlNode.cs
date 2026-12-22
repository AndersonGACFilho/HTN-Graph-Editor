namespace HtnGraph.Hddl
{
    using System.Collections.Generic;

    /// <summary>An S-expression: an atom or a list, with its position and the comment right before a list.</summary>
    internal sealed class HddlNode
    {
        public HddlNode(string atom, int line, int column, int start)
        {
            Atom = atom;
            Line = line;
            Column = column;
            Start = start;
            End = start + atom.Length - 1;
        }

        public HddlNode(int line, int column, int start, string comment)
        {
            Children = new List<HddlNode>();
            Line = line;
            Column = column;
            Start = start;
            Comment = comment;
        }

        /// <summary>The atom, lower case; null for a list.</summary>
        public string Atom { get; }

        /// <summary>The children of a list; null for an atom.</summary>
        public List<HddlNode> Children { get; }

        public bool IsList => Children != null;

        public int Line { get; }

        public int Column { get; }

        /// <summary>Index of the opening parenthesis or of the atom's first character.</summary>
        public int Start { get; }

        /// <summary>Index of the closing parenthesis or of the atom's last character.</summary>
        public int End { get; set; }

        /// <summary>The comment line immediately before this list, or null.</summary>
        public string Comment { get; }

        /// <summary>The first child when it is an atom, otherwise null.</summary>
        public string Head => IsList && Children.Count > 0 && !Children[0].IsList ? Children[0].Atom : null;
    }
}

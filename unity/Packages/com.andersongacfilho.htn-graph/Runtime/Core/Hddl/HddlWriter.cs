namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Text;

    /// <summary>Collects HDDL lines (two-space indentation, LF) and the text of each element for its digest.</summary>
    internal sealed class HddlWriter
    {
        private readonly StringBuilder _text = new StringBuilder();

        public void Line(int indent, string content)
        {
            _text.Append(' ', indent * 2).Append(content).Append('\n');
        }

        /// <summary>Writes an element's lines, the first at <paramref name="indent"/>, the others already indented.</summary>
        public void Element(int indent, IReadOnlyList<string> lines)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                _text.Append(' ', i == 0 ? indent * 2 : 0).Append(lines[i]).Append('\n');
            }
        }

        /// <summary>Appends a closing parenthesis to the last line written.</summary>
        public void CloseLast()
        {
            _text.Length -= 1;
            _text.Append(")\n");
        }

        public override string ToString()
        {
            return _text.ToString();
        }
    }
}

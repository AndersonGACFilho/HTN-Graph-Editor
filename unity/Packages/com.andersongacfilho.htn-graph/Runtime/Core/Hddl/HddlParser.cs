namespace HtnGraph.Hddl
{
    using System.Collections.Generic;

    /// <summary>Builds the S-expression tree of one HDDL definition.</summary>
    internal static class HddlParser
    {
        /// <summary>Parses the tokens into one top-level list.</summary>
        /// <param name="tokens">The tokens.</param>
        /// <param name="error">"line L, column C: problem" when the text is malformed.</param>
        /// <returns>The definition, or null with an error.</returns>
        public static HddlNode Parse(IReadOnlyList<HddlToken> tokens, out string error)
        {
            error = null;
            var stack = new Stack<HddlNode>();
            HddlNode root = null;
            string pendingComment = null;
            foreach (var token in tokens)
            {
                if (token.Kind == HddlTokenKind.Comment)
                {
                    pendingComment = token.Text;
                    continue;
                }

                if (root != null)
                {
                    error = At(token, "unexpected text after the definition");
                    return null;
                }

                switch (token.Kind)
                {
                    case HddlTokenKind.Open:
                        var list = new HddlNode(token.Line, token.Column, token.Offset, pendingComment);
                        if (stack.Count > 0)
                        {
                            stack.Peek().Children.Add(list);
                        }

                        stack.Push(list);
                        break;
                    case HddlTokenKind.Close:
                        if (stack.Count == 0)
                        {
                            error = At(token, "unbalanced parenthesis: unexpected ')'");
                            return null;
                        }

                        var closed = stack.Pop();
                        closed.End = token.Offset;
                        if (stack.Count == 0)
                        {
                            root = closed;
                        }

                        break;
                    default:
                        if (stack.Count == 0)
                        {
                            error = At(token, "expected '(' but found '" + token.Text + "'");
                            return null;
                        }

                        stack.Peek().Children.Add(new HddlNode(token.Text, token.Line, token.Column, token.Offset));
                        break;
                }

                pendingComment = null;
            }

            if (stack.Count > 0)
            {
                var open = stack.Peek();
                error = "line " + open.Line + ", column " + open.Column + ": unbalanced parenthesis: this '(' is never closed";
                return null;
            }

            if (root == null)
            {
                error = "line 1, column 1: the text holds no definition";
            }

            return root;
        }

        private static string At(HddlToken token, string problem)
        {
            return "line " + token.Line + ", column " + token.Column + ": " + problem;
        }
    }
}

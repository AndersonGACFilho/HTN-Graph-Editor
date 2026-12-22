namespace HtnGraph.Hddl
{
    using System.Collections.Generic;
    using System.Globalization;

    /// <summary>Splits HDDL text (LF line endings) into parentheses, atoms and comments.</summary>
    internal static class HddlTokenizer
    {
        public static List<HddlToken> Tokenize(string text)
        {
            var tokens = new List<HddlToken>();
            var line = 1;
            var column = 1;
            var i = 0;
            while (i < text.Length)
            {
                var character = text[i];
                if (character == '\n')
                {
                    line++;
                    column = 1;
                    i++;
                }
                else if (char.IsWhiteSpace(character))
                {
                    column++;
                    i++;
                }
                else if (character == '(' || character == ')')
                {
                    tokens.Add(new HddlToken(character == '(' ? HddlTokenKind.Open : HddlTokenKind.Close, character.ToString(), line, column, i));
                    column++;
                    i++;
                }
                else if (character == ';')
                {
                    var end = text.IndexOf('\n', i);
                    end = end < 0 ? text.Length : end;
                    tokens.Add(new HddlToken(HddlTokenKind.Comment, text.Substring(i, end - i), line, column, i));
                    column += end - i;
                    i = end;
                }
                else
                {
                    var start = i;
                    while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '(' && text[i] != ')' && text[i] != ';')
                    {
                        i++;
                    }

                    tokens.Add(new HddlToken(HddlTokenKind.Atom, text.Substring(start, i - start).ToLower(CultureInfo.InvariantCulture), line, column, start));
                    column += i - start;
                }
            }

            return tokens;
        }
    }
}

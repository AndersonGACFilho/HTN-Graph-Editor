namespace HtnGraph.Hddl
{
    using System.Security.Cryptography;
    using System.Text;

    /// <summary>Lowercase hex SHA-256 of an element's S-expression exactly as written (rule 8).</summary>
    internal static class HddlElementDigest
    {
        public static string Of(string expression)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(expression));
                var text = new StringBuilder(hash.Length * 2);
                foreach (var b in hash)
                {
                    text.Append(b.ToString("x2"));
                }

                return text.ToString();
            }
        }
    }
}

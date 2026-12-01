using System.Text.RegularExpressions;

namespace ForestRegrowth.Core
{
    /// <summary>Matches block codes against config patterns like "game:soil-*". No domain means "game".</summary>
    public static class Wildcard
    {
        public static bool Match(string pattern, string domain, string path)
        {
            if (string.IsNullOrEmpty(pattern)) return false;
            string pd = "game", pp = pattern;
            int colon = pattern.IndexOf(':');
            if (colon >= 0) { pd = pattern.Substring(0, colon); pp = pattern.Substring(colon + 1); }
            return Glob(pd, domain ?? "game") && Glob(pp, path ?? "");
        }

        public static bool MatchAny(string[] patterns, string domain, string path)
        {
            if (patterns == null) return false;
            foreach (var p in patterns) if (Match(p, domain, path)) return true;
            return false;
        }

        static bool Glob(string pattern, string text)
        {
            if (pattern == "*") return true;
            if (!pattern.Contains("*")) return string.Equals(pattern, text, System.StringComparison.OrdinalIgnoreCase);
            return Regex.IsMatch(text, "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase);
        }
    }
}

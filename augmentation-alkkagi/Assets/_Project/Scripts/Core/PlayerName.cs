namespace Alkkagi.Core
{
    /// <summary>Nickname rules (docs/GDD.md §2.2): 1-10 characters after trimming, duplicates allowed.</summary>
    public static class PlayerName
    {
        public const int MaxLength = 10;

        /// <summary>Trims the input; false if nothing is left or it is too long.</summary>
        public static bool TryNormalize(string raw, out string name)
        {
            name = raw?.Trim() ?? string.Empty;
            return name.Length > 0 && name.Length <= MaxLength;
        }

        /// <summary>For names arriving over the network: trim and cut to length, or use the fallback if empty.</summary>
        public static string Sanitize(string raw, string fallback)
        {
            string name = raw?.Trim() ?? string.Empty;
            if (name.Length > MaxLength) name = name.Substring(0, MaxLength);
            return name.Length > 0 ? name : fallback;
        }
    }
}

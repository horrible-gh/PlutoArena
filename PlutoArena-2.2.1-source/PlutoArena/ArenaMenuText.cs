using System;
using System.Collections.Generic;
using System.Linq;

namespace PlutoArena
{
    /// <summary>
    /// Text-only menu decisions, shared with the regression checks in
    /// tests/MenuRegression. Contributed with the post-game rematch fix
    /// (empty LAN games list read as "Game speed" + "Map" by OCR).
    /// </summary>
    internal static class ArenaMenuText
    {
        public static string Normalize(string s) => new string(s
            .ToLowerInvariant()
            .Select(c => c is '\\' or '|' ? 'l' : c)
            .Where(char.IsLetterOrDigit)
            .Select(c => c switch { '0' => 'o', '1' => 'l', 'i' => 'l', '5' => 's', _ => c })
            .ToArray());

        public static bool HasProfile(IEnumerable<string> lines, string profile)
        {
            string wanted = Normalize(profile);
            return wanted.Length > 0 && lines.Any(line => Normalize(line) == wanted);
        }

        public static bool IsLanGamesList(IEnumerable<string> lines)
        {
            string[] text = lines.Select(Normalize).ToArray();
            bool Has(string label) => text.Any(t => t.Contains(Normalize(label)));

            // A popup or another menu must not count as a successful return.
            if (new[] { "network error", "storm error", "name already exists",
                        "Elapsed Time", "Save Replay", "Suggested Players", "Tileset" }.Any(Has))
                return false;

            // These labels are present even when the LAN game list is empty.
            if (new[] { "Create Game", "Game Title", "Map Size" }.Any(Has))
                return true;

            // Actual failing log: "Game speed%" and a separate "Map" survived
            // OCR, while "Create Game", "Game Title", and "Map Size" did not.
            return Has("Game Speed") &&
                   text.Any(t => t == "map" || t.StartsWith(Normalize("Map Name")) ||
                                             t.StartsWith(Normalize("Map Si")));
        }
    }
}

#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Linq;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // KLUCZE SARNEG: słowa z 10 różnymi literami, losowanie bez powtórzeń i polskie litery bez ogonków
    // =========================================================================
    internal static class SarnegDictionaryService
    {
        private static readonly Random Rng = new Random();
        private static int _lastWordIndex = -1;

        public static readonly string[] AttachedSarnegWordsList = new string[]
        {
            "absolutnie", "dostaniemy", "dwukrotnie", "faktycznie", "informacje",
            "instrukcje", "miasteczko", "miasteczku", "najgorszym", "najlepszym",
            "obrzydliwe", "obserwacji", "pierwszych", "podejrzany", "porucznika",
            "potwierdza", "prowadzimy", "prysznicem", "przeciwnym", "przedmioty",
            "przekonamy", "przyjaciel", "przystanek", "publicznej", "spodziewam",
            "sprawdzimy", "stworzenia", "stypendium", "szacunkiem", "tajemniczy",
            "trzymajcie", "utrzymanie", "zachodniej", "zostaniemy",
            "aftershock", "algorithms", "artichokes", "background", "bankruptcy",
            "beachfront", "benchmarks", "binoculars", "birthplace", "blacksmith",
            "blockheads", "blueprints", "boyfriends", "breakdowns", "campground",
            "compatible", "complaints", "cornfields", "decorating", "downstream",
            "earthlings", "exhausting", "flavorings", "flowcharts", "fruitcakes",
            "harvesting", "headstrong", "hyperlinks", "hypocrites", "importance",
            "journalism", "journalist", "lifeguards", "lumberjack", "manuscript",
            "matchboxes", "methodical", "microwaves", "misfortune", "nightclubs",
            "nightmares", "overtaking", "paintbrush", "pathfinder", "playground",
            "playthings", "podcasting", "precaution", "previously", "productive",
            "profitable", "purchasing", "regulation", "scheduling", "scrambling",
            "smartphone", "soundtrack", "stampeding", "stockpiled", "superwoman",
            "tambourine", "timberland", "trampoline", "truckloads", "wanderlust",
            "workplaces"
        };

        public static string NormalizePolishChars(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            return input.ToUpperInvariant()
                .Replace('Ą', 'A').Replace('Ć', 'C').Replace('Ę', 'E')
                .Replace('Ł', 'L').Replace('Ń', 'N').Replace('Ó', 'O')
                .Replace('Ś', 'S').Replace('Ź', 'Z').Replace('Ż', 'Z');
        }

        public static bool Has10UniqueLetters(string word)
        {
            string clean = NormalizePolishChars(word).Trim();
            if (clean.Length != 10) return false;
            return clean.Distinct().Count() == 10 && clean.All(char.IsLetter);
        }

        public static string DrawRandomSarnegWord(string avoidWord = null)
        {
            string[] pool = AttachedSarnegWordsList;
            if (pool.Length == 0) return "PRZEDMIOTY";

            for (int attempt = 0; attempt < 12; attempt++)
            {
                int idx = Rng.Next(pool.Length);
                if (pool.Length > 1 && idx == _lastWordIndex)
                {
                    idx = (idx + 1) % pool.Length;
                }
                _lastWordIndex = idx;
                string candidate = NormalizePolishChars(pool[idx]);
                if (string.IsNullOrEmpty(avoidWord) || !string.Equals(candidate, NormalizePolishChars(avoidWord), StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
            return NormalizePolishChars(pool[Rng.Next(pool.Length)]);
        }

    }
}

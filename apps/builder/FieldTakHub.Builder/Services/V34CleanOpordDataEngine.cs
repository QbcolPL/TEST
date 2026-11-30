#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // PRZEJŚCIE NA EKRAN ROZKAZU Z PASKA BOCZNEGO I NAZWY STRON Z GENERATORA PACZEK
    //    (dawna nazwa klasy — używa jej pasek boczny)
    // =========================================================================
    public static class V34CleanOpordDataEngine
    {
        /// <summary>
        /// Po przejściu do modułu OPORD ekran odczytuje na nowo strony, ich kanały i obszar AO z mapy. Dawniej w tym miejscu
        /// Builder dopisywał po cichu kanały i współrzędne tylko do aktywnego dnia aktywnej strony.
        /// </summary>
        public static void OnSwitchedToOpordTab(Window win, string modeKey)
        {
            if (string.IsNullOrWhiteSpace(modeKey) || !modeKey.Contains("OPORD", StringComparison.OrdinalIgnoreCase))
                return;

            var w = win ?? Application.Current?.MainWindow;
            w?.Dispatcher.BeginInvoke(new Action(OpordView.Refresh), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        public static bool IsGarbageFactionName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            string s = name.Trim();
            return s.Equals("PLI", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("GeoChat", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("TAK", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("Auto", StringComparison.OrdinalIgnoreCase) ||
                   s.StartsWith("☑️", StringComparison.OrdinalIgnoreCase);
        }

        public static List<string> GetCleanFactionNames(Window win)
        {
            var factions = V34CleanFtakAndFactionEngine.RefreshCachedFactions(win ?? Application.Current?.MainWindow, null);
            var names = factions
                .Select(f => f.FactionName)
                .Where(n => !IsGarbageFactionName(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (names.Count == 0)
            {
                names.Add("ORGA");
                names.Add("STRONA-2");
            }
            return names;
        }
    }
}

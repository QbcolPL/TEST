using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Windows;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Rozkaz strony przez Wi-Fi (etap 2 modułu OPORD) na serwerze paczek tego komputera:
    /// http://&lt;IP&gt;:8766/opord/&lt;token strony&gt;.html (przeglądarka) i .json (telefon). Token jest ten sam co w adresie
    /// paczki strony, więc rozkaz dostaje ten, kto dostał kod tej strony. Do etapu 2 ekran rozkazu miał własny serwer
    /// :8769 z nazwą strony w adresie — każdy w tej samej sieci pobierał rozkaz przeciwnika, wpisując jego nazwę.
    /// </summary>
    internal static class OpordWifi
    {
        private static readonly ConcurrentDictionary<string, int> Downloads = new ConcurrentDictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Strona o tym tokenie w bieżącym projekcie (wątek interfejsu). Szuka po tokenie, nie po nazwie: zmiana nazwy
        /// strony nie psuje kodu, a „🔄 Nowy adres” w oknie „Rozdaj paczkę” od razu unieważnia stary. Ten sam token
        /// u dwóch stron (np. po ręcznej edycji pliku projektu) — żadna z nich.
        /// </summary>
        internal static FactionProfileModel? SideForToken(string? token)
        {
            if (!LanShareTokens.IsWellFormed(token)) return null;
            var matches = TacticalConfigPanel.GetInternalFactionsList()
                .Where(f => f != null && !string.IsNullOrWhiteSpace(f.Name) && string.Equals(f.LanToken, token, StringComparison.Ordinal))
                .Take(2)
                .ToList();
            return matches.Count == 1 ? matches[0] : null;
        }

        /// <summary>
        /// Odpowiedź serwera na „/opord/&lt;token&gt;.html|.json”: rozkaz do wysłania (OpordExport — te same dni ✓ co wydruk
        /// i paczka), budowany w wątku interfejsu, bo czyta strony, mapę i nazwę wydarzenia. Null — nieznany token (404).
        /// </summary>
        internal static (byte[] Body, string ContentType)? Payload(Window? win, string token, bool asJson)
        {
            (byte[] Body, string ContentType)? Build()
            {
                var side = SideForToken(token);
                if (side == null) return null;
                string name = side.Name.Trim();
                var prepared = OpordExport.Prepare(win ?? Application.Current?.MainWindow, name);
                byte[] body = Encoding.UTF8.GetBytes(asJson ? OpordExport.Json(prepared) : OpordExport.Html(name, prepared));
                Downloads.AddOrUpdate(name, 1, (_, n) => n + 1);
                return (body, asJson ? "application/json; charset=utf-8" : "text/html; charset=utf-8");
            }

            var dispatcher = Application.Current?.Dispatcher;
            return dispatcher == null || dispatcher.CheckAccess()
                ? Build()
                : dispatcher.Invoke<(byte[] Body, string ContentType)?>(Build);
        }

        /// <summary>Pobrania rozkazu strony przez Wi-Fi od uruchomienia Buildera (okno „Udostępnij przez Wi-Fi”).</summary>
        internal static int DownloadCount(string? side) =>
            !string.IsNullOrWhiteSpace(side) && Downloads.TryGetValue(side.Trim(), out int n) ? n : 0;
    }
}

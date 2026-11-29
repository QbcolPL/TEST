#pragma warning disable CS8600, CS8602, CS8604, CS8625
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    /// <summary>Kod QR na plakacie: treść kodu i podpis pod nim.</summary>
    internal sealed record PosterQrCode(string Payload, string Caption);

    /// <summary>
    /// Plakat A4 strony (PNG 1240×1754 — A4 przy 150 dpi) z kodem z chmury, kodem Wi-Fi albo bez kodu paczki (etap 2).
    /// Wcześniej przycisk „Plakat + QR” budował przy tym starą paczkę v2.4 pod tą samą nazwą co paczka strony,
    /// czyli podmieniał ją, a kod na plakacie (ftak://provision bez adresu) niczego nie pobierał.
    /// </summary>
    internal static class FactionPoster
    {
        public const int Width = 1240;
        public const int Height = 1754;
        private const double TextLeft = 100;
        private const double TextWidth = Width - 200;

        public static string FileNameFor(string eventName, string factionName) =>
            "Plakat_A4_" + TacticalConfigPanel.SanitizeFileName(eventName) + "_" + TacticalConfigPanel.SanitizeFileName(factionName).ToUpperInvariant() + ".png";

        /// <param name="mode">Wybór z <see cref="PosterQrModeSpec"/> — od niego zależy instrukcja na plakacie.</param>
        /// <param name="qr">Null dla plakatu bez kodu paczki.</param>
        /// <param name="wifiName">Nazwa sieci z kodu Wi-Fi (do instrukcji), null bez sieci w kodzie.</param>
        /// <param name="signatureFingerprint">Odcisk klucza, którym podpisano paczkę strony (stopka plakatu); null — paczka bez podpisu.</param>
        public static void SavePng(string outputPath, string eventName, FactionProfileModel fac, string mode, PosterQrCode qr, string wifiName,
            string signatureFingerprint, bool english)
        {
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
                Draw(dc, eventName ?? "", fac, qr == null ? PosterQrModeSpec.None : mode, qr, wifiName, signatureFingerprint, english);
            var rtb = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var outStream = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            encoder.Save(outStream);
        }

        /// <summary>Sam kod QR (PNG 520×520) — do wysłania w komunikatorze albo wklejenia do dokumentu.</summary>
        public static void SaveQrPng(string outputPath, string payload)
        {
            const int size = 520;
            var visual = new DrawingVisual();
            using (DrawingContext dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, size, size));
                QrService.DrawQr(dc, payload ?? "", 35, 35, size - 70);
            }
            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write);
            encoder.Save(fs);
        }

        private static void Draw(DrawingContext dc, string eventName, FactionProfileModel fac, string mode, PosterQrCode qr, string wifiName,
            string signatureFingerprint, bool english)
        {
            Brush accent = TacticalConfigPanel.BrushAccent;
            Brush facBrush = TacticalConfigPanel.BrushFromHex(fac.ColorHex, Color.FromRgb(38, 132, 255));
            dc.DrawRectangle(TacticalConfigPanel.BrushCardBg, null, new Rect(0, 0, Width, Height));
            dc.DrawRoundedRectangle(null, new Pen(accent, 4), new Rect(28, 28, Width - 56, Height - 56), 18, 18);

            // Stopka z kluczem podpisu (etap 4) nad dolną ramką; instrukcja niżej nie może na nią wejść.
            double contentBottom = Height - 46;
            string footer = PackageSignatureSpec.PosterFooter(signatureFingerprint, english);
            if (footer != null)
            {
                FormattedText footerText = Text(footer, 16, TacticalConfigPanel.BrushMutedText, false, TextWidth, TextAlignment.Center);
                double footerY = Height - 28 - 20 - footerText.Height;
                dc.DrawText(footerText, new Point(TextLeft, footerY));
                contentBottom = footerY - 14;
            }

            dc.DrawRoundedRectangle(facBrush, null, new Rect(64, 60, Width - 128, 118), 14, 14);
            DrawFittedLine(dc, english ? "FIELD TAK HUB — FACTION CARD: SETUP AND COMMS" : "FIELD TAK HUB — KARTA STRONY: WDROŻENIE I ŁĄCZNOŚĆ", 22, Brushes.White, 78, true);
            DrawFittedLine(dc, (english ? "OPERATION: " : "OPERACJA: ") + eventName.ToUpperInvariant() + "   •   " +
                               (english ? "FACTION: " : "STRONA: ") + (fac.Name ?? "").ToUpperInvariant(), 32, Brushes.White, 116, true);

            double y = 205;
            var channels = fac.VoiceChannels ?? new List<VoiceChannelModel>();
            string sosPhone = (fac.EmergencyPhone ?? "").Trim();

            if (qr != null)
            {
                double box = (fac.PosterShowRadioTable && fac.PosterShowSteps) ? 450 : 540;
                double boxX = (Width - box) / 2.0;
                dc.DrawRoundedRectangle(Brushes.White, new Pen(accent, 4), new Rect(boxX, y, box, box), 16, 16);
                QrService.DrawQr(dc, qr.Payload, boxX + 36, y + 36, box - 72);
                y += box + 14;
                if (!string.IsNullOrWhiteSpace(qr.Caption))
                {
                    FormattedText caption = Text(qr.Caption, 19, accent, true, TextWidth, TextAlignment.Center);
                    dc.DrawText(caption, new Point(TextLeft, y));
                    y += caption.Height;
                }
                y += 22;
            }

            if (fac.PosterShowTechParams)
            {
                string channelName = ChannelNameSpec.Effective(fac.ChannelName);
                FormattedText line1 = Text((english ? "MESHTASTIC CHANNEL: " : "KANAŁ MESHTASTIC: ") + (channelName.Length == 0 ? "—" : channelName),
                    19, accent, true, TextWidth, TextAlignment.Center);
                string params2 = (english ? "LoRa region: " : "Region LoRa: ") + fac.LoraRegion + " (" + fac.LoraModemPreset + ")   |   " +
                                 (english ? "Hops: " : "Skoki: ") + fac.HopLimit.ToString(CultureInfo.InvariantCulture);
                if (!string.IsNullOrWhiteSpace(fac.OtsHost))
                    params2 += "   |   " + (english ? "TAK server: " : "Serwer TAK: ") + fac.OtsHost.Trim();
                FormattedText line2 = Text(params2, 17, Brushes.White, false, TextWidth, TextAlignment.Center);
                double h = 16 + line1.Height + 8 + line2.Height + 16;
                dc.DrawRoundedRectangle(TacticalConfigPanel.BrushItemBg, new Pen(TacticalConfigPanel.BrushTileBorder, 2), new Rect(64, y, Width - 128, h), 10, 10);
                dc.DrawText(line1, new Point(TextLeft, y + 16));
                dc.DrawText(line2, new Point(TextLeft, y + 16 + line1.Height + 8));
                y += h + 22;
            }

            // Tabela tylko z prawdziwymi kanałami strony, pasek SOS tylko z wpisanym numerem (etap 1).
            bool radioTableShown = fac.PosterShowRadioTable && channels.Count > 0;
            if (fac.PosterShowRadioTable && (channels.Count > 0 || sosPhone.Length > 0))
                y = DrawRadioTable(dc, fac, channels, sosPhone, y, english) + 22;

            if (fac.PosterShowSteps)
            {
                FormattedText title = Text(english ? "⚡ HOW TO JOIN IN 3 STEPS (FIELD TAK HUB FOR ANDROID)" : "⚡ JAK DOŁĄCZYĆ W 3 KROKACH (FIELD TAK HUB NA ANDROIDA)",
                    20, accent, true, TextWidth, TextAlignment.Center);
                var steps = PosterTextSpec.Steps(mode, radioTableShown, wifiName, english)
                    .Select(s => Text(s, 17, Brushes.White, false, Width - 192 - 32, TextAlignment.Left))
                    .ToList();
                double h = 14 + title.Height + 14 + steps.Sum(s => s.Height + 10) + 6;
                if (y + h <= contentBottom)
                {
                    dc.DrawRoundedRectangle(TacticalConfigPanel.BrushInputBg, new Pen(TacticalConfigPanel.BrushTileBorder, 2), new Rect(64, y, Width - 128, h), 12, 12);
                    dc.DrawText(title, new Point(TextLeft, y + 14));
                    double sy = y + 14 + title.Height + 14;
                    foreach (FormattedText step in steps)
                    {
                        dc.DrawText(step, new Point(96, sy));
                        sy += step.Height + 10;
                    }
                }
            }
        }

        private static double DrawRadioTable(DrawingContext dc, FactionProfileModel fac, List<VoiceChannelModel> channels, string sosPhone, double y, bool english)
        {
            Brush accent = TacticalConfigPanel.BrushAccent;
            int rowCount = Math.Min(channels.Count, 8);
            const double rowH = 44;
            double sosH = sosPhone.Length > 0 ? 54 : 6;
            double tableH = 54 + (rowCount > 0 ? 42 : 0) + (rowCount * rowH) + sosH;

            dc.DrawRoundedRectangle(TacticalConfigPanel.BrushItemBg, new Pen(accent, 2.5), new Rect(64, y, Width - 128, tableH), 12, 12);
            DrawFittedLine(dc, (english ? "📻 VOICE RADIO CHANNELS (PMR / VHF / UHF / DMR) — " : "📻 KANAŁY GŁOSOWE (PMR / VHF / UHF / DMR) — ") + (fac.Name ?? "").ToUpperInvariant(),
                21, accent, y + 14, true);

            double hdrY = y + 52;
            if (rowCount > 0)
            {
                dc.DrawRectangle(TacticalConfigPanel.BrushInputBg, null, new Rect(84, hdrY, Width - 168, 38));
                TacticalConfigPanel.DrawLeftText(dc, english ? "ROLE / CHANNEL" : "ROLA / KANAŁ", 16, TacticalConfigPanel.BrushMutedText, 104, hdrY + 8, true);
                TacticalConfigPanel.DrawLeftText(dc, english ? "BAND" : "PASMO", 16, TacticalConfigPanel.BrushMutedText, 430, hdrY + 8, true);
                TacticalConfigPanel.DrawLeftText(dc, english ? "FREQUENCY / CHANNEL" : "CZĘSTOTLIWOŚĆ / KANAŁ", 16, TacticalConfigPanel.BrushMutedText, 575, hdrY + 8, true);
                TacticalConfigPanel.DrawLeftText(dc, english ? "CTCSS / DCS / DMR TG" : "TON CTCSS / DCS / DMR TG", 16, TacticalConfigPanel.BrushMutedText, 880, hdrY + 8, true);
            }

            double rowY = rowCount > 0 ? hdrY + 40 : hdrY - 2;
            for (int i = 0; i < rowCount; i++)
            {
                VoiceChannelModel ch = channels[i];
                if (i % 2 == 1)
                    dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(90, 8, 19, 22)), null, new Rect(84, rowY, Width - 168, rowH));
                TacticalConfigPanel.DrawLeftText(dc, ch.RoleName, 18, Brushes.White, 104, rowY + 10, true);
                TacticalConfigPanel.DrawLeftText(dc, ch.BandType, 17, accent, 430, rowY + 10, true);
                TacticalConfigPanel.DrawLeftText(dc, ch.FreqMhz, 18, Brushes.White, 575, rowY + 10, true);
                TacticalConfigPanel.DrawLeftText(dc, ch.ToneOrCode, 17, Brushes.White, 880, rowY + 10, false);
                rowY += rowH;
            }

            if (sosPhone.Length > 0)
            {
                dc.DrawRoundedRectangle(TacticalConfigPanel.BrushRedMinus, null, new Rect(84, rowY + 6, Width - 168, 40), 6, 6);
                DrawFittedLine(dc, (english ? "🚨 EMERGENCY NUMBER (ORGA / MEDIC):  " : "🚨 NUMER ALARMOWY (ORGA / MEDYK):  ") + sosPhone, 19, Brushes.White, rowY + 14, true);
            }

            return y + tableH;
        }

        /// <summary>Jedna linia na środku plakatu; długi tekst (np. nazwa strony) dostaje mniejszą czcionkę zamiast wyjść poza kartę.</summary>
        private static void DrawFittedLine(DrawingContext dc, string text, double fontSize, Brush brush, double y, bool bold)
        {
            double size = fontSize;
            FormattedText ft = Text(text, size, brush, bold, double.NaN, TextAlignment.Left);
            while (ft.Width > TextWidth + 40 && size > 12)
            {
                size -= 1;
                ft = Text(text, size, brush, bold, double.NaN, TextAlignment.Left);
            }
            dc.DrawText(ft, new Point((Width - ft.Width) / 2.0, y));
        }

        private static FormattedText Text(string text, double size, Brush brush, bool bold, double maxWidth, TextAlignment alignment)
        {
            var face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
            var ft = new FormattedText(text ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, 1.0)
            {
                TextAlignment = alignment
            };
            if (!double.IsNaN(maxWidth)) ft.MaxTextWidth = maxWidth;
            return ft;
        }
    }
}

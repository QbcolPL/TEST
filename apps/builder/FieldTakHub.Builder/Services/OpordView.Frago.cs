using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// „📣 Wydaj FRAGO” na ekranie rozkazu (paczka 2.2). Builder porównuje rozkaz strony z ostatnio wydanym (kopia w projekcie),
    /// pokazuje listę zmian i pyta o jedno zdanie dla graczy. Wydane FRAGO dostaje kolejny numer i godzinę, trafia do rozkazu
    /// strony (opord.json, wydruk A4, Discord) i staje się nowym wydanym rozkazem. Kod „Rozkaz przez Wi-Fi” od razu wydaje
    /// nową wersję, a paczka strony staje się nieaktualna, bo zmienia się znacznik rozkazu.
    /// </summary>
    internal static partial class OpordView
    {
        private static TextBlock? _fragoText;

        private static readonly SolidColorBrush FragoBrush = CreateFragoBrush();

        private static SolidColorBrush CreateFragoBrush()
        {
            var brush = new SolidColorBrush(Color.FromRgb(245, 176, 65));
            brush.Freeze();
            return brush;
        }

        private static string FragoCaption => T("FRAGO — zmiana rozkazu", "FRAGO — order change");

        private static Button FragoButton()
        {
            var button = Button("SecondaryButton", "📣 " + T("Wydaj FRAGO", "Issue FRAGO"),
                T("Zmiana rozkazu w trakcie gry: Builder porównuje rozkaz tej strony z ostatnio wydanym, nadaje numer i godzinę. Telefon z Field TAK Hub 1.2.0 pokazuje, co się zmieniło.",
                  "An order change during the game: Builder compares this side's order with the last issued one and gives it a number and time. A phone with Field TAK Hub 1.2.0 shows what changed."));
            button.Padding = new Thickness(12, 7, 12, 7);
            button.Margin = new Thickness(0, 0, 6, 4);
            button.Click += (s, e) => IssueFrago();
            return button;
        }

        /// <summary>„📣 FRAGO nr 2 · 14.02.2027 13:20” obok przycisków rozkazu; strona bez FRAGO — napis ukryty.</summary>
        private static void UpdateFragoText()
        {
            if (_fragoText == null) return;
            var frago = Model.Frago;
            bool any = frago != null && frago.Number > 0;
            _fragoText.Text = frago != null && any ? "📣 " + OpordFrago.Title(frago, En) : "";
            _fragoText.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private static void IssueFrago()
        {
            string side = Side;
            JsonObject current;
            try
            {
                current = OpordFrago.Snapshot(OpordExport.Prepare(_win, side), OpordExport.Side(side));
            }
            catch (Exception ex)
            {
                MessageBox.Show(_win, T("Nie udało się przygotować rozkazu do porównania: ", "Could not prepare the order for comparison: ") + ex.Message,
                    FragoCaption, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var issued = OpordProjectStore.IssuedSnapshot(side);
            if (issued == null)
            {
                var answer = MessageBox.Show(_win,
                    T("Builder nie zna jeszcze wydanego rozkazu strony ", "Builder does not know the issued order of ") + side +
                    T(". Zapamiętuje go przy budowie paczki strony.\n\nZapamiętać bieżący rozkaz jako wydany? Zmiany od tej chwili pokaże FRAGO nr 1.",
                      " yet. It remembers it when the side's package is built.\n\nRemember the current order as issued? FRAGO no. 1 will show the changes from now on."),
                    FragoCaption, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);
                if (answer != MessageBoxResult.Yes) return;
                OpordProjectStore.SetIssued(side, current);
                Changed();
                return;
            }

            var changes = OpordFrago.Compare(issued, current);
            if (changes.Count == 0)
            {
                MessageBox.Show(_win,
                    T("Rozkaz strony ", "The order of ") + side +
                    T(" nie zmienił się od ostatniego wydania. Najpierw zmień rozkaz, potem wydaj FRAGO.",
                      " has not changed since it was last issued. Change the order first, then issue a FRAGO."),
                    FragoCaption, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            ShowFragoDialog(side, current, changes);
        }

        private static void ShowFragoDialog(string side, JsonObject current, List<OpordFragoChange> changes)
        {
            var model = Model;
            int number = Math.Max(0, model.Frago?.Number ?? 0) + 1;
            string numberText = (En ? "no. " : "nr ") + number.ToString(System.Globalization.CultureInfo.InvariantCulture);

            var dlg = new Window
            {
                Title = "FRAGO " + numberText + " — " + side,
                Width = 680,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = _win != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Owner = _win,
                Background = TacticalConfigPanel.BrushCardBg,
                Foreground = Brushes.White,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false
            };

            var root = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            root.Children.Add(Label("📣 FRAGO " + numberText + T(" — strona ", " — side ") + side, 15.5, TacticalConfigPanel.BrushAccent, FontWeights.Bold));
            var how = Wrapped(
                T("Zmiany od ostatniego wydania: ", "Changes since the order was last issued: ") + changes.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                T(". Po wydaniu kod „Rozkaz przez Wi-Fi” od razu wydaje nową wersję, paczka strony staje się nieaktualna, a telefon z aplikacją 1.2.0 pokazuje pasek FRAGO i oznacza zmiany.",
                  ". After issuing, the “Order over Wi-Fi” code serves the new version at once, the side's package becomes outdated, and a phone with app 1.2.0 shows the FRAGO bar and marks the changes."),
                12, TacticalConfigPanel.BrushMutedText);
            how.Margin = new Thickness(0, 6, 0, 10);
            root.Children.Add(how);

            var list = new StackPanel();
            foreach (var c in changes)
            {
                string where = c.Day + " · " + OpordFrago.SectionName(c.Section, En) + " — " + OpordFrago.Label(c.Item, En);
                string value = string.IsNullOrEmpty(c.Old) && string.IsNullOrEmpty(c.New)
                    ? T("zmieniona treść", "text changed")
                    : (string.IsNullOrEmpty(c.Old) ? "—" : c.Old) + "  →  " + (string.IsNullOrEmpty(c.New) ? "—" : c.New);
                var line = Wrapped("• " + where + ": " + value, 12, Brushes.White);
                line.Margin = new Thickness(0, 0, 0, 4);
                list.Children.Add(line);
            }
            root.Children.Add(new Border
            {
                BorderBrush = TacticalConfigPanel.BrushCardBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 6),
                Child = new ScrollViewer { MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list }
            });

            var summaryLabel = Label(T("Jedno zdanie dla graczy (pokaże się na górze rozkazu w telefonie)", "One sentence for the players (shown at the top of the order on the phone)"),
                12, TacticalConfigPanel.BrushMutedText, FontWeights.SemiBold);
            summaryLabel.Margin = new Thickness(0, 12, 0, 4);
            root.Children.Add(summaryLabel);
            var summary = new TextBox { Text = OpordFrago.SuggestSummary(changes, En), MaxLength = 160, FontSize = 12.5 };
            if (_win?.TryFindResource("FieldBox") is Style fieldStyle) summary.Style = fieldStyle;
            root.Children.Add(summary);

            var buttons = new DockPanel { Margin = new Thickness(0, 14, 0, 0), LastChildFill = false };
            var issue = Button("AccentButton", "📣 " + T("Wydaj FRAGO ", "Issue FRAGO ") + numberText, null);
            issue.Margin = new Thickness(8, 0, 0, 0);
            var cancel = Button("SecondaryButton", T("Anuluj", "Cancel"), null);
            DockPanel.SetDock(issue, Dock.Right);
            DockPanel.SetDock(cancel, Dock.Right);
            buttons.Children.Add(issue);
            buttons.Children.Add(cancel);

            if (model.Frago != null && model.Frago.Number > 0)
            {
                var restart = Button("LinkButton", T("Nowa gra: zacznij numerację od nowa", "New game: restart the numbering"),
                    T("Kasuje FRAGO tej strony i zapamiętuje bieżący rozkaz jako wydany — np. w projekcie skopiowanym z poprzedniej edycji.",
                      "Clears this side's FRAGO and remembers the current order as issued — e.g. in a project copied from a previous event."));
                DockPanel.SetDock(restart, Dock.Left);
                restart.Click += (s, e) =>
                {
                    var answer = MessageBox.Show(dlg,
                        T("Skasować FRAGO strony ", "Clear the FRAGO of ") + side +
                        T(" i zapamiętać bieżący rozkaz jako wydany? Telefon przestanie pokazywać pasek FRAGO, gdy pobierze nową wersję.",
                          " and remember the current order as issued? A phone stops showing the FRAGO bar once it gets the new version."),
                        FragoCaption, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
                    if (answer != MessageBoxResult.Yes) return;
                    model.Frago = null;
                    OpordProjectStore.SetIssued(side, current);
                    OpordProjectStore.RefreshStamp(model);
                    Changed();
                    UpdateFragoText();
                    dlg.Close();
                };
                buttons.Children.Add(restart);
            }
            root.Children.Add(buttons);

            cancel.Click += (s, e) => dlg.Close();
            issue.Click += (s, e) =>
            {
                model.Frago = OpordFrago.Next(model.Frago, summary.Text, DateTimeOffset.Now, changes);
                OpordProjectStore.SetIssued(side, current);
                OpordProjectStore.RefreshStamp(model);
                Changed();
                UpdateFragoText();
                dlg.Close();
            };

            dlg.Content = root;
            dlg.ShowDialog();
        }
    }
}

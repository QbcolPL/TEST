using System;
using System.IO;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace FieldTakHub.Builder.Services
{
    /// <summary>
    /// Ikony z paczki graficznej Field TAK Hub (Assets/FthTacticalIcons.xaml), w kolorach Buildera.
    /// Słownik wczytuje się przy pierwszej ikonie; gdyby go zabrakło, <see cref="Image"/> zwraca null,
    /// a pasek boczny rysuje dawną ikonę — okno zawsze się otworzy.
    /// </summary>
    internal static class FthIcons
    {
        public const string Emblem = "FthIcon_FthEmblem";
        public const string Packages = "FthIcon_NavPackages";
        public const string Maps = "FthIcon_MgrsGrid";
        public const string Opord = "FthIcon_NavOpord";
        public const string Usb = "FthIcon_UsbBoard";

        public const string DictionaryUri = "pack://application:,,,/FieldTakHub.Builder;component/Assets/FthTacticalIcons.xaml";

        private static ResourceDictionary? _icons;
        private static bool _loaded;

        public static ImageSource? Source(string key)
        {
            if (!_loaded)
            {
                _loaded = true;
                try
                {
                    _icons = new ResourceDictionary { Source = new Uri(DictionaryUri, UriKind.Absolute) };
                }
                catch (Exception ex) when (ex is IOException || ex is XamlParseException || ex is InvalidOperationException ||
                                           ex is NotSupportedException || ex is UriFormatException || ex is ArgumentException)
                {
                    _icons = null;
                }
            }
            return _icons != null && _icons.Contains(key) ? _icons[key] as ImageSource : null;
        }

        /// <summary>Ikona w kwadracie <paramref name="size"/> px albo null, gdy słownika nie ma.</summary>
        public static FrameworkElement? Image(string key, double size)
        {
            var source = Source(key);
            if (source == null) return null;
            return new System.Windows.Controls.Image
            {
                Source = source,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                SnapsToDevicePixels = true
            };
        }
    }
}

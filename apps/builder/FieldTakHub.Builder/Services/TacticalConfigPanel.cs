#pragma warning disable CS0414, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FieldTakHub.Builder.Services.Shell;
using Microsoft.Win32;

namespace FieldTakHub.Builder.Services
{
    public class VoiceChannelModel
    {
        public string RoleName { get; set; } = "Dowodzenie HQ";
        public string BandType { get; set; } = "PMR"; // "PMR", "VHF/UHF", "DMR"
        public string FreqMhz { get; set; } = "CH 1 (446.00625)";
        public string ToneOrCode { get; set; } = "CTCSS 67.0 Hz";
    }

    public class FactionProfileModel
    {
        public override string ToString() => $"{Name}  •  Kanał: {ChannelName} ({LoraRegion} / {LoraModemPreset})";

        public string Name { get; set; } = "BLUFOR";
        public string ColorHex { get; set; } = "#2684FF";
        public string PliStrategy { get; set; } = "Constant";
        public int ConstRateReliable { get; set; } = 0;
        public int ConstRateUnreliable { get; set; } = 1;
        public int DynRateMax { get; set; } = 2;
        public int DynRateMin { get; set; } = 20;
        public int StationaryReliable { get; set; } = 180;
        public int StationaryMesh { get; set; } = 30;
        public int TcpTimeout { get; set; } = 20;
        public bool DispatchCotExternal { get; set; } = true;
        public bool EnableMeshNonStreaming { get; set; } = true;
        public int ValidityHours { get; set; } = 0;

        public string MeshMode { get; set; } = "HYBRID";
        public string DeviceRole { get; set; } = "Auto";
        public string HardwareModel { get; set; } = "generic_meshtastic";
        public string LoraRegion { get; set; } = "EU_868";
        public string LoraModemPreset { get; set; } = "SHORT_FAST";
        public int HopLimit { get; set; } = 3;
        public bool EnablePli { get; set; } = true;
        public bool EnableGeoChat { get; set; } = true;
        public bool EnableOtsRelay { get; set; } = true;
        public bool EnableFileTransfer { get; set; } = false;
        public string ChannelName { get; set; } = "BLUFOR-MESH";
        public string ChannelUrl { get; set; } = "";
        public string Psk { get; set; } = TacticalConfigModel.GenerateRandomBase64Psk();

        public bool GatewayEnabled { get; set; } = false;
        public string GatewayProfile { get; set; } = "generic_meshtastic";
        public string GatewayMode { get; set; } = "ots_mqtt";
        public string GatewayProtocol { get; set; } = "mqtt_tls";
        public int GatewayPort { get; set; } = 8883;
        public string GatewayTopic { get; set; } = "opentakserver";
        public bool SecretsExternal { get; set; } = true;
        public string EnrollmentUri { get; set; } = "";
        public string OtsHost { get; set; } = "";

        // Pusty domyślnie — wcześniej każda strona dostawała zmyślony numer „+48 600 000 000”, drukowany na plakacie jako SOS.
        public string EmergencyPhone { get; set; } = "";
        public List<VoiceChannelModel> VoiceChannels { get; set; } = new List<VoiceChannelModel>();
        public bool PosterShowQr { get; set; } = true;
        public bool PosterShowRadioTable { get; set; } = true;
        public bool PosterShowTechParams { get; set; } = true;
        public bool PosterShowSteps { get; set; } = true;

        // Rozdawanie paczki (okno „Rozdaj paczkę”, etap 2): link z chmury, kod na plakacie i stały adres Wi-Fi.
        public string CloudPackageUrl { get; set; } = "";
        public string PosterQrMode { get; set; } = PosterQrModeSpec.None;
        public string LanToken { get; set; } = "";
    }

    public class TacticalConfigModel
    {
        public string LocationReportingStrategy { get; set; } = "Constant";
        public int ConstantReportingRateReliable { get; set; } = 0;
        public int ConstantReportingRateUnreliable { get; set; } = 1;
        public int DynamicReportingRateMinReliable { get; set; } = 20;
        public int DynamicReportingRateMaxReliable { get; set; } = 2;
        public int DynamicReportingRateStationaryReliable { get; set; } = 180;
        public int DynamicReportingRateStationaryUnreliable { get; set; } = 30;
        public int TcpConnectTimeout { get; set; } = 20;
        public int UdpNoDataTimeout { get; set; } = 30;
        public bool DispatchLocationCotExternal { get; set; } = true;
        public bool DispatchLocationCotExternalAtStart { get; set; } = true;
        public bool EnableNonStreamingConnections { get; set; } = true;
        public bool AutoDisableMeshSAWhenStreaming { get; set; } = false;
        public string LoraRegion { get; set; } = "EU_868";
        public string LoraModemPreset { get; set; } = "SHORT_FAST";
        public string DeviceRole { get; set; } = "Auto";
        public string HardwareModel { get; set; } = "generic_meshtastic";
        public string FirmwareMin { get; set; } = "2.7.26";
        public string FirmwareMax { get; set; } = "2.8.0.47";
        public int PackageValidityHours { get; set; } = 0;
        public int QrValidityHours { get; set; } = 0;

        // Sieć Wi-Fi w kodzie Wi-Fi (okno „Rozdaj paczkę”): telefon łączy się z nią sam. Zwykle Hotspot mobilny Windows.
        public string DistributionWifiSsid { get; set; } = "";
        public string DistributionWifiPassword { get; set; } = "";
        public string DistributionWifiSecurity { get; set; } = WifiNetworkSpec.Wpa2;
        public string ActiveFaction { get; set; } = "BLUFOR";
        public string DefaultChannelName { get; set; } = "BLUFOR-MESH";
        public string DefaultPsk { get; set; } = GenerateRandomBase64Psk();
        public string DefaultFactionColorHex { get; set; } = "#2684FF";

        public static string GenerateRandomBase64Psk()
        {
            byte[] key = new byte[32];
            RandomNumberGenerator.Fill(key);
            return Convert.ToBase64String(key);
        }
    }

    public static class TacticalConfigPanel
    {

        public static string PendingSidebarProjectPath = "";

        public static bool ShowDialogWithSidebarSupport(Microsoft.Win32.OpenFileDialog dlg, Window owner = null)
        {
            if (dlg != null && !string.IsNullOrEmpty(PendingSidebarProjectPath) && System.IO.File.Exists(PendingSidebarProjectPath))
            {
                string filter = dlg.Filter ?? "";
                if (filter.Contains("fthproj", StringComparison.OrdinalIgnoreCase) || filter.Contains("json", StringComparison.OrdinalIgnoreCase))
                {
                    dlg.FileName = PendingSidebarProjectPath;
                    return true;
                }
            }
            return owner != null ? (dlg.ShowDialog(owner) == true) : (dlg.ShowDialog() == true);
        }

        public static bool ShowDialogWithSidebarSupport(Window modalWin)
        {
            return modalWin != null && modalWin.ShowDialog() == true;
        }

        public static bool ShowDialogWithSidebarSupport(Microsoft.Win32.SaveFileDialog dlg, Window owner = null)
        {
            return owner != null ? (dlg.ShowDialog(owner) == true) : (dlg.ShowDialog() == true);
        }

        public static TacticalConfigModel Current { get; set; } = new TacticalConfigModel();
        public static string LastKnownSourceDir { get; set; } = "";
        public static string LastExportDirectory { get; set; } = "";
        
        public static string CurrentDraftProjectPath { get; set; } = "";
        public static string SavedEventName { get; set; } = "";
        public static bool IsWorkspaceDirty { get; set; } = false;

        public static Func<JsonObject> MapStateExportProvider { get; set; }
        public static Action<JsonObject> MapStateImportConsumer { get; set; }
        private static JsonObject _pendingMapStateJson;

        internal static readonly SolidColorBrush BrushInputBg = CreateFrozenBrush(8, 19, 22);
        internal static readonly SolidColorBrush BrushInputBorder = CreateFrozenBrush(30, 66, 74);
        internal static readonly SolidColorBrush BrushItemBg = CreateFrozenBrush(15, 32, 37);
        internal static readonly SolidColorBrush BrushCardBg = CreateFrozenBrush(9, 20, 24);
        internal static readonly SolidColorBrush BrushCardBorder = CreateFrozenBrush(26, 58, 66);
        internal static readonly SolidColorBrush BrushMutedText = CreateFrozenBrush(138, 168, 164);
        internal static readonly SolidColorBrush BrushTileBorder = CreateFrozenBrush(28, 64, 72);
        internal static readonly SolidColorBrush BrushAccent = CreateFrozenBrush(31, 224, 197);
        internal static readonly SolidColorBrush BrushButtonAccent = CreateFrozenBrush(44, 229, 208);
        internal static readonly SolidColorBrush BrushSwitchOff = CreateFrozenBrush(24, 44, 50);
        internal static readonly SolidColorBrush BrushDarkFg = CreateFrozenBrush(6, 22, 24);
        internal static readonly SolidColorBrush BrushGreenPlus = CreateFrozenBrush(34, 197, 94);
        internal static readonly SolidColorBrush BrushRedMinus = CreateFrozenBrush(239, 68, 68);

        private static readonly Dictionary<string, SolidColorBrush> HexBrushPool = new Dictionary<string, SolidColorBrush>(StringComparer.OrdinalIgnoreCase);

        internal static SolidColorBrush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        internal static SolidColorBrush BrushFromHex(string hex, Color fallback)
        {
            string key = string.IsNullOrWhiteSpace(hex) ? $"FB_{fallback.R}_{fallback.G}_{fallback.B}" : hex.Trim();
            lock (HexBrushPool)
            {
                if (HexBrushPool.TryGetValue(key, out var cached)) return cached;
                SolidColorBrush created;
                try
                {
                    if (!string.IsNullOrWhiteSpace(hex))
                    {
                        var c = (Color)ColorConverter.ConvertFromString(hex.Trim());
                        created = CreateFrozenBrush(c.R, c.G, c.B);
                    }
                    else created = CreateFrozenBrush(fallback.R, fallback.G, fallback.B);
                }
                catch
                {
                    created = CreateFrozenBrush(fallback.R, fallback.G, fallback.B);
                }
                if (HexBrushPool.Count > 300) HexBrushPool.Clear();
                HexBrushPool[key] = created;
                return created;
            }
        }

        private static readonly DependencyProperty IsHookedProperty =
            DependencyProperty.RegisterAttached("IsHooked", typeof(bool), typeof(TacticalConfigPanel), new PropertyMetadata(false));

        private static readonly JsonSerializerOptions IndentedJsonOptions = new JsonSerializerOptions { WriteIndented = true };

        private static Style _darkComboBoxStyle, _darkComboBoxItemStyle;
        private static FrameworkElement _factionsCardElement;
        private static WrapPanel _factionsWrapPanel;
        private static Window _mainHostWindow;
        private static TextBox _cachedEventNameBox;
        private static bool _syncingValidity, _isRestoringSession, _isSessionInitialized, _closeConfirmed;
        private static int _bgSaveInProgress;
        private static DispatcherTimer _previewTimer, _debouncedAutoSaveTimer;
        private static readonly List<FactionProfileModel> _factions = new List<FactionProfileModel>();
        private static List<string> _cachedSessionPaths;

        /// <summary>Zmiana treści projektu (ta sama chwila co autozapis) — generator map liczy z niej kroki cofania (Ctrl+Z).</summary>
        internal static event Action ContentChanged;

        public static void MarkDirty()
        {
            if (_isRestoringSession || !_isSessionInitialized) return;
            IsWorkspaceDirty = true;
            TriggerDebouncedAutoSave();
            ContentChanged?.Invoke();
        }

        private static void TriggerDebouncedAutoSave()
        {
            if (!_isSessionInitialized || _isRestoringSession || Application.Current == null) return;
            try
            {
                if (_debouncedAutoSaveTimer == null)
                {
                    _debouncedAutoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(850) };
                    _debouncedAutoSaveTimer.Tick += (_, __) =>
                    {
                        _debouncedAutoSaveTimer.Stop();
                        SaveSessionStateBackground(_mainHostWindow);
                    };
                }
                _debouncedAutoSaveTimer.Stop();
                _debouncedAutoSaveTimer.Start();
            }
            catch { }
        }

        private static List<string> GetSessionStateFilePaths()
        {
            if (_cachedSessionPaths != null && _cachedSessionPaths.Count > 0)
                return _cachedSessionPaths;

            var paths = new List<string>();
            try
            {
                string localAppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FieldTakHub");
                Directory.CreateDirectory(localAppDir);
                paths.Add(Path.Combine(localAppDir, "last_session_state_v24.json"));
            }
            catch { }

            try
            {
                string portableDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "workspace");
                Directory.CreateDirectory(portableDir);
                paths.Add(Path.Combine(portableDir, "last_session_state_v24.json"));
            }
            catch { }

            _cachedSessionPaths = paths;
            return paths;
        }

        internal static List<FactionProfileModel> GetInternalFactionsList()
        {
            EnsureDefaultFactions();
            return _factions;
        }

        public static List<(string Name, string Channel, string ColorHex, string Psk)> GetConfiguredFactions()
        {
            EnsureDefaultFactions();
            return _factions.Select(f => (f.Name, f.ChannelName, f.ColorHex, f.Psk)).ToList();
        }

        /// <summary>Strony konfliktu z adresem serwera TAK (pusty — tylko mesh) — karta „Status paczki”.</summary>
        internal static List<FactionStatusEntry> GetFactionStatusEntries()
        {
            EnsureDefaultFactions();
            return _factions.Select(f => new FactionStatusEntry(
                f.Name ?? "", f.OtsHost ?? "", f.Psk ?? "", f.EnrollmentUri ?? "", f.ChannelUrl ?? "", f.ChannelName ?? "")).ToList();
        }

        private static void EnsureDefaultFactions()
        {
            if (_factions.Count == 0)
            {
                _factions.Add(new FactionProfileModel { Name = "BLUFOR", ColorHex = "#2684FF", ChannelName = "BLUFOR-MESH" });
                _factions.Add(new FactionProfileModel { Name = "OPFOR", ColorHex = "#EB4034", ChannelName = "OPFOR-MESH" });
            }
            // Pusta lista kanałów głosowych zostaje pusta. Wcześniej wracały tu przykładowe częstotliwości
            // (m.in. 145,500 MHz z pasma krótkofalarskiego) i jechały w paczce, choć ktoś je usunął.
            foreach (var fac in _factions) fac.VoiceChannels ??= new List<VoiceChannelModel>();
        }

        private static JsonArray SerializeFactionsToJsonArray()
        {
            EnsureDefaultFactions();
            var arr = new JsonArray();
            foreach (var f in _factions)
            {
                var node = new JsonObject
                {
                    ["Name"] = f.Name ?? "BLUFOR",
                    ["ColorHex"] = f.ColorHex ?? "#2684FF",
                    ["PliStrategy"] = f.PliStrategy ?? "Constant",
                    ["ConstRateReliable"] = f.ConstRateReliable,
                    ["ConstRateUnreliable"] = f.ConstRateUnreliable,
                    ["DynRateMax"] = f.DynRateMax,
                    ["DynRateMin"] = f.DynRateMin,
                    ["StationaryReliable"] = f.StationaryReliable,
                    ["StationaryMesh"] = f.StationaryMesh,
                    ["TcpTimeout"] = f.TcpTimeout,
                    ["DispatchCotExternal"] = f.DispatchCotExternal,
                    ["EnableMeshNonStreaming"] = f.EnableMeshNonStreaming,
                    ["ValidityHours"] = f.ValidityHours,
                    ["MeshMode"] = f.MeshMode ?? "HYBRID",
                    ["DeviceRole"] = f.DeviceRole ?? "Auto",
                    ["HardwareModel"] = f.HardwareModel ?? "generic_meshtastic",
                    ["LoraRegion"] = f.LoraRegion ?? "EU_868",
                    ["LoraModemPreset"] = f.LoraModemPreset ?? "SHORT_FAST",
                    ["HopLimit"] = f.HopLimit,
                    ["EnablePli"] = f.EnablePli,
                    ["EnableGeoChat"] = f.EnableGeoChat,
                    ["EnableOtsRelay"] = f.EnableOtsRelay,
                    ["EnableFileTransfer"] = f.EnableFileTransfer,
                    ["ChannelName"] = f.ChannelName ?? "BLUFOR-MESH",
                    ["ChannelUrl"] = f.ChannelUrl ?? "",
                    ["Psk"] = f.Psk ?? "",
                    ["GatewayEnabled"] = f.GatewayEnabled,
                    ["GatewayProfile"] = f.GatewayProfile ?? "generic_meshtastic",
                    ["GatewayMode"] = f.GatewayMode ?? "ots_mqtt",
                    ["GatewayProtocol"] = f.GatewayProtocol ?? "mqtt_tls",
                    ["GatewayPort"] = f.GatewayPort,
                    ["GatewayTopic"] = f.GatewayTopic ?? "opentakserver",
                    ["SecretsExternal"] = f.SecretsExternal,
                    ["EnrollmentUri"] = f.EnrollmentUri ?? "",
                    ["OtsHost"] = f.OtsHost ?? "",
                    ["EmergencyPhone"] = f.EmergencyPhone ?? "",
                    ["PosterShowQr"] = f.PosterShowQr,
                    ["PosterShowRadioTable"] = f.PosterShowRadioTable,
                    ["PosterShowTechParams"] = f.PosterShowTechParams,
                    ["PosterShowSteps"] = f.PosterShowSteps,
                    ["VoiceChannels"] = SerializeVoiceChannelsToJsonArray(f.VoiceChannels)
                };
                // Pola rozdawania (etap 2) tylko z wartością — projekt bez nich nie wygląda po aktualizacji na zmieniony.
                if (!string.IsNullOrWhiteSpace(f.CloudPackageUrl)) node["CloudPackageUrl"] = f.CloudPackageUrl.Trim();
                if (PosterQrModeSpec.Normalize(f.PosterQrMode) != PosterQrModeSpec.None) node["PosterQrMode"] = PosterQrModeSpec.Normalize(f.PosterQrMode);
                if (LanShareTokens.IsWellFormed(f.LanToken)) node["LanToken"] = f.LanToken;
                arr.Add(node);
            }
            return arr;
        }

        private static List<FactionProfileModel> DeserializeFactionsFromJsonArray(JsonArray fArr)
        {
            var result = new List<FactionProfileModel>();
            if (fArr == null) return result;

            string GetStr(JsonObject o, string k1, string k2, string defVal) =>
                o[k1]?.ToString() ?? o[k2]?.ToString() ?? defVal;
            int GetInt(JsonObject o, string k1, string k2, int defVal) =>
                int.TryParse(o[k1]?.ToString() ?? o[k2]?.ToString(), out int v) ? v : defVal;
            bool GetBool(JsonObject o, string k1, string k2, bool defVal) =>
                bool.TryParse(o[k1]?.ToString() ?? o[k2]?.ToString(), out bool b) ? b : defVal;

            int idx = 0;
            foreach (var item in fArr.OfType<JsonObject>())
            {
                var fac = new FactionProfileModel
                {
                    Name = GetStr(item, "Name", "name", idx == 0 ? "BLUFOR" : "OPFOR"),
                    ColorHex = GetStr(item, "ColorHex", "colorHex", idx == 0 ? "#2684FF" : "#EB4034"),
                    PliStrategy = PositionReportingSpec.Normalize(GetStr(item, "PliStrategy", "pliStrategy", "Constant")),
                    ConstRateReliable = GetInt(item, "ConstRateReliable", "constRateReliable", 0),
                    ConstRateUnreliable = GetInt(item, "ConstRateUnreliable", "constRateUnreliable", 1),
                    DynRateMax = GetInt(item, "DynRateMax", "dynRateMax", 2),
                    DynRateMin = GetInt(item, "DynRateMin", "dynRateMin", 20),
                    StationaryReliable = GetInt(item, "StationaryReliable", "stationaryReliable", 180),
                    StationaryMesh = GetInt(item, "StationaryMesh", "stationaryMesh", 30),
                    TcpTimeout = GetInt(item, "TcpTimeout", "tcpTimeout", 20),
                    DispatchCotExternal = GetBool(item, "DispatchCotExternal", "dispatchCotExternal", true),
                    EnableMeshNonStreaming = GetBool(item, "EnableMeshNonStreaming", "enableMeshNonStreaming", true),
                    ValidityHours = GetInt(item, "ValidityHours", "validityHours", 0),
                    MeshMode = GetStr(item, "MeshMode", "meshMode", "HYBRID"),
                    DeviceRole = GetStr(item, "DeviceRole", "deviceRole", "Auto"),
                    HardwareModel = GetStr(item, "HardwareModel", "hardwareModel", "generic_meshtastic"),
                    LoraRegion = LoraRegionSpec.Normalize(GetStr(item, "LoraRegion", "loraRegion", "EU_868")),
                    LoraModemPreset = GetStr(item, "LoraModemPreset", "loraModemPreset", "SHORT_FAST"),
                    HopLimit = GetInt(item, "HopLimit", "hopLimit", 3),
                    EnablePli = GetBool(item, "EnablePli", "enablePli", true),
                    EnableGeoChat = GetBool(item, "EnableGeoChat", "enableGeoChat", true),
                    EnableOtsRelay = GetBool(item, "EnableOtsRelay", "enableOtsRelay", true),
                    EnableFileTransfer = GetBool(item, "EnableFileTransfer", "enableFileTransfer", false),
                    ChannelName = GetStr(item, "ChannelName", "channelName", "BLUFOR-MESH"),
                    ChannelUrl = GetStr(item, "ChannelUrl", "channelUrl", ""),
                    Psk = GetStr(item, "Psk", "psk", ""),
                    GatewayEnabled = GetBool(item, "GatewayEnabled", "gatewayEnabled", false),
                    GatewayProfile = GetStr(item, "GatewayProfile", "gatewayProfile", "generic_meshtastic"),
                    GatewayMode = GetStr(item, "GatewayMode", "gatewayMode", "ots_mqtt"),
                    GatewayProtocol = GetStr(item, "GatewayProtocol", "gatewayProtocol", "mqtt_tls"),
                    GatewayPort = GetInt(item, "GatewayPort", "gatewayPort", 8883),
                    GatewayTopic = GetStr(item, "GatewayTopic", "gatewayTopic", "opentakserver"),
                    SecretsExternal = GetBool(item, "SecretsExternal", "secretsExternal", true),
                    EnrollmentUri = GetStr(item, "EnrollmentUri", "enrollmentUri", ""),
                    OtsHost = GetStr(item, "OtsHost", "otsHost", ""),
                    EmergencyPhone = SampleDataSpec.CleanEmergencyPhone(GetStr(item, "EmergencyPhone", "emergencyPhone", "")),
                    PosterShowQr = GetBool(item, "PosterShowQr", "posterShowQr", true),
                    PosterShowRadioTable = GetBool(item, "PosterShowRadioTable", "posterShowRadioTable", true),
                    PosterShowTechParams = GetBool(item, "PosterShowTechParams", "posterShowTechParams", true),
                    PosterShowSteps = GetBool(item, "PosterShowSteps", "posterShowSteps", true),
                    CloudPackageUrl = GetStr(item, "CloudPackageUrl", "cloudPackageUrl", "").Trim(),
                    // Dawny kod na plakacie (ftak://provision bez adresu) niczego nie pobierał — starsze projekty startują bez kodu.
                    PosterQrMode = PosterQrModeSpec.Normalize(GetStr(item, "PosterQrMode", "posterQrMode", PosterQrModeSpec.None)),
                    LanToken = GetStr(item, "LanToken", "lanToken", ""),
                    VoiceChannels = new List<VoiceChannelModel>()
                };
                if (!LanShareTokens.IsWellFormed(fac.LanToken)) fac.LanToken = "";

                var vcNode = (item["VoiceChannels"] ?? item["voiceChannels"]) as JsonArray;
                if (vcNode != null && vcNode.Count > 0)
                {
                    foreach (var chObj in vcNode.OfType<JsonObject>())
                    {
                        fac.VoiceChannels.Add(new VoiceChannelModel
                        {
                            RoleName = GetStr(chObj, "roleName", "RoleName", "Kanał"),
                            BandType = GetStr(chObj, "bandType", "BandType", "PMR"),
                            FreqMhz = GetStr(chObj, "freqMhz", "FreqMhz", "CH 1"),
                            ToneOrCode = GetStr(chObj, "toneOrCode", "ToneOrCode", "Brak tonu")
                        });
                    }
                }
                // Nietknięte przykładowe kanały, które dopisywał dawny Builder, nie trafiają już do paczek ani na plakaty.
                if (SampleDataSpec.IsRetiredSampleVoiceSet(fac.VoiceChannels
                        .Select(c => ((string?)c.RoleName, (string?)c.BandType, (string?)c.FreqMhz, (string?)c.ToneOrCode)).ToList()))
                    fac.VoiceChannels.Clear();
                // Strona bez klucza dostawała w paczce publiczny klucz Meshtastic (tak zapisywał się szablon nowego projektu).
                if (string.IsNullOrWhiteSpace(fac.Psk)) fac.Psk = TacticalConfigModel.GenerateRandomBase64Psk();

                result.Add(fac);
                idx++;
            }

            // Ten sam token Wi-Fi w dwóch stronach (np. ręcznie skopiowany wpis w pliku) dawałby obu stronom jedną paczkę.
            var usedTokens = new HashSet<string>(StringComparer.Ordinal);
            foreach (var loadedFac in result)
            {
                if (loadedFac.LanToken.Length > 0 && !usedTokens.Add(loadedFac.LanToken)) loadedFac.LanToken = "";
            }
            return result;
        }

        public static JsonObject BuildFullWorkspaceStateJson(Window win)
        {
            EnsureDefaultFactions();
            string evName = GetEventNameFromWindow(win);
            if (!string.IsNullOrWhiteSpace(evName) && evName != "Operacja_TAK")
                SavedEventName = evName;

            var root = new JsonObject
            {
                ["schemaVersion"] = "2.4-draft",
                ["savedAt"] = DateTimeOffset.UtcNow.ToString("o"),
                ["eventName"] = !string.IsNullOrWhiteSpace(SavedEventName) ? SavedEventName : evName,
                ["lastSourceDir"] = LastKnownSourceDir ?? "",
                ["lastExportDir"] = LastExportDirectory ?? "",
                // Ważność paczek należy do projektu — wcześniej żyła tylko w pamięci, a ekran pokazywał inną wartość.
                [PackageValiditySpec.JsonKey] = Current.PackageValidityHours,
                ["factions"] = SerializeFactionsToJsonArray()
            };
            if (!string.IsNullOrWhiteSpace(Current.DistributionWifiSsid) || !string.IsNullOrEmpty(Current.DistributionWifiPassword))
            {
                root[DistributionWifiJsonKey] = new JsonObject
                {
                    ["ssid"] = (Current.DistributionWifiSsid ?? "").Trim(),
                    ["password"] = Current.DistributionWifiPassword ?? "",
                    ["security"] = WifiNetworkSpec.NormalizeSecurity(Current.DistributionWifiSecurity)
                };
            }
            if (MapStateExportProvider != null)
            {
                try { root["mapState"] = MapStateExportProvider.Invoke(); } catch { }
            }
            else if (_pendingMapStateJson != null)
            {
                try { root["mapState"] = JsonNode.Parse(_pendingMapStateJson.ToJsonString()); } catch { }
            }
            return root;
        }

        public static void ApplyFullWorkspaceStateJson(Window win, JsonObject root)
        {
            if (root == null) return;
            _isRestoringSession = true;
            try
            {
                if (root["lastSourceDir"] != null && !string.IsNullOrWhiteSpace(root["lastSourceDir"].ToString()))
                    LastKnownSourceDir = root["lastSourceDir"].ToString();
                if (root["lastExportDir"] != null && !string.IsNullOrWhiteSpace(root["lastExportDir"].ToString()))
                    LastExportDirectory = root["lastExportDir"].ToString();

                if (root["eventName"] != null && !string.IsNullOrWhiteSpace(root["eventName"].ToString()))
                {
                    SavedEventName = root["eventName"].ToString();
                    SetEventNameInWindow(win, SavedEventName);
                }

                // Brak pola (starsze projekty i stan zerowy) — 0, czyli bez limitu: tak naprawdę budowały się dotąd paczki.
                int validityHours = PackageValiditySpec.FromJson(root[PackageValiditySpec.JsonKey]);
                Current.PackageValidityHours = validityHours;
                Current.QrValidityHours = validityHours;
                SyncValidityBoxFromModel(win);

                // Sieć Wi-Fi do kodów należy do projektu — bez pola (inne projekty) pusta, żeby nie przechodziła między projektami.
                var wifiNode = root[DistributionWifiJsonKey] as JsonObject;
                Current.DistributionWifiSsid = wifiNode?["ssid"]?.ToString() ?? "";
                Current.DistributionWifiPassword = wifiNode?["password"]?.ToString() ?? "";
                Current.DistributionWifiSecurity = WifiNetworkSpec.NormalizeSecurity(wifiNode?["security"]?.ToString());

                if (root["factions"] is JsonArray fArr && fArr.Count > 0)
                {
                    var loaded = DeserializeFactionsFromJsonArray(fArr);
                    if (loaded.Count > 0)
                    {
                        _factions.Clear();
                        _factions.AddRange(loaded);
                        EnsureDefaultFactions();
                        SyncActiveFactionToDefaultModel();
                        if (win != null && _factionsWrapPanel != null)
                            RebuildWrappedFactionPanels(win);
                    }
                }

                if (root["mapState"] is JsonObject mapObj)
                {
                    _pendingMapStateJson = JsonNode.Parse(mapObj.ToJsonString()) as JsonObject;
                    if (MapStateImportConsumer != null)
                    {
                        MapStateImportConsumer.Invoke(_pendingMapStateJson);
                    }
                }
            }
            catch { }
            finally
            {
                _isRestoringSession = false;
            }
        }

        public static void ConsumePendingMapStateIfAny()
        {
            if (_pendingMapStateJson != null && MapStateImportConsumer != null)
            {
                bool prev = _isRestoringSession;
                _isRestoringSession = true;
                try { MapStateImportConsumer.Invoke(_pendingMapStateJson); }
                catch { }
                finally { _isRestoringSession = prev; }
            }
        }

        // Nieblokujący zapis w tle wywoływany przez timer po edycji kontrolek
        private static void SaveSessionStateBackground(Window win = null)
        {
            if (!_isSessionInitialized || _isRestoringSession) return;
            if (Interlocked.CompareExchange(ref _bgSaveInProgress, 1, 0) != 0) return;

            try
            {
                var jsonObj = BuildFullWorkspaceStateJson(win ?? _mainHostWindow);
                BuilderShell.WriteSessionExtras(jsonObj);
                var paths = GetSessionStateFilePaths();
                _ = Task.Run(() =>
                {
                    try
                    {
                        string payload = jsonObj.ToJsonString(IndentedJsonOptions);
                        foreach (string path in paths)
                        {
                            try { File.WriteAllText(path, payload, Encoding.UTF8); } catch { }
                        }
                    }
                    catch { }
                    finally
                    {
                        Interlocked.Exchange(ref _bgSaveInProgress, 0);
                    }
                });
            }
            catch
            {
                Interlocked.Exchange(ref _bgSaveInProgress, 0);
            }
        }

        public static void SaveSessionStateAuto(Window win = null)
        {
            if (!_isSessionInitialized || _isRestoringSession) return;
            try
            {
                var jsonObj = BuildFullWorkspaceStateJson(win ?? _mainHostWindow);
                BuilderShell.WriteSessionExtras(jsonObj);
                string payload = jsonObj.ToJsonString(IndentedJsonOptions);
                foreach (string path in GetSessionStateFilePaths())
                {
                    try { File.WriteAllText(path, payload, Encoding.UTF8); } catch { }
                }
            }
            catch { }
        }

        public static void LoadSessionStateAuto(Window win = null)
        {
            try
            {
                string bestPath = GetSessionStateFilePaths()
                    .Where(File.Exists)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();

                if (!string.IsNullOrEmpty(bestPath))
                {
                    string raw = File.ReadAllText(bestPath, Encoding.UTF8);
                    if (JsonNode.Parse(raw) is JsonObject node)
                    {
                        ApplyFullWorkspaceStateJson(win ?? _mainHostWindow, node);
                        BuilderShell.ReadSessionExtras(node);
                        IsWorkspaceDirty = false;
                    }
                }
            }
            catch { }
            finally
            {
                _isSessionInitialized = true;
            }
        }

        public static bool SaveDraftProjectDialog(Window win)
        {
            try
            {
                _isSessionInitialized = true;
                string evName = GetEventNameFromWindow(win);
                string initDir = !string.IsNullOrWhiteSpace(LastExportDirectory) && Directory.Exists(LastExportDirectory)
                    ? LastExportDirectory
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

                var dlg = new SaveFileDialog
                {
                    Title = "Zapisz wersję roboczą projektu Field TAK Hub (Paczka .ftak + Mapa)",
                    Filter = "Projekt roboczy Field TAK Hub (*.fthproj;*.json)|*.fthproj;*.json",
                    InitialDirectory = initDir,
                    FileName = !string.IsNullOrWhiteSpace(CurrentDraftProjectPath)
                               && !Path.GetFileName(CurrentDraftProjectPath).Equals("zero_state_workspace.fthproj", StringComparison.OrdinalIgnoreCase)
                        ? Path.GetFileName(CurrentDraftProjectPath)
                        : $"{evName}.fthproj"
                };
                if (!ShowDialogWithSidebarSupport(dlg, win)) return false;

                LastExportDirectory = Path.GetDirectoryName(dlg.FileName) ?? LastExportDirectory;
                CurrentDraftProjectPath = dlg.FileName;

                var root = BuildFullWorkspaceStateJson(win);
                File.WriteAllText(dlg.FileName, root.ToJsonString(IndentedJsonOptions), Encoding.UTF8);
                SaveSessionStateAuto(win);
                IsWorkspaceDirty = false;
                return true;
            }
            catch { return false; }
        }

        /// <summary>
        /// Ctrl+S: zapis projektu do znanego pliku bez okna wyboru. Najpierw do pliku tymczasowego obok,
        /// potem podmiana — przerwany zapis nie zostawia uszkodzonego projektu.
        /// </summary>
        public static bool SaveDraftProjectToFile(Window win, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string tempPath = path + ".zapis.tmp";
            try
            {
                _isSessionInitialized = true;
                var root = BuildFullWorkspaceStateJson(win);
                File.WriteAllText(tempPath, root.ToJsonString(IndentedJsonOptions), Encoding.UTF8);
                File.Move(tempPath, path, true);
                LastExportDirectory = Path.GetDirectoryName(path) ?? LastExportDirectory;
                CurrentDraftProjectPath = path;
                SaveSessionStateAuto(win);
                IsWorkspaceDirty = false;
                return true;
            }
            catch
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
                return false;
            }
        }

        public static bool LoadDraftProjectDialog(Window win)
        {
            try
            {
                string initDir = !string.IsNullOrWhiteSpace(LastExportDirectory) && Directory.Exists(LastExportDirectory)
                    ? LastExportDirectory
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

                var dlg = new OpenFileDialog
                {
                    Title = "Wczytaj wersję roboczą projektu Field TAK Hub (.fthproj / .json)",
                    Filter = "Projekt roboczy Field TAK Hub (*.fthproj;*.json)|*.fthproj;*.json",
                    InitialDirectory = initDir
                };
                if (!ShowDialogWithSidebarSupport(dlg, win)) return false;

                LastExportDirectory = Path.GetDirectoryName(dlg.FileName) ?? LastExportDirectory;
                CurrentDraftProjectPath = dlg.FileName;

                var node = JsonNode.Parse(File.ReadAllText(dlg.FileName, Encoding.UTF8)) as JsonObject;
                if (node != null)
                {
                    ApplyFullWorkspaceStateJson(win, node);
                    _isSessionInitialized = true;
                    SaveSessionStateAuto(win);
                    IsWorkspaceDirty = false;
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static void OnMainWindowClosing(Window win, CancelEventArgs e)
        {
            _isSessionInitialized = true;
            SaveSessionStateAuto(win);
            if (_closeConfirmed) return;

            // Wszystko jest w pliku projektu (albo nic się nie zmieniło) — zamykamy bez pytania.
            if (!BuilderShell.HasUnsavedChangesNow(win))
            {
                _closeConfirmed = true;
                return;
            }

            string projectPath = BuilderCoreSidebarAndProjectEngine.CurrentProjectFilePath;
            string projectName = string.IsNullOrWhiteSpace(projectPath) ? "" : Path.GetFileName(projectPath);
            int choice = 0;
            var dlg = new Window
            {
                Title = BuilderI18n.T("Zamykanie Field TAK Hub Builder", "Closing Field TAK Hub Builder"),
                Width = 520,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = win,
                Background = BrushCardBg,
                Foreground = Brushes.White,
                ResizeMode = ResizeMode.NoResize,
                WindowStyle = WindowStyle.ToolWindow
            };

            var root = new StackPanel { Margin = new Thickness(18) };
            root.Children.Add(new TextBlock
            {
                Text = BuilderI18n.T("⚠️ Projekt ma niezapisane zmiany", "⚠️ The project has unsaved changes"),
                Foreground = BrushAccent,
                FontSize = 13.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            });
            root.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(projectName)
                    ? BuilderI18n.T(
                        "Projekt nie ma jeszcze pliku .fthproj. Builder przywróci bieżący stan przy następnym uruchomieniu (autozapis), ale tylko plik projektu możesz otworzyć na innym komputerze albo po pracy nad innym projektem.",
                        "The project has no .fthproj file yet. The Builder restores the current state on the next start (autosave), but only a project file can be opened on another computer or after working on another project.")
                    : BuilderI18n.T(
                        "Zmiany od ostatniego zapisu nie są w pliku " + projectName + ". Builder przywróci bieżący stan przy następnym uruchomieniu (autozapis), ale sam plik projektu zostanie bez tych zmian.",
                        "Changes since the last save are not in " + projectName + ". The Builder restores the current state on the next start (autosave), but the project file itself will not have them."),
                Foreground = Brushes.White,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            var btnGrid = new Grid();
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.8, GridUnitType.Star) });

            var btnSaveFile = new Button
            {
                Content = string.IsNullOrEmpty(projectName)
                    ? BuilderI18n.T("💾 Zapisz jako… i zamknij", "💾 Save as… and close")
                    : BuilderI18n.T("💾 Zapisz i zamknij (Ctrl+S)", "💾 Save and close (Ctrl+S)"),
                Height = 32,
                Margin = new Thickness(0, 0, 6, 0),
                Background = BrushButtonAccent,
                Foreground = BrushDarkFg,
                FontWeight = FontWeights.Bold,
                FontSize = 10.5,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            var btnExitAuto = new Button
            {
                Content = BuilderI18n.T("Zamknij bez zapisu", "Close without saving"),
                Height = 32,
                Margin = new Thickness(3, 0, 3, 0),
                Background = BrushItemBg,
                Foreground = Brushes.White,
                BorderBrush = BrushAccent,
                BorderThickness = new Thickness(1),
                FontWeight = FontWeights.SemiBold,
                FontSize = 10.5,
                Cursor = Cursors.Hand
            };
            var btnCancel = new Button
            {
                Content = BuilderI18n.T("Anuluj", "Cancel"),
                IsCancel = true,
                Height = 32,
                Margin = new Thickness(6, 0, 0, 0),
                Background = BrushInputBg,
                Foreground = Brushes.White,
                BorderBrush = BrushTileBorder,
                BorderThickness = new Thickness(1),
                FontSize = 10.5,
                Cursor = Cursors.Hand
            };

            btnSaveFile.Click += (_, __) => { choice = 1; dlg.Close(); };
            btnExitAuto.Click += (_, __) => { choice = 2; dlg.Close(); };
            btnCancel.Click += (_, __) => { choice = 0; dlg.Close(); };

            Grid.SetColumn(btnSaveFile, 0); Grid.SetColumn(btnExitAuto, 1); Grid.SetColumn(btnCancel, 2);
            btnGrid.Children.Add(btnSaveFile); btnGrid.Children.Add(btnExitAuto); btnGrid.Children.Add(btnCancel);
            root.Children.Add(btnGrid);
            dlg.Content = root;
            dlg.ShowDialog();

            if (choice == 0) { e.Cancel = true; return; }
            if (choice == 1 && !BuilderCoreSidebarAndProjectEngine.SaveProjectQuick(win)) { e.Cancel = true; return; }
            SaveSessionStateAuto(win);
            _closeConfirmed = true;
        }

        private const string DarkComboBoxXaml = @"
<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""ComboBox"">
    <Setter Property=""Foreground"" Value=""#FFFFFF""/><Setter Property=""Background"" Value=""#081316""/><Setter Property=""BorderBrush"" Value=""#1E424A""/><Setter Property=""BorderThickness"" Value=""1""/><Setter Property=""Padding"" Value=""4,0,4,0""/>
    <Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""ComboBox"">
        <Grid SnapsToDevicePixels=""True"">
            <Border x:Name=""MainBorder"" Background=""{TemplateBinding Background}"" BorderBrush=""{TemplateBinding BorderBrush}"" BorderThickness=""{TemplateBinding BorderThickness}"" CornerRadius=""4"" />
            <ToggleButton Focusable=""False"" IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"" ClickMode=""Press"">
                <ToggleButton.Template><ControlTemplate TargetType=""ToggleButton""><Border Background=""Transparent""><Grid><Grid.ColumnDefinitions><ColumnDefinition Width=""*""/><ColumnDefinition Width=""16""/></Grid.ColumnDefinitions><Path Grid.Column=""1"" HorizontalAlignment=""Center"" VerticalAlignment=""Center"" Data=""M 0 0 L 4 4 L 8 0"" Stroke=""#FFFFFF"" StrokeThickness=""1.5"" /></Grid></Border></ControlTemplate></ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter IsHitTestVisible=""False"" Content=""{TemplateBinding SelectionBoxItem}"" ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}"" Margin=""5,0,16,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left"" TextElement.Foreground=""#FFFFFF"" />
            <TextBlock x:Name=""FallbackText"" IsHitTestVisible=""False"" Text=""{Binding Text, RelativeSource={RelativeSource TemplatedParent}}"" Foreground=""#FFFFFF"" Margin=""5,0,16,0"" VerticalAlignment=""Center"" HorizontalAlignment=""Left"" Visibility=""Collapsed"" />
            <Popup Placement=""Bottom"" IsOpen=""{TemplateBinding IsDropDownOpen}"" AllowsTransparency=""True"" Focusable=""False"" PopupAnimation=""Slide"">
                <Grid SnapsToDevicePixels=""True"" MinWidth=""{TemplateBinding ActualWidth}"" MaxHeight=""{TemplateBinding MaxDropDownHeight}"">
                    <Border Background=""#0F2025"" BorderBrush=""#1FE0C5"" BorderThickness=""1"" CornerRadius=""4"" Margin=""0,2,0,0""><ScrollViewer Margin=""2""><StackPanel IsItemsHost=""True"" /></ScrollViewer></Border>
                </Grid>
            </Popup>
        </Grid>
        <ControlTemplate.Triggers>
            <Trigger Property=""IsMouseOver"" Value=""True""><Setter TargetName=""MainBorder"" Property=""BorderBrush"" Value=""#1FE0C5""/></Trigger>
            <Trigger Property=""SelectionBoxItem"" Value=""{x:Null}""><Setter TargetName=""FallbackText"" Property=""Visibility"" Value=""Visible""/></Trigger>
            <Trigger Property=""SelectionBoxItem"" Value=""""><Setter TargetName=""FallbackText"" Property=""Visibility"" Value=""Visible""/></Trigger>
        </ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
</Style>";

        internal static void ApplyUnifiedComboBoxTheme(ComboBox cb, Window win)
        {
            if (cb == null) return;
            try
            {
                string preserved = cb.Text;
                cb.IsEditable = false; cb.IsReadOnly = false; cb.Foreground = Brushes.White; cb.Background = BrushInputBg; cb.BorderBrush = BrushInputBorder;
                if (_darkComboBoxStyle == null) { _darkComboBoxStyle = (Style)XamlReader.Parse(DarkComboBoxXaml); _darkComboBoxStyle.Seal(); }
                if (_darkComboBoxItemStyle == null)
                {
                    var s = new Style(typeof(ComboBoxItem));
                    s.Setters.Add(new Setter(Control.BackgroundProperty, BrushItemBg));
                    s.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
                    s.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8, 5, 8, 5)));
                    s.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
                    s.Seal(); _darkComboBoxItemStyle = s;
                }
                cb.Style = _darkComboBoxStyle; cb.ItemContainerStyle = _darkComboBoxItemStyle;
                foreach (var item in cb.Items) if (item is ComboBoxItem cbi) { cbi.Foreground = Brushes.White; cbi.Background = BrushItemBg; }
                if (cb.SelectedItem == null && !string.IsNullOrWhiteSpace(preserved))
                    foreach (var item in cb.Items)
                        if (string.Equals((item is ComboBoxItem ci) ? ci.Content?.ToString() : item?.ToString(), preserved, StringComparison.OrdinalIgnoreCase)) { cb.SelectedItem = item; break; }
                if (cb.SelectedItem == null && cb.Items.Count > 0) cb.SelectedIndex = 0;
            }
            catch { }
        }

        internal static void FindVisualChildren<T>(DependencyObject depObj, List<T> list) where T : DependencyObject
        {
            if (depObj == null) return;
            var visited = new HashSet<DependencyObject>();
            void Walk(DependencyObject cur)
            {
                if (cur == null || !visited.Add(cur)) return;
                if (cur is T match && !list.Contains(match)) list.Add(match);
                try { int vc = VisualTreeHelper.GetChildrenCount(cur); for (int i = 0; i < vc; i++) Walk(VisualTreeHelper.GetChild(cur, i)); } catch { }
                try { foreach (var lc in LogicalTreeHelper.GetChildren(cur)) if (lc is DependencyObject dc) Walk(dc); } catch { }
            }
            Walk(depObj);
        }

        public static void AttachToMainWindow(Window win)
        {
            if (Application.Current == null || win == null) return;
            _mainHostWindow = win;

            if (!_isSessionInitialized)
            {
                LoadSessionStateAuto(win);
            }
            EnsureDefaultFactions();

            void Init()
            {
                try
                {
                    var combos = new List<ComboBox>();
                    FindVisualChildren(win, combos);
                    foreach (var c in combos) ApplyUnifiedComboBoxTheme(c, win);

                    InsertFactionsSection(win);

                    if (!string.IsNullOrWhiteSpace(SavedEventName))
                        SetEventNameInWindow(win, SavedEventName);

                    HookPackageValidityBox(win);
                    SyncValidityBoxFromModel(win);

                    TacticalMapGeneratorView.AttachFullScreenTab(win);
                    BuilderUiSimplifier.EnforceSimplification(win);
                    ConsumePendingMapStateIfAny();
                }
                catch { }
            }

            Init();

            if (!(bool)win.GetValue(IsHookedProperty))
            {
                win.SetValue(IsHookedProperty, true);
                win.Closing += (_, e) => OnMainWindowClosing(win, e);

                if (Application.Current != null)
                {
                    Application.Current.Exit += (_, __) => SaveSessionStateAuto(win);
                }

                // Co 3,2 s: przegląd folderu source dla karty „Status paczki”. Gdy widać inny moduł (np. generator map), timer nic nie robi.
                _previewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3200) };
                _previewTimer.Tick += async (_, __) =>
                {
                    try
                    {
                        if (_factionsCardElement == null)
                            InsertFactionsSection(win);

                        // Jeśli główne okno konfiguratora jest ukryte (bo użytkownik jest w Generatorze Map), nie obciążaj dysku ani UI!
                        if (_factionsCardElement != null && !_factionsCardElement.IsVisible)
                            return;

                        string srcDir = GetPrimarySourceDirectory(win);
                        if (!string.IsNullOrEmpty(srcDir) && Directory.Exists(srcDir))
                        {
                            var st = await Task.Run(() => CalculateSourceFolderStats(srcDir));
                            UpdatePreviewCardLabels(win, st);
                        }
                    }
                    catch { }
                };
                _previewTimer.Start();

                _ = win.Dispatcher.BeginInvoke(new Action(async () =>
                {
                    Init();
                    if (!string.IsNullOrWhiteSpace(SavedEventName))
                        SetEventNameInWindow(win, SavedEventName);
                    ConsumePendingMapStateIfAny();
                    await ForceSizeUpdateAsync(win);
                }), DispatcherPriority.ContextIdle);
            }
        }

        /// <summary>
        /// Sekcja stron konfliktu w miejscu FactionsHost z MainWindow.xaml (pod „Informacjami o wydarzeniu”).
        /// Do etapu 3 Builder szukał miejsca po napisie „Konfiguracja Meshtastic” w ukrytej karcie dawnego układu 2.3
        /// i chował sąsiednie karty po ich napisach.
        /// </summary>
        private static void InsertFactionsSection(Window win)
        {
            if (_factionsCardElement != null) return;
            if (win?.FindName("FactionsHost") is not Panel host) return;
            _factionsCardElement = (FrameworkElement)BuildWrappedFactionsSection(win);
            host.Children.Add(_factionsCardElement);
        }

        /// <summary>Sekcja stron konfliktu (wraz z paskiem „Generator paczek .ftak”) albo null przed wstawieniem.</summary>
        internal static FrameworkElement FactionsSectionElement => _factionsCardElement;

        public static async Task RefreshSourceSizeFromExternalAsync(Window win)
        {
            await ForceSizeUpdateAsync(win);
        }

        private static UIElement BuildWrappedFactionsSection(Window win)
        {
            EnsureDefaultFactions();
            var wrapperStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0, 0, 0, 14),
                Tag = "INJECTED_FACTIONS"
            };

            _factionsWrapPanel = new WrapPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            _factionsWrapPanel.SizeChanged += (_, e) => AdjustFactionCardsWidth(e.NewSize.Width);

            wrapperStack.Children.Add(_factionsWrapPanel);
            RebuildWrappedFactionPanels(win);
            return wrapperStack;
        }

        private static void AdjustFactionCardsWidth(double availableWidth)
        {
            if (_factionsWrapPanel == null || availableWidth <= 100) return;
            int columnsPerRow = availableWidth >= 1580 ? 3 : (availableWidth >= 880 ? 2 : 1);
            double cardWidth = Math.Clamp(Math.Floor((availableWidth - (columnsPerRow * 14.0)) / columnsPerRow), 440.0, 680.0);
            foreach (UIElement child in _factionsWrapPanel.Children)
                if (child is FrameworkElement fe) fe.Width = cardWidth;
        }

        private static void RebuildWrappedFactionPanels(Window win)
        {
            if (_factionsWrapPanel == null) return;
            EnsureDefaultFactions();
            _factionsWrapPanel.Children.Clear();
            for (int i = 0; i < _factions.Count; i++)
                _factionsWrapPanel.Children.Add(BuildSingleFactionCard(win, _factions[i], i));
            SyncActiveFactionToDefaultModel();
            if (_factionsWrapPanel.ActualWidth > 100)
                AdjustFactionCardsWidth(_factionsWrapPanel.ActualWidth);
        }

        private static Border CreateCornerIconButton(string symbol, Brush bgBrush, bool enabled, string tooltip, Action onClick)
        {
            var border = new Border
            {
                Width = 32,
                Height = 28,
                CornerRadius = new CornerRadius(6),
                Background = enabled ? bgBrush : BrushSwitchOff,
                BorderBrush = enabled ? Brushes.White : BrushTileBorder,
                BorderThickness = new Thickness(1),
                Cursor = enabled ? Cursors.Hand : Cursors.No,
                ToolTip = tooltip,
                Child = new TextBlock
                {
                    Text = symbol,
                    Foreground = Brushes.White,
                    FontSize = 17,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -2, 0, 0)
                }
            };
            if (enabled) border.MouseLeftButtonDown += (_, e) => { e.Handled = true; onClick(); };
            return border;
        }

        private static Border CreateSmallRedMinusButton(string tooltip, Action onClick)
        {
            var border = new Border
            {
                Width = 22,
                Height = 23,
                CornerRadius = new CornerRadius(4),
                Background = BrushRedMinus,
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Margin = new Thickness(3, 0, 0, 0),
                Child = new TextBlock
                {
                    Text = "−",
                    Foreground = Brushes.White,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -2, 0, 0)
                }
            };
            border.MouseLeftButtonDown += (_, e) => { e.Handled = true; onClick(); };
            return border;
        }

        /// <summary>
        /// Karta jednej strony konfliktu. Zostało tylko to, co trafia do paczki, na plakat albo do programatora USB
        /// (etap 1). Zniknęły pola, które niczego nie zmieniały w telefonie: liczby raportowania PLI i TCP timeout,
        /// tryb, rola i model Meshtastic z czterema przełącznikami, ramka Gateway, przyciski „Save”, osobna ważność.
        /// Rola płytki zostaje w programatorze USB, który ma własny wybór roli.
        /// </summary>
        private static UIElement BuildSingleFactionCard(Window win, FactionProfileModel fac, int index)
        {
            fac.VoiceChannels ??= new List<VoiceChannelModel>();
            bool english = string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);
            bool IsEnglish() => string.Equals(BuilderI18n.CurrentLang, "EN", StringComparison.OrdinalIgnoreCase);

            var outerCard = new Border
            {
                Width = 480,
                Background = BrushCardBg,
                BorderBrush = BrushAccent,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 0, 12, 12),
                Tag = "FACTION_PANEL_CARD"
            };

            var mainStack = new StackPanel();

            Border SubCard(Brush border) => new Border
            {
                Background = BrushItemBg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9),
                Margin = new Thickness(0, 0, 0, 8)
            };
            TextBlock SubTitle(string text, Brush foreground) => new TextBlock { Text = text, Foreground = foreground, FontWeight = FontWeights.Bold, FontSize = 11 };
            TextBlock Note(string text) => new TextBlock { Text = text, Foreground = BrushMutedText, FontSize = 9, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 5) };
            // Wiersz z wynikiem sprawdzenia pola (czerwony — problem, turkusowy — w porządku). Tekst powstaje już w bieżącym języku.
            TextBlock CheckLine() => new TextBlock { Tag = "DYNAMIC_NO_I18N", FontSize = 9.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
            void ShowCheck(TextBlock line, string problem, string okText = null)
            {
                if (!string.IsNullOrEmpty(problem))
                {
                    line.Text = "! " + problem;
                    line.Foreground = BrushRedMinus;
                    line.Visibility = Visibility.Visible;
                }
                else if (!string.IsNullOrEmpty(okText))
                {
                    line.Text = okText;
                    line.Foreground = BrushAccent;
                    line.Visibility = Visibility.Visible;
                }
                else
                {
                    line.Text = "";
                    line.Visibility = Visibility.Collapsed;
                }
            }
            Button SmallActBtn(string caption, Action action)
            {
                var b = new Button { Content = caption, Height = 24, Margin = new Thickness(0, 0, 4, 0), Background = BrushInputBg, Foreground = Brushes.White, BorderBrush = BrushInputBorder, BorderThickness = new Thickness(1), FontSize = 9.5, Cursor = Cursors.Hand };
                b.Click += (_, __) => action();
                return b;
            }

            // ── Nagłówek: dodaj stronę, nazwa, usuń stronę ──
            var topCornerBar = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            topCornerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topCornerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topCornerBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            string[] palette = { "#2ECC71", "#F5B82E", "#9B59B6", "#FF9F43", "#1FE0C5", "#E84393", "#A3CB38", "#00CEC9", "#54A0FF", "#FF6B6B", "#5F27CD", "#10AC84" };
            var btnPlus = CreateCornerIconButton("+", BrushGreenPlus, true, "Dodaj nową stronę konfliktu", () =>
            {
                int nextNum = _factions.Count + 1;
                while (_factions.Any(f => string.Equals(f.Name, nextNum == 3 ? "ORGA" : $"STRONA-{nextNum}", StringComparison.OrdinalIgnoreCase)))
                    nextNum++;
                string newName = nextNum == 3 ? "ORGA" : $"STRONA-{nextNum}";
                string newCh = nextNum == 3 ? "ORGA-HQ" : $"TAK-CH{nextNum}";
                var usedHexes = new HashSet<string>(_factions.Select(f => (f.ColorHex ?? "").Trim().ToUpperInvariant()), StringComparer.OrdinalIgnoreCase);
                string hex = palette.FirstOrDefault(p => !usedHexes.Contains(p.ToUpperInvariant()));
                if (string.IsNullOrEmpty(hex))
                {
                    var rng = new Random(Guid.NewGuid().GetHashCode());
                    do { hex = $"#{rng.Next(45, 240):X2}{rng.Next(55, 240):X2}{rng.Next(45, 240):X2}"; } while (usedHexes.Contains(hex));
                }
                // Nowa strona: własny losowy klucz i pusta tabela kanałów głosowych (bez przykładowych częstotliwości).
                _factions.Insert(index + 1, new FactionProfileModel
                {
                    Name = newName,
                    ColorHex = hex,
                    ChannelName = newCh,
                    Psk = TacticalConfigModel.GenerateRandomBase64Psk(),
                    PliStrategy = fac.PliStrategy,
                    LoraRegion = fac.LoraRegion,
                    LoraModemPreset = fac.LoraModemPreset,
                    HopLimit = fac.HopLimit,
                    OtsHost = fac.OtsHost,
                    EmergencyPhone = fac.EmergencyPhone,
                    VoiceChannels = new List<VoiceChannelModel>()
                });
                MarkDirty();
                RebuildWrappedFactionPanels(win);
            });
            Grid.SetColumn(btnPlus, 0);
            topCornerBar.Children.Add(btnPlus);

            var centerStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var headerDot = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = BrushFromHex(fac.ColorHex, Color.FromRgb(38, 132, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            var headerTitle = new TextBlock { Text = $"Strona konfliktu — {fac.Name}", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            centerStack.Children.Add(headerDot);
            centerStack.Children.Add(headerTitle);
            Grid.SetColumn(centerStack, 1);
            topCornerBar.Children.Add(centerStack);

            bool canRemove = _factions.Count > 1;
            var btnMinus = CreateCornerIconButton("−", BrushRedMinus, canRemove, canRemove ? $"Usuń stronę {fac.Name}" : "Wymagana jest minimum 1 strona konfliktu", () =>
            {
                if (_factions.Count <= 1) return;
                _factions.RemoveAt(index);
                MarkDirty();
                RebuildWrappedFactionPanels(win);
            });
            Grid.SetColumn(btnMinus, 2);
            topCornerBar.Children.Add(btnMinus);
            mainStack.Children.Add(topCornerBar);

            // ── Nazwa, kolor, folder nakładek tej strony ──
            var idCard = new Border { Background = BrushItemBg, BorderBrush = BrushTileBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(8), Margin = new Thickness(0, 0, 0, 8) };
            var idGrid = new UniformGrid { Columns = 3 };

            var nameBox = (TextBox)TextCtrl(fac.Name, val =>
            {
                fac.Name = string.IsNullOrWhiteSpace(val) ? "STRONA" : val.Trim();
                headerTitle.Text = $"Strona konfliktu — {fac.Name}";
                MarkDirty();
                SyncActiveFactionToDefaultModel();
            });
            nameBox.FontWeight = FontWeights.Bold;
            idGrid.Children.Add(FieldBox("Nazwa strony:", nameBox));

            var swatch = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(3), Background = BrushFromHex(fac.ColorHex, Color.FromRgb(38, 132, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            var cLbl = new TextBlock { Text = (fac.ColorHex ?? "").ToUpperInvariant(), Foreground = Brushes.White, FontSize = 10, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            var cStack = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            cStack.Children.Add(swatch); cStack.Children.Add(cLbl);
            var colorBtn = new Button { Content = cStack, Height = 26, Background = BrushInputBg, BorderBrush = BrushAccent, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
            colorBtn.Click += (_, __) =>
            {
                string picked = ShowRgbColorPickerDialog(win, fac.Name, fac.ColorHex);
                if (!string.IsNullOrEmpty(picked))
                {
                    fac.ColorHex = picked;
                    swatch.Background = BrushFromHex(picked, Color.FromRgb(38, 132, 255));
                    headerDot.Background = BrushFromHex(picked, Color.FromRgb(38, 132, 255));
                    cLbl.Text = picked.ToUpperInvariant();
                    MarkDirty();
                    SyncActiveFactionToDefaultModel();
                }
            };
            idGrid.Children.Add(FieldBox("Kolor (RGB):", colorBtn));

            var btnKml = new Button
            {
                Content = $"📂 factions/{SanitizeFileName(fac.Name).ToLowerInvariant()}",
                Height = 26,
                Background = BrushInputBg,
                Foreground = Brushes.White,
                BorderBrush = BrushInputBorder,
                BorderThickness = new Thickness(1),
                FontSize = 9.5,
                Cursor = Cursors.Hand,
                ToolTip = "Folder nakładek (.kml, .kmz, .gpx), które trafią tylko do paczki tej strony."
            };
            btnKml.Click += async (_, __) =>
            {
                string srcDir = GetPrimarySourceDirectory(win);
                string sl = SanitizeFileName(fac.Name).ToLowerInvariant();
                await Task.Run(() => EnsureFactionFoldersInitialized(srcDir, new List<(string, string)> { (sl, fac.ColorHex) }));
                TryOpenFolderInExplorer(Path.Combine(srcDir, "factions", sl));
            };
            idGrid.Children.Add(FieldBox("Nakładki tej strony:", btnKml));
            idCard.Child = idGrid;
            mainStack.Children.Add(idCard);

            // ── ATAK: serwer TAK (adres i link rejestracji) oraz wysyłanie pozycji ──
            var atakCard = SubCard(BrushTileBorder);
            var atakStack = new StackPanel();
            atakStack.Children.Add(SubTitle("ATAK — serwer TAK i wysyłanie pozycji", BrushAccent));
            atakStack.Children.Add(Note("Serwer TAK jest opcjonalny — bez adresu i linku rejestracji telefon łączy się tylko przez sieć Meshtastic."));

            var hostCheck = CheckLine();
            var hostBox = (TextBox)TextCtrl(fac.OtsHost ?? "", v =>
            {
                fac.OtsHost = v.Trim();
                ShowCheck(hostCheck, TakServerAddress.Describe(fac.OtsHost, IsEnglish()));
            });
            atakStack.Children.Add(FieldBox("Adres serwera (np. tak.example.org:8089):", hostBox));
            atakStack.Children.Add(hostCheck);

            var enrollCheck = CheckLine();
            var enrollBox = (TextBox)TextCtrl(fac.EnrollmentUri ?? "", v =>
            {
                fac.EnrollmentUri = v.Trim();
                ShowCheck(enrollCheck, EnrollmentLinkSpec.Describe(fac.EnrollmentUri, IsEnglish()));
            });
            enrollBox.FontSize = 9.5;
            atakStack.Children.Add(FieldBox("Link rejestracji OpenTAK (tak://…):", enrollBox));
            atakStack.Children.Add(enrollCheck);

            var positionCombo = ComboCtrl(PositionReportingSpec.Options.ToArray(), PositionReportingSpec.Display(fac.PliStrategy), win, v =>
            {
                fac.PliStrategy = PositionReportingSpec.FromDisplay(v);
                Current.LocationReportingStrategy = fac.PliStrategy;
            });
            atakStack.Children.Add(FieldBox("Wysyłanie pozycji (ATAK):", positionCombo));
            atakCard.Child = atakStack;
            mainStack.Children.Add(atakCard);

            ShowCheck(hostCheck, TakServerAddress.Describe(fac.OtsHost, english));
            ShowCheck(enrollCheck, EnrollmentLinkSpec.Describe(fac.EnrollmentUri, english));

            // ── Kanały głosowe (PMR / VHF / DMR) i telefon SOS — na plakat, do OPORD i do telefonu ──
            var radioCard = new Border { Background = BrushItemBg, BorderBrush = BrushAccent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 8) };
            var radioStack = new StackPanel();

            var radioHdrGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            radioHdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            radioHdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var radioTitleTxt = new TextBlock { Text = "📻 Kanały głosowe (PMR / VHF / DMR) i telefon SOS", Foreground = BrushAccent, FontWeight = FontWeights.Bold, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(radioTitleTxt, 0);
            radioHdrGrid.Children.Add(radioTitleTxt);
            var btnAddChan = new Button
            {
                Content = "+ Dodaj kanał",
                Height = 23,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(8, 0, 0, 0),
                Background = BrushGreenPlus,
                Foreground = Brushes.White,
                BorderBrush = Brushes.White,
                BorderThickness = new Thickness(1),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand
            };
            Grid.SetColumn(btnAddChan, 1);
            radioHdrGrid.Children.Add(btnAddChan);
            radioStack.Children.Add(radioHdrGrid);

            var sosRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            sosRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            sosRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var sosLabel = new TextBlock { Text = "☎️ Telefon alarmowy (ORGA / medyk):", Foreground = BrushMutedText, FontSize = 9.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(sosLabel, 0);
            sosRow.Children.Add(sosLabel);
            var sosPhoneBox = (TextBox)TextCtrl(fac.EmergencyPhone ?? "", v => { fac.EmergencyPhone = v.Trim(); });
            sosPhoneBox.FontWeight = FontWeights.Bold;
            sosPhoneBox.Height = 24;
            Grid.SetColumn(sosPhoneBox, 1);
            sosRow.Children.Add(sosPhoneBox);
            radioStack.Children.Add(sosRow);

            var tblHeader = new Grid { Margin = new Thickness(0, 0, 0, 3) };
            tblHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
            tblHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            tblHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
            tblHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            tblHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(25) });
            void AddHdrLbl(string txt, int col)
            {
                var t = new TextBlock { Text = txt, Foreground = BrushMutedText, FontSize = 8.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 2, 0) };
                Grid.SetColumn(t, col);
                tblHeader.Children.Add(t);
            }
            AddHdrLbl("Rola / Kanał", 0);
            AddHdrLbl("Pasmo", 1);
            AddHdrLbl("Częstotliwość / CH", 2);
            AddHdrLbl("CTCSS / DCS / TG", 3);
            radioStack.Children.Add(tblHeader);

            var noChannelsNote = Note("Brak kanałów — dodaj je, jeśli mają trafić do paczki i na plakat.");
            radioStack.Children.Add(noChannelsNote);

            var channelsRowsStack = new StackPanel();
            void RebuildVoiceChannelsRows()
            {
                channelsRowsStack.Children.Clear();
                bool any = fac.VoiceChannels.Count > 0;
                tblHeader.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
                noChannelsNote.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
                foreach (var ch in fac.VoiceChannels.ToList())
                {
                    var capturedCh = ch;
                    var rGrid = new Grid { Margin = new Thickness(0, 0, 0, 3) };
                    rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star) });
                    rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
                    rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });
                    rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
                    rGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(25) });

                    var roleBox = (TextBox)TextCtrl(capturedCh.RoleName, v => { capturedCh.RoleName = v; });
                    roleBox.Height = 23; roleBox.FontSize = 9.5; roleBox.Padding = new Thickness(3, 0, 3, 0); roleBox.Margin = new Thickness(0, 0, 3, 0);
                    roleBox.ToolTip = capturedCh.RoleName;

                    var bandCombo = (ComboBox)ComboCtrl(new[] { "PMR", "VHF/UHF", "DMR" }, string.IsNullOrWhiteSpace(capturedCh.BandType) ? "PMR" : capturedCh.BandType, win, v => { capturedCh.BandType = v; });
                    bandCombo.Height = 23; bandCombo.FontSize = 9; bandCombo.Margin = new Thickness(0, 0, 3, 0);

                    var freqBox = (TextBox)TextCtrl(capturedCh.FreqMhz, v => { capturedCh.FreqMhz = v; });
                    freqBox.Height = 23; freqBox.FontSize = 9.5; freqBox.Padding = new Thickness(3, 0, 3, 0); freqBox.Margin = new Thickness(0, 0, 3, 0);
                    freqBox.ToolTip = "Np. CH 1 (446.00625) albo 446.006 MHz";

                    var toneBox = (TextBox)TextCtrl(capturedCh.ToneOrCode, v => { capturedCh.ToneOrCode = v; });
                    toneBox.Height = 23; toneBox.FontSize = 9.5; toneBox.Padding = new Thickness(3, 0, 3, 0);
                    toneBox.ToolTip = "Np. CTCSS 67.0 Hz, DCS 023 albo CC1 TS1 TG99";

                    var btnDelCh = CreateSmallRedMinusButton($"Usuń kanał: {capturedCh.RoleName}", () =>
                    {
                        fac.VoiceChannels.Remove(capturedCh);
                        MarkDirty();
                        RebuildVoiceChannelsRows();
                    });

                    Grid.SetColumn(roleBox, 0);
                    Grid.SetColumn(bandCombo, 1);
                    Grid.SetColumn(freqBox, 2);
                    Grid.SetColumn(toneBox, 3);
                    Grid.SetColumn(btnDelCh, 4);

                    rGrid.Children.Add(roleBox);
                    rGrid.Children.Add(bandCombo);
                    rGrid.Children.Add(freqBox);
                    rGrid.Children.Add(toneBox);
                    rGrid.Children.Add(btnDelCh);
                    channelsRowsStack.Children.Add(rGrid);
                }
            }

            btnAddChan.Click += (_, __) =>
            {
                // Nowy wiersz bez wymyślonej częstotliwości i tonu — wpisuje je organizator.
                fac.VoiceChannels.Add(new VoiceChannelModel
                {
                    RoleName = $"Kanał {fac.VoiceChannels.Count + 1}",
                    BandType = "PMR",
                    FreqMhz = "",
                    ToneOrCode = ""
                });
                MarkDirty();
                RebuildVoiceChannelsRows();
            };

            RebuildVoiceChannelsRows();
            radioStack.Children.Add(channelsRowsStack);
            radioCard.Child = radioStack;
            mainStack.Children.Add(radioCard);

            // ── Kanał Meshtastic: radio LoRa, nazwa, klucz ──
            var meshCard = SubCard(BrushTileBorder);
            var meshStack = new StackPanel();
            meshStack.Children.Add(SubTitle("Kanał Meshtastic", Brushes.White));
            meshStack.Children.Add(Note("Kanał, którym telefony i płytki tej strony wymieniają pozycje i wiadomości."));

            var meshRow1 = new UniformGrid { Columns = 3 };
            string regionInit = LoraRegionSpec.Normalize(fac.LoraRegion);
            var regionItems = LoraRegionSpec.Options.ToList();
            if (!regionItems.Contains(regionInit)) regionItems.Add(regionInit);
            meshRow1.Children.Add(FieldBox("Region", ComboCtrl(regionItems.ToArray(), regionInit, win, v => { fac.LoraRegion = v; Current.LoraRegion = v; })));
            string presetInit = string.IsNullOrWhiteSpace(fac.LoraModemPreset) ? "SHORT_FAST" : fac.LoraModemPreset.Trim().ToUpperInvariant();
            var presetItems = new List<string> { "SHORT_FAST", "MEDIUM_FAST", "MEDIUM_SLOW", "LONG_FAST" };
            if (!presetItems.Contains(presetInit)) presetItems.Add(presetInit);
            meshRow1.Children.Add(FieldBox("Modem preset", ComboCtrl(presetItems.ToArray(), presetInit, win, v => { fac.LoraModemPreset = v; Current.LoraModemPreset = v; })));
            meshRow1.Children.Add(FieldBox("Hop limit (1–7)", IntCtrl(fac.HopLimit, v => { fac.HopLimit = Math.Clamp(v, 1, 7); })));
            meshStack.Children.Add(meshRow1);

            var chNameCheck = CheckLine();
            var chLinkCheck = CheckLine();
            var keyCheck = CheckLine();
            void UpdateKeyCheck()
            {
                if (MeshChannelLinkSpec.IsChannelLink(fac.ChannelUrl))
                    ShowCheck(keyCheck, null, IsEnglish() ? "The channel and its key come from the link above." : "Kanał i jego klucz pochodzą z linku powyżej.");
                else
                    ShowCheck(keyCheck, ChannelKeySpec.Describe(fac.Psk, IsEnglish()), ChannelKeySpec.OkText(fac.Psk, IsEnglish()));
            }

            var meshRow2 = new UniformGrid { Columns = 2 };
            var chNameBox = (TextBox)TextCtrl(fac.ChannelName, v =>
            {
                fac.ChannelName = v.Trim();
                SyncActiveFactionToDefaultModel();
                ShowCheck(chNameCheck, ChannelNameSpec.Describe(fac.ChannelName, IsEnglish()));
            });
            var chLinkBox = (TextBox)TextCtrl(fac.ChannelUrl, v =>
            {
                fac.ChannelUrl = v.Trim();
                ShowCheck(chLinkCheck, MeshChannelLinkSpec.Describe(fac.ChannelUrl, IsEnglish()));
                UpdateKeyCheck();
            });
            chLinkBox.ToolTip = "Opcjonalnie: link kanału skopiowany z aplikacji Meshtastic (https://meshtastic.org/e/#…). Zastępuje kanał zbudowany z nazwy i klucza.";
            meshRow2.Children.Add(FieldBox("Nazwa kanału (do 11 znaków)", chNameBox));
            meshRow2.Children.Add(FieldBox("Własny link kanału (opcjonalnie)", chLinkBox));
            meshStack.Children.Add(meshRow2);
            meshStack.Children.Add(chNameCheck);
            meshStack.Children.Add(chLinkCheck);

            var pskGrid = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            pskGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pskGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            var pskBox = (TextBox)TextCtrl(fac.Psk, v =>
            {
                fac.Psk = v.Trim();
                SyncActiveFactionToDefaultModel();
                UpdateKeyCheck();
            });
            pskBox.FontFamily = new FontFamily("Consolas");
            var fPsk = FieldBox("Klucz kanału PSK (Base64, AES-256):", pskBox);
            Grid.SetColumn(fPsk, 0); pskGrid.Children.Add(fPsk);
            var btnRoll = new Button
            {
                Content = "🎲 Losuj klucz",
                Height = 26,
                Margin = new Thickness(0, 14, 0, 5),
                Background = BrushInputBg,
                Foreground = BrushAccent,
                BorderBrush = BrushAccent,
                BorderThickness = new Thickness(1),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                ToolTip = "Nowy losowy klucz AES-256. Telefony i płytki z poprzednim kluczem przestaną słyszeć ten kanał."
            };
            btnRoll.Click += (_, __) =>
            {
                fac.Psk = TacticalConfigModel.GenerateRandomBase64Psk();
                pskBox.Text = fac.Psk;
                MarkDirty();
                SyncActiveFactionToDefaultModel();
                UpdateKeyCheck();
            };
            Grid.SetColumn(btnRoll, 1); pskGrid.Children.Add(btnRoll);
            meshStack.Children.Add(pskGrid);
            meshStack.Children.Add(keyCheck);

            var usbBtn = SmallActBtn("🔌 Programuj płytki USB tej strony", () => MeshtasticUsbProvisionerView.ShowUsbProvisionerForFaction(win, fac.Name));
            usbBtn.HorizontalAlignment = HorizontalAlignment.Left;
            usbBtn.Padding = new Thickness(10, 0, 10, 0);
            usbBtn.Margin = new Thickness(0, 4, 0, 0);
            meshStack.Children.Add(usbBtn);
            meshCard.Child = meshStack;
            mainStack.Children.Add(meshCard);

            ShowCheck(chNameCheck, ChannelNameSpec.Describe(fac.ChannelName, english));
            ShowCheck(chLinkCheck, MeshChannelLinkSpec.Describe(fac.ChannelUrl, english));
            UpdateKeyCheck();

            // Plakat A4 (co na nim jest i jaki kod) ustawia się w oknie „Rozdaj paczkę” — razem z linkiem z chmury i Wi-Fi.

            // ── Folder paczki, rozdawanie, budowanie paczki tej strony ──
            var bottomBtnsGrid = new UniformGrid { Columns = 3 };
            var btnFolders = new Button
            {
                Content = "📂 Folder paczki",
                Height = 30,
                Margin = new Thickness(0, 0, 4, 0),
                Background = new SolidColorBrush(Color.FromRgb(18, 46, 56)),
                Foreground = Brushes.White,
                BorderBrush = BrushAccent,
                BorderThickness = new Thickness(1.2),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                ToolTip = "Otwiera folder out\\<STRONA>\\ — tam Builder zapisuje paczkę .ftak, plakat i rozkaz tej strony."
            };
            var btnHandOut = new Button
            {
                Content = "📤 Rozdaj paczkę",
                Height = 30,
                Margin = new Thickness(2, 0, 2, 0),
                Background = new SolidColorBrush(Color.FromRgb(22, 54, 66)),
                Foreground = Brushes.White,
                BorderBrush = BrushAccent,
                BorderThickness = new Thickness(1.2),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                ToolTip = "Wi-Fi z tego komputera, link z chmury, plik albo plakat A4 z kodem QR tej strony."
            };
            var btnBuildSide = new Button
            {
                Content = "⚡ Zbuduj paczkę strony",
                Height = 30,
                Margin = new Thickness(4, 0, 0, 0),
                Background = BrushButtonAccent,
                Foreground = BrushDarkFg,
                BorderThickness = new Thickness(0),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                ToolTip = "Buduje paczkę tylko tej strony z tego, co widać na ekranie."
            };

            btnFolders.Click += (_, __) =>
            {
                try
                {
                    BuilderCoreSidebarAndProjectEngine.EnsureUnifiedSourceDirectoryStructure(win);
                    string facOutDir = GetFactionOutputDirectory(win, fac.Name);
                    Directory.CreateDirectory(facOutDir);
                    TryOpenFolderInExplorer(facOutDir);
                }
                catch { }
            };
            btnHandOut.Click += (_, __) =>
            {
                try { PackageDistributionWindow.Show(win, fac.Name); }
                catch (Exception ex) { MessageBox.Show(win, "Nie udało się otworzyć okna „Rozdaj paczkę”: " + ex.Message, "Field TAK Hub", MessageBoxButton.OK, MessageBoxImage.Warning); }
            };
            btnBuildSide.Click += async (_, __) =>
            {
                try
                {
                    btnBuildSide.IsEnabled = false;
                    await CleanFactionPackageEngine.BuildIsolatedFactionPackagesAsync(win, fac.Name, openDistributionAfter: false);
                }
                catch { }
                finally
                {
                    btnBuildSide.IsEnabled = true;
                }
            };

            bottomBtnsGrid.Children.Add(btnFolders);
            bottomBtnsGrid.Children.Add(btnHandOut);
            bottomBtnsGrid.Children.Add(btnBuildSide);
            mainStack.Children.Add(bottomBtnsGrid);

            outerCard.Child = mainStack;
            return outerCard;
        }

        internal static string ShowRgbColorPickerDialog(Window owner, string factionName, string initialHex)
        {
            Color initColor = Color.FromRgb(38, 132, 255);
            try { initColor = (Color)ColorConverter.ConvertFromString(initialHex); } catch { }
            byte r = initColor.R, g = initColor.G, b = initColor.B;
            string selectedHex = $"#{r:X2}{g:X2}{b:X2}"; bool confirmed = false;

            var dlg = new Window { Title = $"Paleta RGB — {factionName}", Width = 410, Height = 360, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner, Background = BrushCardBg, Foreground = Brushes.White, ResizeMode = ResizeMode.NoResize, WindowStyle = WindowStyle.ToolWindow };
            var root = new StackPanel { Margin = new Thickness(16) };
            var previewBorder = new Border { Height = 38, CornerRadius = new CornerRadius(6), Background = CreateFrozenBrush(r, g, b), BorderBrush = BrushAccent, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 10) };
            var previewText = new TextBlock { Text = $"{factionName} ({selectedHex})", Foreground = Brushes.White, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            previewBorder.Child = previewText; root.Children.Add(previewBorder);

            var swatchesWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            string[] presets = { "#2684FF", "#EB4034", "#F5B82E", "#2ECC71", "#9B59B6", "#1FE0C5", "#E67E22", "#E84393", "#00CEC9", "#FFFFFF" };
            Slider sR = null, sG = null, sB = null; TextBox hexBox = null; bool updating = false;

            void UpdateFromRgb()
            {
                if (updating) return; updating = true;
                selectedHex = $"#{r:X2}{g:X2}{b:X2}";
                previewBorder.Background = CreateFrozenBrush(r, g, b); previewText.Text = $"{factionName} ({selectedHex})";
                if (sR != null) sR.Value = r; if (sG != null) sG.Value = g; if (sB != null) sB.Value = b;
                if (hexBox != null) hexBox.Text = selectedHex;
                updating = false;
            }

            foreach (var pHex in presets)
            {
                var swBtn = new Button { Width = 28, Height = 22, Margin = new Thickness(0, 0, 6, 4), Background = BrushFromHex(pHex, initColor), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
                string cap = pHex;
                swBtn.Click += (_, __) => { try { var c = (Color)ColorConverter.ConvertFromString(cap); r = c.R; g = c.G; b = c.B; UpdateFromRgb(); } catch { } };
                swatchesWrap.Children.Add(swBtn);
            }
            root.Children.Add(swatchesWrap);

            UIElement MakeSlider(string label, byte initVal, out Slider slOut, Action<byte> onVal)
            {
                var rg = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });
                var lbl = new TextBlock { Text = label, Foreground = Brushes.White, FontSize = 11 };
                var valTxt = new TextBlock { Text = initVal.ToString(), Foreground = BrushAccent, FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Right };
                var sl = new Slider { Minimum = 0, Maximum = 255, Value = initVal, IsMoveToPointEnabled = true };
                sl.ValueChanged += (_, e) => { byte v = (byte)Math.Clamp((int)Math.Round(e.NewValue), 0, 255); valTxt.Text = v.ToString(); onVal(v); UpdateFromRgb(); };
                slOut = sl; Grid.SetColumn(lbl, 0); Grid.SetColumn(sl, 1); Grid.SetColumn(valTxt, 2);
                rg.Children.Add(lbl); rg.Children.Add(sl); rg.Children.Add(valTxt);
                return rg;
            }
            root.Children.Add(MakeSlider("Red (R):", r, out sR, v => r = v));
            root.Children.Add(MakeSlider("Green (G):", g, out sG, v => g = v));
            root.Children.Add(MakeSlider("Blue (B):", b, out sB, v => b = v));

            hexBox = (TextBox)TextCtrl(selectedHex, txt =>
            {
                if (updating) return;
                try { var c = (Color)ColorConverter.ConvertFromString(txt.Trim()); r = c.R; g = c.G; b = c.B; UpdateFromRgb(); } catch { }
            });
            root.Children.Add(FieldBox("Kod koloru #HEX:", hexBox));

            var btnBar = new UniformGrid { Columns = 2, Margin = new Thickness(0, 6, 0, 0) };
            var btnCancel = new Button { Content = "Anuluj", Height = 28, Margin = new Thickness(0, 0, 6, 0), Background = BrushItemBg, Foreground = Brushes.White, BorderBrush = BrushTileBorder, BorderThickness = new Thickness(1) };
            var btnOk = new Button { Content = "✓ Zastosuj RGB", Height = 28, Margin = new Thickness(6, 0, 0, 0), Background = BrushButtonAccent, Foreground = BrushDarkFg, FontWeight = FontWeights.Bold, BorderThickness = new Thickness(0) };
            btnCancel.Click += (_, __) => dlg.Close(); btnOk.Click += (_, __) => { confirmed = true; dlg.Close(); };
            btnBar.Children.Add(btnCancel); btnBar.Children.Add(btnOk);
            root.Children.Add(btnBar);
            dlg.Content = root; dlg.ShowDialog();
            return confirmed ? selectedHex : null;
        }

        private static void SyncActiveFactionToDefaultModel()
        {
            EnsureDefaultFactions();
            var active = _factions[0];
            Current.ActiveFaction = string.IsNullOrWhiteSpace(active.Name) ? "BLUFOR" : active.Name.Trim();
            Current.DefaultChannelName = string.IsNullOrWhiteSpace(active.ChannelName) ? "BLUFOR-MESH" : active.ChannelName.Trim();
            Current.DefaultPsk = string.IsNullOrWhiteSpace(active.Psk) ? Current.DefaultPsk : active.Psk.Trim();
            Current.DefaultFactionColorHex = string.IsNullOrWhiteSpace(active.ColorHex) ? "#2684FF" : active.ColorHex;
        }

        /// <summary>
        /// Folder source: ostatnio używany (zapisany w projekcie i sesji), a gdy go nie ma — domyślny projekt roboczy
        /// (Dokumenty\FieldTAKHub\Projects\Field-TAK-Package\source). Wcześniej Builder zgadywał folder z tekstu każdego
        /// pola w oknie i z pól klasy okna, a odświeżanie tworzyło „source” z plikiem klucza obok np. wybranej paczki .ftak.
        /// </summary>
        internal static string GetPrimarySourceDirectory(Window win)
        {
            if (!string.IsNullOrWhiteSpace(LastKnownSourceDir) && Directory.Exists(LastKnownSourceDir))
                return LastKnownSourceDir;

            string resolved;
            try { resolved = new WorkspaceService().EnsureDefaultProject().SourceDirectory; }
            catch { resolved = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "workspace", "source"); }
            LastKnownSourceDir = resolved;
            return resolved;
        }

        /// <summary>Klucz sieci Wi-Fi do kodów Wi-Fi w pliku projektu (etap 2).</summary>
        internal const string DistributionWifiJsonKey = "distributionWifi";

        /// <summary>Folder paczki strony: out\&lt;STRONA&gt;\ obok folderu source — ten sam, w którym buduje generator paczek.</summary>
        internal static string GetFactionOutputDirectory(Window win, string factionName)
        {
            string sourceDir = GetPrimarySourceDirectory(win);
            string parentDir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(sourceDir)) ?? AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(parentDir, "out", SanitizeFileName(factionName).ToUpperInvariant());
        }

        /// <summary>
        /// Stały token adresu Wi-Fi strony, zapisywany w projekcie: kod Wi-Fi na plakacie działa też po ponownym
        /// uruchomieniu Buildera. Powstaje przy pierwszym użyciu, nie przy wczytaniu — starsze projekty się nie zmieniają.
        /// </summary>
        internal static string EnsureLanToken(FactionProfileModel fac)
        {
            if (fac == null) return "";
            bool usedByOtherSide = _factions.Any(other => !ReferenceEquals(other, fac) && string.Equals(other.LanToken, fac.LanToken, StringComparison.Ordinal));
            if (!LanShareTokens.IsWellFormed(fac.LanToken) || usedByOtherSide)
            {
                fac.LanToken = LanShareTokens.NewToken();
                MarkDirty();
            }
            return fac.LanToken;
        }

        /// <summary>Nowy token strony — dotychczasowe kody i plakaty Wi-Fi tej strony przestają działać.</summary>
        internal static string RenewLanToken(FactionProfileModel fac)
        {
            if (fac == null) return "";
            fac.LanToken = LanShareTokens.NewToken();
            MarkDirty();
            return fac.LanToken;
        }

        /// <summary>Pole nazwy wydarzenia w sekcji 1 — po nazwie z XAML (x:Name="NameBox"), nie po sąsiednim napisie.</summary>
        private static TextBox FindEventNameBox(Window win)
        {
            if (_cachedEventNameBox != null) return _cachedEventNameBox;
            if (win?.FindName("NameBox") is not TextBox box) return null;
            _cachedEventNameBox = box;
            if (!(bool)box.GetValue(IsHookedProperty))
            {
                box.SetValue(IsHookedProperty, true);
                box.TextChanged += (_, __) =>
                {
                    SavedEventName = SanitizeFileName(box.Text.Trim());
                    MarkDirty();
                };
            }
            return box;
        }

        internal static string GetEventNameFromWindow(Window win)
        {
            var box = FindEventNameBox(win ?? _mainHostWindow);
            if (box != null && !string.IsNullOrWhiteSpace(box.Text))
                return SanitizeFileName(box.Text.Trim());
            return !string.IsNullOrWhiteSpace(SavedEventName) ? SavedEventName : "Operacja_TAK";
        }

        private static void SetEventNameInWindow(Window win, string eventName)
        {
            if (string.IsNullOrWhiteSpace(eventName)) return;
            var box = FindEventNameBox(win ?? _mainHostWindow);
            if (box != null && !string.Equals(box.Text, eventName, StringComparison.Ordinal)) box.Text = eventName;
        }

        internal static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Operacja_TAK";
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name;
        }

        /// <summary>Folder nakładek strony (source\factions\&lt;strona&gt;). Bez przykładowego pliku strefa_&lt;strona&gt;.kml.</summary>
        private static void EnsureFactionFoldersInitialized(string sourceDir, List<(string SideLower, string ColorHex)> sides)
        {
            try
            {
                string factionsRoot = Path.Combine(sourceDir, "factions");
                foreach (var item in sides)
                {
                    if (string.IsNullOrWhiteSpace(item.SideLower)) continue;
                    Directory.CreateDirectory(Path.Combine(factionsRoot, item.SideLower));
                }
            }
            catch { }
        }

        /// <summary>
        /// Usuwa przykładowe nakładki strefa_&lt;strona&gt;.kml (punkt „HQ” w stałym miejscu), które Builder kiedyś sam
        /// tworzył i które jechały w paczkach stron. Tylko pliki nietknięte — o tej samej nazwie i dokładnie tej samej treści.
        /// </summary>
        internal static void RemoveGeneratedSampleOverlays(string sourceDir)
        {
            try
            {
                string factionsRoot = Path.Combine(sourceDir ?? "", "factions");
                if (!Directory.Exists(factionsRoot)) return;
                foreach (string sideDir in Directory.GetDirectories(factionsRoot))
                {
                    string side = Path.GetFileName(sideDir);
                    string candidate = Path.Combine(sideDir, SampleDataSpec.SampleOverlayFileName(side));
                    if (!File.Exists(candidate) || new FileInfo(candidate).Length > 4096) continue;
                    try
                    {
                        string content = File.ReadAllText(candidate, Encoding.UTF8);
                        if (SampleDataSpec.IsGeneratedSampleOverlay(Path.GetFileName(candidate), side, content))
                            File.Delete(candidate);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static JsonArray SerializeVoiceChannelsToJsonArray(List<VoiceChannelModel> channels)
        {
            var arr = new JsonArray();
            if (channels == null) return arr;
            foreach (var ch in channels)
            {
                arr.Add(new JsonObject
                {
                    ["roleName"] = ch.RoleName ?? "",
                    ["bandType"] = ch.BandType ?? "PMR",
                    ["freqMhz"] = ch.FreqMhz ?? "",
                    ["toneOrCode"] = ch.ToneOrCode ?? ""
                });
            }
            return arr;
        }

        internal static void DrawCenteredText(DrawingContext dc, string text, double fontSize, Brush brush, double centerX, double y, bool bold)
        {
            var ft = new FormattedText(text ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), fontSize, brush, 1.0);
            dc.DrawText(ft, new Point(centerX - ft.Width / 2.0, y));
        }

        internal static void DrawLeftText(DrawingContext dc, string text, double fontSize, Brush brush, double x, double y, bool bold)
        {
            var ft = new FormattedText(text ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), fontSize, brush, 1.0);
            dc.DrawText(ft, new Point(x, y));
        }

        internal static void TryOpenFolderInExplorer(string folderPath)
        {
            try { if (Directory.Exists(folderPath)) Process.Start(new ProcessStartInfo { FileName = folderPath, UseShellExecute = true }); } catch { }
        }

        /// <summary>
        /// Pole „Ważność paczek” (sekcja 1, x:Name="PackageExpiryBox") — jedyne miejsce ustawiania ważności.
        /// Wcześniej każde pole o nazwie z „expir” w oknie (także „Ważność kodu QR”) i pole ważności w karcie
        /// każdej strony nadpisywały tę samą wartość, a początkowe „24” na ekranie w ogóle do niej nie trafiało.
        /// </summary>
        private static void HookPackageValidityBox(Window win)
        {
            if (win?.FindName("PackageExpiryBox") is not TextBox box || (bool)box.GetValue(IsHookedProperty)) return;
            box.SetValue(IsHookedProperty, true);
            box.ToolTip = "Liczba godzin od zbudowania paczki. 0 — paczka nie wygasa.";
            box.TextChanged += (_, __) =>
            {
                bool valid = PackageValiditySpec.TryParseHours(box.Text, out int hours);
                box.BorderBrush = valid ? BrushInputBorder : BrushRedMinus;
                if (!valid || _syncingValidity) return;
                if (Current.PackageValidityHours == hours && Current.QrValidityHours == hours) return;
                Current.PackageValidityHours = hours;
                Current.QrValidityHours = hours;
                MarkDirty();
            };
        }

        /// <summary>Pole „Ważność paczek” pokazuje wartość z projektu (po wczytaniu projektu albo sesji).</summary>
        private static void SyncValidityBoxFromModel(Window win)
        {
            if (win?.FindName("PackageExpiryBox") is not TextBox box) return;
            string text = Current.PackageValidityHours.ToString(CultureInfo.InvariantCulture);
            if (box.Text == text) return;
            bool previous = _syncingValidity;
            _syncingValidity = true;
            try { box.Text = text; }
            finally { _syncingValidity = previous; }
        }

        private class SourceStats
        {
            public string SourcePath = "";
            public int FileCount;
            public long TotalBytes, MapsBytes, PluginsBytes, ConfigBytes, TacticalBytes, OtherBytes;

            /// <summary>Pliki folderu source (ścieżka względna, rozmiar) — karta „Status paczki”.</summary>
            public List<SourceFileEntry> Files = new List<SourceFileEntry>();

            /// <summary>Zbudowane paczki .ftak z folderu out\ obok source — karta „Ostatnie paczki .ftak”.</summary>
            public List<BuiltPackageEntry> Packages = new List<BuiltPackageEntry>();
        }

        /// <summary>
        /// Przegląd folderu source dla karty „Status paczki”. Tylko odczyt — wcześniej zapisywał też plik
        /// tactical_config.json (z kluczem PSK pierwszej strony) do każdego folderu „source”, który dało się zgadnąć z okna.
        /// </summary>
        private static async Task<SourceStats> ForceSizeUpdateAsync(Window win)
        {
            var empty = new SourceStats();
            if (Application.Current == null || win == null) return empty;
            try
            {
                string sourceDir = GetPrimarySourceDirectory(win);
                var stats = await Task.Run(() => CalculateSourceFolderStats(sourceDir));
                UpdatePreviewCardLabels(win, stats);
                return stats;
            }
            catch { return empty; }
        }

        private static SourceStats CalculateSourceFolderStats(string sourceDir)
        {
            var stats = new SourceStats { SourcePath = sourceDir };
            if (string.IsNullOrWhiteSpace(sourceDir) || !Directory.Exists(sourceDir)) return stats;
            try
            {
                foreach (var file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
                {
                    string fileName = Path.GetFileName(file);
                    if (string.IsNullOrEmpty(fileName) || fileName.StartsWith(".") || fileName.StartsWith("README", StringComparison.OrdinalIgnoreCase) || fileName.EndsWith(".fthproj", StringComparison.OrdinalIgnoreCase) || fileName.Equals("last_session_state_v24.json", StringComparison.OrdinalIgnoreCase) || fileName.Equals("WORKSPACE_HELP.txt", StringComparison.OrdinalIgnoreCase)) continue;
                    long len = 0; try { len = new FileInfo(file).Length; } catch { continue; }
                    string rel = Path.GetRelativePath(sourceDir, file).Replace('\\', '/').ToLowerInvariant();
                    string ext = Path.GetExtension(fileName).ToLowerInvariant();
                    string nameLower = fileName.ToLowerInvariant();

                    stats.FileCount++; stats.TotalBytes += len;
                    stats.Files.Add(new SourceFileEntry(Path.GetRelativePath(sourceDir, file), len));
                    if (ext == ".apk" || rel.StartsWith("plugins/") || rel.StartsWith("wtyczki/")) stats.PluginsBytes += len;
                    else if (rel.StartsWith("maps/") || rel.StartsWith("mapy/") || rel.StartsWith("imagery/") || rel.StartsWith("tiles/") || ext == ".mbtiles" || ext == ".sqlite" || ext == ".sqlitedb" || ext == ".tif" || ext == ".tiff" || ext == ".geotiff" || ((ext == ".kmz" || ext == ".xml" || ext == ".pdf" || ext == ".png" || ext == ".jpg") && (nameLower.Contains("map") || nameLower.Contains("orto") || nameLower.Contains("lidar") || nameLower.Contains("topo") || nameLower.Contains("grg")))) stats.MapsBytes += len;
                    else if (rel.StartsWith("config/") || rel.StartsWith("certs/") || rel.StartsWith("cert/") || ext == ".json" || ext == ".pref" || ext == ".cfg" || ext == ".conf" || ext == ".ini" || ext == ".p12" || ext == ".pem" || ext == ".crt" || ext == ".cer" || ext == ".key" || nameLower == "server.txt") stats.ConfigBytes += len;
                    else if (rel.StartsWith("atak/") || rel.StartsWith("overlays/") || rel.StartsWith("factions/") || rel.StartsWith("data/") || ext == ".kml" || ext == ".kmz" || ext == ".gpx" || ext == ".cot" || ext == ".geojson" || ext == ".shp") stats.TacticalBytes += len;
                    else stats.OtherBytes += len;
                }
            }
            catch { }

            // Ten sam folder out\ co przy budowaniu paczek (BuildIsolatedFactionPackagesAsync): obok folderu source.
            try
            {
                string outBaseDir = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(sourceDir)) ?? AppDomain.CurrentDomain.BaseDirectory;
                string outRootDir = Path.Combine(outBaseDir, "out");
                if (Directory.Exists(outRootDir))
                {
                    foreach (string package in Directory.EnumerateFiles(outRootDir, "*.ftak", SearchOption.AllDirectories))
                    {
                        try
                        {
                            var info = new FileInfo(package);
                            stats.Packages.Add(new BuiltPackageEntry(info.FullName, info.Length, info.LastWriteTime));
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return stats;
        }

        /// <summary>
        /// Karty „Status paczki” i „Ostatnie paczki .ftak”. Karty „Podgląd zawartości” już nie ma — dublowała status
        /// i liczyła także pliki, których paczka nie zabiera (.tif, .pdf, .json).
        /// </summary>
        private static void UpdatePreviewCardLabels(Window win, SourceStats stats)
        {
            if (win == null || stats == null) return;
            PackageStatusView.Update(win, stats.Files, stats.Packages, GetFactionStatusEntries());
        }

        internal static UIElement FieldBox(string label, UIElement ctrl)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 5, 4) };
            sp.Children.Add(new TextBlock { Text = label, Foreground = BrushMutedText, FontSize = 9.5, Margin = new Thickness(0, 0, 0, 2), TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(ctrl);
            return sp;
        }

        internal static UIElement TextCtrl(string init, Action<string> onChg)
        {
            var tb = new TextBox { Text = init, Height = 25, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(5, 0, 5, 0), FontSize = 10.5, Background = BrushInputBg, Foreground = Brushes.White, BorderBrush = BrushInputBorder, BorderThickness = new Thickness(1) };
            tb.TextChanged += (_, __) => { MarkDirty(); onChg(tb.Text); };
            return tb;
        }

        internal static UIElement IntCtrl(int init, Action<int> onChg) => TextCtrl(init.ToString(), s => { if (int.TryParse(s.Trim(), out int v)) onChg(v); });

        internal static UIElement ComboCtrl(string[] items, string init, Window win, Action<string> onChg)
        {
            var cb = new ComboBox { ItemsSource = items, SelectedItem = init, Height = 25, FontSize = 10.5, VerticalContentAlignment = VerticalAlignment.Center, Tag = "INJECTED" };
            ApplyUnifiedComboBoxTheme(cb, win);
            cb.SelectionChanged += (_, __) => { if (cb.SelectedItem is string str) { MarkDirty(); onChg(str); } };
            return cb;
        }
    }
}

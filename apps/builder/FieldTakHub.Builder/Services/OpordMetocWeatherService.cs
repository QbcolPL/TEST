#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using FieldTakHub.Builder.Services.Shell;

namespace FieldTakHub.Builder.Services
{
    // =========================================================================
    // POGODA I ŚWIATŁO DNIA (METOC): prognoza Open-Meteo, Słońce i Księżyc liczone w Builderze
    // =========================================================================
    internal static class OpordMetocWeatherService
    {
        public static readonly HttpClient Http = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "FieldTakHub-OPORD-METOC/3.3");
            return c;
        }

        public static async Task<(bool Ok, double Lat, double Lon, string DisplayName)> GeocodeLocationAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return (false, 0, 0, "");
            try
            {
                string langParam = BuilderI18n.CurrentLang == "EN" ? "en" : "pl";
                string url = "https://geocoding-api.open-meteo.com/v1/search?name=" +
                             Uri.EscapeDataString(query.Trim()) + "&count=1&language=" + langParam + "&format=json";
                string json = await Http.GetStringAsync(url);
                if (JsonNode.Parse(json) is JsonObject root &&
                    root["results"] is JsonArray arr && arr.Count > 0 &&
                    arr[0] is JsonObject first)
                {
                    double lat = first["latitude"]?.GetValue<double>() ?? 0;
                    double lon = first["longitude"]?.GetValue<double>() ?? 0;
                    string name = first["name"]?.ToString() ?? query;
                    string admin = first["admin1"]?.ToString() ?? "";
                    string country = first["country_code"]?.ToString() ?? "";
                    string label = string.IsNullOrWhiteSpace(admin) ? name : (name + " (" + admin + ", " + country + ")");
                    return (true, lat, lon, label);
                }
            }
            catch { }
            return (false, 0, 0, "");
        }

        /// <summary>
        /// Pogoda dnia w punkcie. Bez internetu, bez danych na ten dzień albo dalej niż 16 dni naprzód wynik ma tylko Słońce
        /// i Księżyc (liczone w Builderze) i opis problemu. Wcześniej rozkaz dostawał wtedy wymyślone „umiarkowane
        /// zachmurzenie” i temperatury domyślne, nieodróżnialne od prawdziwej prognozy.
        /// </summary>
        public static async Task<(MetocValues Values, string Problem)> FetchAsync(double lat, double lon, string dateIso)
        {
            DateTime date = OpordScreenSpec.TryIsoDate(dateIso, out DateTime parsed) ? parsed : DateTime.Today;
            var sun = CalculateAstronomicalSunTimes(date, lat, lon);
            var moon = OpordScreenSpec.Moon(date);
            var values = new MetocValues(false, null, null, null, null, null, null, null, null, null, null, null, null, null,
                sun.Sunrise, sun.Sunset, sun.Bmnt, sun.Eent, moon.Phase, moon.Pct);
            string day = OpordScreenSpec.DateInputText(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

            double daysAhead = (date.Date - DateTime.Today).TotalDays;
            if (daysAhead > 15)
            {
                return (values, BuilderI18n.T(
                    "Prognoza pogody sięga 16 dni naprzód — na " + day + " Builder wpisał tylko Słońce i Księżyc.",
                    "The forecast covers 16 days ahead — for " + day + " the Builder filled in only the Sun and the Moon."));
            }

            try
            {
                // Archiwum Open-Meteo (ERA5) ma dane z kilkudniowym opóźnieniem — ostatni tydzień daje API prognozy,
                // które sięga do 92 dni wstecz.
                bool archive = daysAhead < -7;
                string daily = "weather_code,temperature_2m_max,temperature_2m_min,apparent_temperature_max,apparent_temperature_min," +
                               "sunrise,sunset,precipitation_sum,wind_speed_10m_max,wind_gusts_10m_max,wind_direction_10m_dominant" +
                               (archive ? "" : ",precipitation_probability_max");
                string isoDay = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string url = (archive ? "https://archive-api.open-meteo.com/v1/archive" : "https://api.open-meteo.com/v1/forecast") +
                    "?latitude=" + lat.ToString("0.0000", CultureInfo.InvariantCulture) +
                    "&longitude=" + lon.ToString("0.0000", CultureInfo.InvariantCulture) +
                    "&daily=" + daily +
                    "&hourly=relative_humidity_2m,cloud_cover,surface_pressure" +
                    "&timezone=auto&start_date=" + isoDay + "&end_date=" + isoDay;

                string raw = await Http.GetStringAsync(url);
                if (JsonNode.Parse(raw) is not JsonObject root || root["daily"] is not JsonObject days)
                {
                    return (values, BuilderI18n.T(
                        "Open-Meteo nie zwróciło prognozy na " + day + " — Builder wpisał tylko Słońce i Księżyc.",
                        "Open-Meteo returned no forecast for " + day + " — the Builder filled in only the Sun and the Moon."));
                }

                int? code = FirstInt(days["weather_code"] ?? days["weathercode"]);
                double? tMax = First(days["temperature_2m_max"]);
                double? tMin = First(days["temperature_2m_min"]);
                if (code == null && tMax == null && tMin == null)
                {
                    return (values, BuilderI18n.T(
                        "Open-Meteo nie ma jeszcze danych na " + day + " — Builder wpisał tylko Słońce i Księżyc.",
                        "Open-Meteo has no data for " + day + " yet — the Builder filled in only the Sun and the Moon."));
                }

                string sunrise = values.Sunrise, sunset = values.Sunset, bmnt = values.Bmnt, eent = values.Eent;
                if (DateTime.TryParse(FirstText(days["sunrise"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime sr))
                {
                    sunrise = sr.ToString("HH:mm", CultureInfo.InvariantCulture);
                    bmnt = sr.AddMinutes(-34).ToString("HH:mm", CultureInfo.InvariantCulture);
                }
                if (DateTime.TryParse(FirstText(days["sunset"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime ss))
                {
                    sunset = ss.ToString("HH:mm", CultureInfo.InvariantCulture);
                    eent = ss.AddMinutes(34).ToString("HH:mm", CultureInfo.InvariantCulture);
                }

                int? humidity = null, clouds = null;
                double? pressure = null;
                if (root["hourly"] is JsonObject hourly)
                {
                    double? h = Average(hourly["relative_humidity_2m"] ?? hourly["relativehumidity_2m"]);
                    double? c = Average(hourly["cloud_cover"] ?? hourly["cloudcover"]);
                    humidity = h.HasValue ? (int)Math.Round(h.Value) : null;
                    clouds = c.HasValue ? (int)Math.Round(c.Value) : null;
                    pressure = Average(hourly["surface_pressure"]);
                }
                double? windKmh = First(days["wind_speed_10m_max"] ?? days["windspeed_10m_max"]);
                double? gustKmh = First(days["wind_gusts_10m_max"] ?? days["windgusts_10m_max"]);

                var forecast = values with
                {
                    ForecastOk = true,
                    WeatherCode = code,
                    CloudsPct = clouds,
                    PressureHpa = pressure,
                    TempMin = tMin,
                    TempMax = tMax,
                    FeelsMin = First(days["apparent_temperature_min"]),
                    FeelsMax = First(days["apparent_temperature_max"]),
                    HumidityPct = humidity,
                    PrecipMm = First(days["precipitation_sum"]),
                    PrecipChancePct = FirstInt(days["precipitation_probability_max"]),
                    WindDeg = FirstInt(days["wind_direction_10m_dominant"] ?? days["winddirection_10m_dominant"]),
                    WindMs = windKmh / 3.6,
                    GustMs = gustKmh / 3.6,
                    Sunrise = sunrise,
                    Sunset = sunset,
                    Bmnt = bmnt,
                    Eent = eent
                };
                return (forecast, "");
            }
            catch (Exception)
            {
                return (values, BuilderI18n.T(
                    "Nie udało się pobrać prognozy — sprawdź połączenie z internetem. Builder wpisał tylko Słońce i Księżyc.",
                    "Could not download the forecast — check the internet connection. The Builder filled in only the Sun and the Moon."));
            }
        }

        private static (string Bmnt, string Sunrise, string Sunset, string Eent) CalculateAstronomicalSunTimes(DateTime date, double lat, double lon)
        {
            try
            {
                int dayOfYear = date.DayOfYear;
                double gamma = 2.0 * Math.PI / 365.0 * (dayOfYear - 1);
                double eqTime = 229.18 * (0.000075 + 0.001868 * Math.Cos(gamma) - 0.032077 * Math.Sin(gamma) - 0.014615 * Math.Cos(2 * gamma) - 0.040849 * Math.Sin(2 * gamma));
                double decl = 0.006918 - 0.399912 * Math.Cos(gamma) + 0.070257 * Math.Sin(gamma) - 0.006758 * Math.Cos(2 * gamma) + 0.000907 * Math.Sin(2 * gamma);
                double latRad = lat * Math.PI / 180.0;
                double zenithRad = 90.833 * Math.PI / 180.0;
                double cosHa = Math.Clamp((Math.Cos(zenithRad) / (Math.Cos(latRad) * Math.Cos(decl))) - Math.Tan(latRad) * Math.Tan(decl), -1.0, 1.0);
                double haDeg = Math.Acos(cosHa) * 180.0 / Math.PI;
                double tzOffsetHours = TimeZoneInfo.Local.GetUtcOffset(date).TotalHours;
                double srMinutes = 720.0 - 4.0 * (lon + haDeg) - eqTime + tzOffsetHours * 60.0;
                double ssMinutes = 720.0 - 4.0 * (lon - haDeg) - eqTime + tzOffsetHours * 60.0;

                TimeSpan srTs = TimeSpan.FromMinutes(Math.Clamp(srMinutes, 0, 1439));
                TimeSpan ssTs = TimeSpan.FromMinutes(Math.Clamp(ssMinutes, 0, 1439));
                TimeSpan bmntTs = TimeSpan.FromMinutes(Math.Clamp(srMinutes - 34, 0, 1439));
                TimeSpan eentTs = TimeSpan.FromMinutes(Math.Clamp(ssMinutes + 34, 0, 1439));

                return (
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", bmntTs.Hours, bmntTs.Minutes),
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", srTs.Hours, srTs.Minutes),
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", ssTs.Hours, ssTs.Minutes),
                    string.Format(CultureInfo.InvariantCulture, "{0:D2}:{1:D2}", eentTs.Hours, eentTs.Minutes)
                );
            }
            catch { return ("", "", "", ""); }
        }

        private static double? First(JsonNode n)
        {
            try
            {
                if (n is JsonArray a && a.Count > 0 && a[0] is JsonNode v &&
                    double.TryParse(v.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d))
                    return d;
            }
            catch { }
            return null;
        }

        private static int? FirstInt(JsonNode n)
        {
            double? d = First(n);
            return d.HasValue ? (int)Math.Round(d.Value) : null;
        }

        private static string FirstText(JsonNode n)
        {
            try { if (n is JsonArray a && a.Count > 0 && a[0] is JsonNode v) return v.ToString(); } catch { }
            return "";
        }

        private static double? Average(JsonNode n)
        {
            try
            {
                if (n is JsonArray a && a.Count > 0)
                {
                    var v = new List<double>();
                    foreach (var x in a)
                        if (x != null && double.TryParse(x.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) v.Add(d);
                    if (v.Count > 0) return v.Average();
                }
            }
            catch { }
            return null;
        }
    }
}

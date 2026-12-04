using System;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Input;

namespace HotkeyApp
{
    /// <summary>
    /// Вкладка «Погода» острова: Open-Meteo, без API-ключа.
    /// Город сначала геокодируется (name → координаты), затем запрашивается
    /// текущая погода и мин/макс на сегодня. Город запоминается в настройках.
    /// </summary>
    public partial class IslandWindow
    {
        private static readonly HttpClient WeatherHttp = new()
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        private bool _weatherLoaded; // загружали ли в этой сессии

        /// <summary>Ленивая инициализация вкладки: подставить город из настроек
        /// и один раз загрузить погоду.</summary>
        private void EnsureWeather()
        {
            if (CityBox.Text.Length == 0)
                CityBox.Text = SettingsService.Load().IslandWeatherCity;

            if (CityBox.Text.Trim().Length == 0)
                WeatherStatus.Text = "Укажите город и нажмите Enter";
            else if (!_weatherLoaded)
                _ = LoadWeatherAsync();
        }

        private async void RefreshWeather_Click(object sender, System.Windows.RoutedEventArgs e)
            => await LoadWeatherAsync();

        private async void CityBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await LoadWeatherAsync();
            }
        }

        private async System.Threading.Tasks.Task LoadWeatherAsync()
        {
            var city = CityBox.Text.Trim();
            if (city.Length == 0)
            {
                WeatherStatus.Text = "Укажите город и нажмите Enter";
                return;
            }

            SaveIslandSettings(s => s.IslandWeatherCity = city);
            WeatherStatus.Text = "Загружаю…";
            try
            {
                // 1. Город → координаты
                var geoJson = await WeatherHttp.GetStringAsync(
                    "https://geocoding-api.open-meteo.com/v1/search" +
                    $"?name={Uri.EscapeDataString(city)}&count=1&language=ru&format=json");
                using var geo = JsonDocument.Parse(geoJson);
                if (!geo.RootElement.TryGetProperty("results", out var results) ||
                    results.GetArrayLength() == 0)
                {
                    WeatherStatus.Text = $"Город «{city}» не найден";
                    return;
                }
                var place = results[0];
                double lat = place.GetProperty("latitude").GetDouble();
                double lon = place.GetProperty("longitude").GetDouble();
                var placeName = place.GetProperty("name").GetString() ?? city;
                var country = place.TryGetProperty("country", out var c) ? c.GetString() : null;

                // 2. Текущая погода + мин/макс на сегодня
                var inv = CultureInfo.InvariantCulture;
                var wxJson = await WeatherHttp.GetStringAsync(
                    "https://api.open-meteo.com/v1/forecast" +
                    $"?latitude={lat.ToString(inv)}&longitude={lon.ToString(inv)}" +
                    "&current=temperature_2m,relative_humidity_2m,apparent_temperature," +
                    "weather_code,wind_speed_10m,wind_direction_10m" +
                    "&daily=temperature_2m_max,temperature_2m_min" +
                    "&timezone=auto&forecast_days=1");
                using var wx = JsonDocument.Parse(wxJson);
                var cur = wx.RootElement.GetProperty("current");

                double temp = cur.GetProperty("temperature_2m").GetDouble();
                double feels = cur.GetProperty("apparent_temperature").GetDouble();
                int humidity = cur.GetProperty("relative_humidity_2m").GetInt32();
                double wind = cur.GetProperty("wind_speed_10m").GetDouble();
                int windDeg = cur.GetProperty("wind_direction_10m").GetInt32();
                int code = cur.GetProperty("weather_code").GetInt32();

                NowTemp.Text = $"{temp:0}°";
                NowDesc.Text = $"{DescribeWmo(code)}\nощущается {feels:0}°";
                WindText.Text = $"{wind:0} км/ч";
                WindDir.Text = Compass(windDeg);
                HumText.Text = $"{humidity} %";

                var daily = wx.RootElement.GetProperty("daily");
                double tMin = daily.GetProperty("temperature_2m_min")[0].GetDouble();
                double tMax = daily.GetProperty("temperature_2m_max")[0].GetDouble();
                TodayMinMax.Text = $"сегодня {tMin:0}…{tMax:0}°";

                WeatherStatus.Text = $"{placeName}" +
                    (country != null ? $", {country}" : "") +
                    $" · обновлено {DateTime.Now:HH:mm}";
                _weatherLoaded = true;
            }
            catch (Exception ex)
            {
                WeatherStatus.Text = "Не удалось загрузить: " + ex.Message;
            }
        }

        /// <summary>Код погоды WMO → короткое описание по-русски.</summary>
        private static string DescribeWmo(int code) => code switch
        {
            0 => "ясно",
            1 => "преимущественно ясно",
            2 => "переменная облачность",
            3 => "пасмурно",
            45 or 48 => "туман",
            51 or 53 or 55 => "морось",
            56 or 57 => "ледяная морось",
            61 or 63 or 65 => "дождь",
            66 or 67 => "ледяной дождь",
            71 or 73 or 75 or 77 => "снег",
            80 or 81 or 82 => "ливень",
            85 or 86 => "снегопад",
            95 => "гроза",
            96 or 99 => "гроза с градом",
            _ => "—"
        };

        /// <summary>Градусы → румб (С, СВ, В…).</summary>
        private static string Compass(int deg)
        {
            string[] names = { "С", "СВ", "В", "ЮВ", "Ю", "ЮЗ", "З", "СЗ" };
            return names[(int)Math.Round(deg / 45.0) % 8];
        }
    }
}

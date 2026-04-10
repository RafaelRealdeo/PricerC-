using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Pricer.Core
{
    public static class RateService
    {
        private const string FRED_API_KEY = ""; // optionnel

        private static readonly Dictionary<string, (double[] Tenors, double[] Rates)> Fallback = new()
        {
            ["USD"] = (new[] { 0.25, 0.5, 1.0, 2.0, 5.0, 10.0 }, new[] { 0.045, 0.046, 0.047, 0.045, 0.042, 0.041 }),
            ["EUR"] = (new[] { 0.25, 0.5, 1.0, 2.0, 5.0, 10.0 }, new[] { 0.034, 0.035, 0.036, 0.035, 0.032, 0.030 }),
            ["GBP"] = (new[] { 0.25, 0.5, 1.0, 2.0, 5.0, 10.0 }, new[] { 0.048, 0.049, 0.050, 0.047, 0.043, 0.041 }),
        };

        public static string GuessDevise(string ticker)
        {
            if (string.IsNullOrWhiteSpace(ticker)) return "USD";
            ticker = ticker.Trim().ToUpperInvariant();
            if (ticker.EndsWith(".PA") || ticker.EndsWith(".DE") || ticker.EndsWith(".MI") || ticker.EndsWith(".MC")) return "EUR";
            if (ticker.EndsWith(".L")) return "GBP";
            if (ticker.EndsWith(".TO")) return "CAD";
            if (ticker.EndsWith(".HK")) return "HKD";
            return "USD";
        }

        public static async Task<double> GetRiskFreeAsync(string devise, double Tyears)
        {
            devise = string.IsNullOrWhiteSpace(devise) ? "USD" : devise.ToUpperInvariant();
            Tyears = Math.Max(1.0 / 365.0, Tyears);

            if (!string.IsNullOrEmpty(FRED_API_KEY))
            {
                try
                {
                    if (devise == "USD")
                    {
                        string series = PickFredH15Series(Tyears);
                        double v = await FetchFredLatestPercentAsync(series);
                        return v / 100.0;
                    }
                    if (devise == "EUR" && Tyears >= 5.0)
                    {
                        double v = await FetchFredLatestPercentAsync("IRLTLT01DEM156N");
                        return v / 100.0;
                    }
                }
                catch { /* fallback */ }
            }

            if (!Fallback.TryGetValue(devise, out var curve)) curve = Fallback["USD"];
            return LinearInterp(curve.Tenors, curve.Rates, Tyears);
        }

        private static string PickFredH15Series(double T)
        {
            var map = new (double Tenor, string Series)[] {
                (0.25,"DGS3MO"),(0.5,"DGS6MO"),(1.0,"DGS1"),(2.0,"DGS2"),(3.0,"DGS3"),
                (5.0,"DGS5"),(7.0,"DGS7"),(10.0,"DGS10"),(20.0,"DGS20"),(30.0,"DGS30"),
            };
            return map.OrderBy(x => Math.Abs(x.Tenor - T)).First().Series;
        }

        private static async Task<double> FetchFredLatestPercentAsync(string series)
        {
            using var http = new HttpClient();
            string url = $"https://api.stlouisfed.org/fred/series/observations?series_id={series}&api_key={FRED_API_KEY}&file_type=json&sort_order=desc";
            using var resp = await http.GetAsync(url);
            resp.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync());
            var obs = doc.RootElement.GetProperty("observations").EnumerateArray().First();
            string sval = obs.GetProperty("value").GetString() ?? "NaN";
            if (!double.TryParse(sval, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                throw new Exception("FRED parse error");
            return val; // %
        }

        private static double LinearInterp(double[] xs, double[] ys, double x)
        {
            if (x <= xs[0]) return ys[0];
            if (x >= xs[^1]) return ys[^1];
            for (int i = 0; i < xs.Length - 1; i++)
                if (x >= xs[i] && x <= xs[i + 1])
                    return ys[i] + (x - xs[i]) * (ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]);
            return ys[^1];
        }
    }
}

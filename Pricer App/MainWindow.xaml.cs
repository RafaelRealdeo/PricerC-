using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Pricer.Core;          // <-- ton moteur
using ScottPlot;            // ScottPlot v5 (nuget ScottPlot.WPF installé)

namespace Pricer_App
{
    public partial class MainWindow : Window
    {
        // -------------------- état appli --------------------
        private readonly Portfolio _portfolio = new();
        private readonly ObservableCollection<OptionRow> _rows = new();

        private static readonly HttpClient http = new(new HttpClientHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip
                                   | System.Net.DecompressionMethods.Deflate
                                   | System.Net.DecompressionMethods.Brotli,
            UseCookies = true,
            CookieContainer = new System.Net.CookieContainer()
        })
        { Timeout = TimeSpan.FromSeconds(30) };

        private const string FRED_API_KEY = "e26442a5dbf1246d1f031b48d9f7636a";

        public MainWindow()
        {
            InitializeComponent();
            GridOptions.ItemsSource = _rows;
        }

        // -------------------- UI helpers --------------------
        private (double S, double K, double T, double r, double q, double sigma, string type, string ticker, string ccy) ReadInputs()
        {
            var ci = CultureInfo.InvariantCulture;
            string type = ((ComboBoxItem)TypeBox.SelectedItem).Content?.ToString() ?? "C";
            string ticker = TickerBox.Text.Trim().ToUpperInvariant();
            string ccy = CcyBox.Text.Trim().ToUpperInvariant();

            double s = double.Parse(SpotBox.Text.Replace(',', '.'), ci);
            double k = double.Parse(StrikeBox.Text.Replace(',', '.'), ci);
            double t = double.Parse(TBox.Text.Replace(',', '.'), ci);
            double r = double.Parse(RateBox.Text.Replace(',', '.'), ci);
            double q = double.Parse(QBox.Text.Replace(',', '.'), ci);
            double v = double.Parse(VolBox.Text.Replace(',', '.'), ci);

            return (s, k, t, r, q, v, type, ticker, ccy);
        }

        private static double[] Linspace(double min, double max, int count)
        {
            if (count <= 1) return new[] { min };
            double step = (max - min) / (count - 1);
            double[] xs = new double[count];
            for (int i = 0; i < count; i++) xs[i] = min + i * step;
            return xs;
        }

        // -------------------- Boutons "Nouvelle option" --------------------
        private async void FetchRate_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var (_, _, T, _, _, _, _, _, ccy) = ReadInputs();
                if (ccy == "USD")
                {
                    var r = await GetUsdRateNearestAsync(T, FRED_API_KEY);
                    RateBox.Text = (r.RatePct / 100.0).ToString("0.####", CultureInfo.InvariantCulture);
                    MessageBox.Show($"USD {r.Tenor} {r.RatePct:F4}% — {r.Source} ({r.Date})", "Taux sans risque");
                }
                else // par défaut EUR
                {
                    var r = await GetEurRateNearestAsync(T);
                    RateBox.Text = (r.RatePct / 100.0).ToString("0.####", CultureInfo.InvariantCulture);
                    MessageBox.Show($"EUR {r.Tenor} {r.RatePct:F4}% — {r.Source} ({r.Date})", "Taux sans risque");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Échec récupération taux", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void InferCcy_Click(object sender, RoutedEventArgs e)
        {
            string t = TickerBox.Text.Trim().ToUpperInvariant();
            string? ccy = InferCurrencyFromTicker(t);
            if (ccy is null)
                MessageBox.Show("Devise non détectée automatiquement. Saisis EUR ou USD.", "Info");
            else
                CcyBox.Text = ccy;
        }

        private void AddOption_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var (S, K, T, r, q, sigma, type, ticker, ccy) = ReadInputs();

                var opt = new Option
                {
                    Type = type,
                    Ticker = ticker,
                    Ccy = ccy,
                    Spot = S,
                    Strike = K,
                    T = T,
                    R = r,
                    Q = q,
                    Sigma = sigma
                };

                _portfolio.AddOption(opt);

                // prix BS/MC au spot (MC paths depuis la boîte)
                int nPaths = ParseInt(MCBox.Text, 100000);
                bool isCall = type == "C";
                double priceBS = isCall
                    ? BlackScholes.CallPrice(S, K, T, r, q, sigma)
                    : BlackScholes.PutPrice(S, K, T, r, q, sigma);
                double priceMC = isCall
                    ? MonteCarlo.CallPrice(S, K, T, r, q, sigma, nPaths)
                    : MonteCarlo.PutPrice(S, K, T, r, q, sigma, nPaths);

                _rows.Add(new OptionRow
                {
                    Index = _rows.Count + 1,
                    Type = type,
                    Ticker = ticker,
                    Ccy = ccy,
                    Spot = S,
                    Strike = K,
                    T = T,
                    Q = q,
                    Sigma = sigma,
                    R = r,
                    PriceBS = priceBS,
                    PriceMC = priceMC
                });

                UpdateTotalLabel();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Entrée invalide", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearInputs_Click(object sender, RoutedEventArgs e)
        {
            SpotBox.Text = "100";
            StrikeBox.Text = "100";
            TBox.Text = "1";
            RateBox.Text = "0.02";
            QBox.Text = "0";
            VolBox.Text = "0.2";
            TickerBox.Text = "AAPL";
            CcyBox.Text = "USD";
            TypeBox.SelectedIndex = 0;
        }

        // -------------------- Groupe "Portefeuille" --------------------
        private void Recalc_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;

            int nPaths = ParseInt(MCBox.Text, 100000);
            _rows.Clear();

            int idx = 1;
            foreach (var o in _portfolio.Options)
            {
                bool isCall = o.Type == "C";
                double priceBS = isCall
                    ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                    : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
                double priceMC = isCall
                    ? MonteCarlo.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma, nPaths)
                    : MonteCarlo.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma, nPaths);

                _rows.Add(new OptionRow
                {
                    Index = idx++,
                    Type = o.Type,
                    Ticker = o.Ticker,
                    Ccy = o.Ccy,
                    Spot = o.Spot,
                    Strike = o.Strike,
                    T = o.T,
                    Q = o.Q,
                    Sigma = o.Sigma,
                    R = o.R,
                    PriceBS = priceBS,
                    PriceMC = priceMC
                });
            }

            UpdateTotalLabel();
        }

        private void Parity_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0)
            {
                MessageBox.Show("Aucune option.", "Parité");
                return;
            }

            var o = _portfolio.Options[0];
            double C = BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
            double P = BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
            double lhs = C - P;
            double rhs = o.Spot * Math.Exp(-o.Q * o.T) - o.Strike * Math.Exp(-o.R * o.T);
            double gap = lhs - rhs;
            double rel = Math.Abs(gap) / Math.Max(1.0, Math.Abs(rhs));

            string msg =
                $"C - P = {lhs:F6}\n" +
                $"S·e^(-qT) - K·e^(-rT) = {rhs:F6}\n" +
                $"Écart absolu = {gap:+0.000000;-0.000000;0.000000}\n" +
                $"Écart relatif = {rel:P6}\n\n" +
                ((Math.Abs(gap) <= 0.01 || rel <= 0.001) ? "✅ Parité respectée" : "⚠️ Parité non respectée");

            MessageBox.Show(msg, "Parité Call-Put");
        }

        private void UpdateTotalLabel()
        {
            double total = _portfolio.TotalBS();
            TotalLabel.Text = $"TOTAL (Σ primes BS) = {total:F6}";
        }

        // -------------------- Tracés --------------------
        private void PlotPayoff_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;

            double Smin = _portfolio.Options.SelectMany(o => new[] { o.Spot, o.Strike }).Min() * 0.4;
            double Smax = _portfolio.Options.SelectMany(o => new[] { o.Spot, o.Strike }).Max() * 1.8;
            Smin = Math.Max(0.01, Smin);
            int N = 800;
            double[] S = Linspace(Smin, Smax, N);

            double[] payoffTotal = new double[N];
            double premiumTotal = 0.0;

            foreach (var o in _portfolio.Options)
            {
                double prem = o.Type == "C"
                    ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                    : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
                premiumTotal += prem;

                for (int i = 0; i < N; i++)
                {
                    double ST = S[i];
                    double po = o.Type == "C" ? Math.Max(0.0, ST - o.Strike)
                                              : Math.Max(0.0, o.Strike - ST);
                    payoffTotal[i] += po;
                }
            }

            double[] pnlTotal = payoffTotal.Select(x => x - premiumTotal).ToArray();

            var plt = PlotPayoff.Plot;
            plt.Clear();
            plt.Title("Portefeuille — Payoff & PnL à l'échéance");
            plt.XLabel("S_T");
            plt.YLabel("Valeur");
            plt.Add.Scatter(S, payoffTotal).LegendText = "Payoff total(T)";
            plt.Add.Scatter(S, pnlTotal).LegendText = "PnL total (Payoff - Σ primes)";
            plt.Add.HorizontalLine(0);
            plt.ShowLegend().Alignment = ScottPlot.Alignment.UpperLeft;
            PlotPayoff.Refresh();
        }

        private void PlotGreeks_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;

            double Smin = _portfolio.Options.SelectMany(o => new[] { o.Spot, o.Strike }).Min() * 0.4;
            double Smax = _portfolio.Options.SelectMany(o => new[] { o.Spot, o.Strike }).Max() * 1.8;
            Smin = Math.Max(0.01, Smin);
            int N = 800;
            double[] S = Linspace(Smin, Smax, N);

            double[] deltaSum = new double[N];
            double[] gammaSum = new double[N];

            foreach (var o in _portfolio.Options)
            {
                double sqrtT = Math.Sqrt(o.T);
                double discQ = Math.Exp(-o.Q * o.T);

                double[] d1 = S.Select(s => BlackScholes.D1(s, o.Strike, o.T, o.R, o.Q, o.Sigma)).ToArray();
                double[] phi = d1.Select(BlackScholes.NormPdf).ToArray();

                double[] delta = (o.Type == "C")
                    ? d1.Select(x => discQ * BlackScholes.NormCdf(x)).ToArray()
                    : d1.Select(x => discQ * (BlackScholes.NormCdf(x) - 1.0)).ToArray();

                double[] gamma = Enumerable.Range(0, N)
                    .Select(i => discQ * phi[i] / (S[i] * o.Sigma * sqrtT)).ToArray();

                for (int i = 0; i < N; i++)
                {
                    deltaSum[i] += delta[i];
                    gammaSum[i] += gamma[i];
                }
            }

            // Delta
            var p1 = PlotDelta.Plot;
            p1.Clear();
            p1.Title("Portfolio — Δ");
            p1.XLabel("S");
            p1.YLabel("Δ");
            p1.Add.Scatter(S, deltaSum);
            p1.Add.HorizontalLine(0);
            PlotDelta.Refresh();

            // Gamma
            var p2 = PlotGamma.Plot;
            p2.Clear();
            p2.Title("Portfolio — Γ");
            p2.XLabel("S");
            p2.YLabel("Γ");
            p2.Add.Scatter(S, gammaSum);
            p2.Add.HorizontalLine(0);
            PlotGamma.Refresh();
        }

        // -------------------- Services : devise & taux --------------------
        private static string? InferCurrencyFromTicker(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return null;
            t = t.ToUpperInvariant();
            string[] eurTicks = { "SX5E", "ESTX50", "^STOXX50E", "DAX", "^GDAXI", "CAC", "^FCHI", "EU50", "SX5E INDEX" };
            if (eurTicks.Contains(t)) return "EUR";
            if (t.EndsWith(".PA") || t.EndsWith(".MI") || t.EndsWith(".DE") || t.EndsWith(".AS") || t.EndsWith(".MC")) return "EUR";
            string[] usdTicks = { "SPX", "^GSPC", "NDX", "^NDX", "DJI", "^DJI", "QQQ", "AAPL", "MSFT", "NVDA", "GOOGL", "AMZN" };
            if (usdTicks.Contains(t)) return "USD";
            return null;
        }

        private static int ParseInt(string? s, int defVal)
            => int.TryParse((s ?? "").Trim(), out int v) && v > 0 ? v : defVal;

        private async Task<(string Source, string Tenor, string Date, double RatePct)> GetEurRateNearestAsync(double Tyears)
        {
            var tenors = new (double Years, string Suffix, string Label)[] {
                (0.5, "SR_6M","6M"), (1.0,"SR_1Y","1Y"), (2.0,"SR_2Y","2Y"),
                (3.0,"SR_3Y","3Y"), (5.0,"SR_5Y","5Y"), (7.0,"SR_7Y","7Y"),
                (10.0,"SR_10Y","10Y"), (15.0,"SR_15Y","15Y"),
                (20.0,"SR_20Y","20Y"), (30.0,"SR_30Y","30Y"),
            };
            var nearest = tenors.OrderBy(t => Math.Abs(t.Years - Tyears)).First();

            string sdmxUrl =
                $"https://sdw-wsrest.ecb.europa.eu/service/data/YC/B.U2.EUR.4F.G_N_A.SV_C_YM.{nearest.Suffix}" +
                $"?lastNObservations=1&format=sdmx-json&detail=dataonly";

            using var req = new HttpRequestMessage(HttpMethod.Get, sdmxUrl);
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");

            try
            {
                using var resp = await http.SendAsync(req);
                string body = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode || body.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
                    throw new HttpRequestException("ECB blocked or invalid response");

                using var doc = JsonDocument.Parse(body);
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("data", out var dataNode))
                    root = dataNode;

                var dataSets = root.GetProperty("dataSets")[0];
                var seriesEnum = dataSets.GetProperty("series").EnumerateObject();
                seriesEnum.MoveNext();
                var seriesObj = seriesEnum.Current.Value;

                var obsEnum = seriesObj.GetProperty("observations").EnumerateObject();
                obsEnum.MoveNext();
                var obs = obsEnum.Current;

                int idx = int.Parse(obs.Name, CultureInfo.InvariantCulture);
                double val = obs.Value[0].GetDouble();

                var times = root.GetProperty("structure")
                    .GetProperty("dimensions").GetProperty("observation")[0]
                    .GetProperty("values").EnumerateArray()
                    .Select(v => v.GetProperty("id").GetString() ?? "")
                    .ToList();

                string date = (idx >= 0 && idx < times.Count) ? times[idx] : "";
                return ("ECB YC (Euro area AAA)", nearest.Label, date, val);
            }
            catch
            {
                // fallback CSV simple
                try
                {
                    string csvUrl =
                        $"https://sdw.ecb.europa.eu/quickviewexport.do?SERIES_KEY=B.U2.EUR.4F.G_N_A.SV_C_YM.{nearest.Suffix}&type=csv";
                    using var csvReq = new HttpRequestMessage(HttpMethod.Get, csvUrl);
                    csvReq.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
                    using var csvResp = await http.SendAsync(csvReq);
                    csvResp.EnsureSuccessStatusCode();
                    string csv = await csvResp.Content.ReadAsStringAsync();

                    var last = csv.Split('\n').Select(l => l.Trim())
                                  .Where(l => l.Length > 0 && char.IsDigit(l[0])).Last();

                    var parts = last.Split(new[] { ';', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    string dateCsv = parts[0].Trim();
                    if (!double.TryParse(parts[1].Trim().Replace(',', '.'), NumberStyles.Float,
                                         CultureInfo.InvariantCulture, out double valCsv))
                        throw new Exception("CSV parse failed");
                    return ("ECB YC CSV (Euro area AAA)", nearest.Label, dateCsv, valCsv);
                }
                catch
                {
                    string today = DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd");
                    double userPct = AskUserRate(nearest.Label);
                    return ($"User input EUR ({nearest.Label})", nearest.Label, today, userPct);
                }
            }
        }

        private async Task<(string Source, string Tenor, string Date, double RatePct)> GetUsdRateNearestAsync(double Tyears, string fredApiKey)
        {
            var ids = new (double Years, string Series, string Label)[] {
                (0.25,"DGS3MO","3M"), (0.50,"DGS6MO","6M"),
                (1.00,"DGS1","1Y"), (2.00,"DGS2","2Y"),
                (3.00,"DGS3","3Y"), (5.0,"DGS5","5Y"),
                (7.0,"DGS7","7Y"), (10.0,"DGS10","10Y"),
            };
            var nearest = ids.OrderBy(t => Math.Abs(t.Years - Tyears)).First();

            string url =
                $"https://api.stlouisfed.org/fred/series/observations?series_id={nearest.Series}&api_key={fredApiKey}&file_type=json&sort_order=desc&limit=1";

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.TryAddWithoutValidation("Accept", "application/json");
            req.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
            using var resp = await http.SendAsync(req);
            resp.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStreamAsync());
            var o = doc.RootElement.GetProperty("observations").EnumerateArray().First();

            string date = o.GetProperty("date").GetString() ?? "";
            string sval = o.GetProperty("value").GetString() ?? "NaN";
            if (!double.TryParse(sval, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                throw new Exception("FRED value parse failed");

            return ("FRED (Treasury)", nearest.Label, date, val);
        }

        private static double AskUserRate(string tenor)
        {
            var ci = CultureInfo.InvariantCulture;
            string s = Microsoft.VisualBasic.Interaction.InputBox(
                $"ECB indisponible. Entrez un taux EUR pour {tenor} (en %).",
                "Taux sans risque (fallback)", "2.00");
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, ci, out double v) ? v : 2.0;
        }
    }

    // -------------------- modèle pour le DataGrid --------------------
    public class OptionRow
    {
        public int Index { get; set; }
        public string Type { get; set; } = "C";
        public string Ticker { get; set; } = "";
        public string Ccy { get; set; } = "EUR";
        public double Spot { get; set; }
        public double Strike { get; set; }
        public double T { get; set; }
        public double Q { get; set; }
        public double Sigma { get; set; }
        public double R { get; set; }
        public double PriceBS { get; set; }
        public double PriceMC { get; set; }
    }
}

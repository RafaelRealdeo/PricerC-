using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Pricer.Core;
using ScottPlot;
using ScottPlot.WPF;

namespace Pricer_App
{
    public partial class MainWindow : Window
    {
        private readonly Portfolio _portfolio = new();
        private readonly ObservableCollection<OptionRow> _rows = new();

        public MainWindow()
        {
            InitializeComponent();
            GridOptions.ItemsSource = _rows;
            InitPlots();
        }

        // ---------- Helpers ----------
        private static double ReadDouble(TextBox tb, double defVal = 0.0)
        {
            string txt = (tb.Text ?? "").Trim().Replace(',', '.');
            return double.TryParse(txt, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : defVal;
        }

        private static int ReadInt(TextBox tb, int defVal = 100000)
        {
            string txt = (tb.Text ?? "").Trim();
            return int.TryParse(txt, out var v) && v > 0 ? v : defVal;
        }

        private void UpdateTotalLabel() =>
            TotalLabel.Text = $"TOTAL (Σ primes BS) = {_portfolio.TotalBS():F6}";

        private static double[] Range(double start, double stop, double step)
        {
            if (step == 0) step = 1;
            int n = (int)Math.Floor((stop - start) / step) + 1;
            if (n < 1) n = 1;
            var arr = new double[n];
            for (int i = 0; i < n; i++) arr[i] = start + i * step;
            return arr;
        }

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

        // ---------- Plots init ----------
        private void InitPlots()
        {
            ConfigurePlot(PlotPayoff.Plot, "Payoff / PnL", "ΔS (%)", "Valeur");
            ConfigurePlot(PlotDelta.Plot, "Delta (portefeuille)", "ΔS (%)", "Δ");
            ConfigurePlot(PlotGamma.Plot, "Gamma (portefeuille)", "ΔS (%)", "Γ");
        }

        private static void ConfigurePlot(Plot plot, string title, string xlabel, string ylabel)
        {
            plot.Clear();
            plot.Title(title);
            plot.XLabel(xlabel);
            plot.YLabel(ylabel);
        }

        // ---------- Boutons ----------
        private void InferCcy_Click(object sender, RoutedEventArgs e)
        {
            var ccy = InferCurrencyFromTicker(TickerBox.Text.Trim());
            if (ccy == null) MessageBox.Show("Devise non détectée (EUR/USD).");
            else CcyBox.Text = ccy;
        }

        private void ClearInputs_Click(object sender, RoutedEventArgs e)
        {
            TypeBox.SelectedIndex = 0;
            TickerBox.Text = "AAPL";
            CcyBox.Text = "USD";
            SpotBox.Text = "100";
            StrikeBox.Text = "100";
            TBox.Text = "1";
            VolBox.Text = "0.2";
            RateBox.Text = "0.02";
            QBox.Text = "0";
            MCBox.Text = "100000";
        }

        private void AddOption_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string type = ((ComboBoxItem)TypeBox.SelectedItem!).Content?.ToString() == "P" ? "P" : "C";
                double S = ReadDouble(SpotBox);
                double K = ReadDouble(StrikeBox);
                double T = ReadDouble(TBox);
                double sigma = ReadDouble(VolBox);
                double r = ReadDouble(RateBox);
                double q = ReadDouble(QBox);
                string ticker = TickerBox.Text.Trim().ToUpperInvariant();
                string ccy = CcyBox.Text.Trim().ToUpperInvariant();

                var opt = new Option
                {
                    Type = type,
                    Ticker = ticker,
                    Ccy = ccy,
                    Spot = S,
                    Strike = K,
                    T = T,
                    Sigma = sigma,
                    R = r,
                    Q = q
                };
                _portfolio.AddOption(opt);

                int nPaths = ReadInt(MCBox);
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
                MessageBox.Show(ex.Message, "Erreur ajout", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Recalc_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;
            int nPaths = ReadInt(MCBox);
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

        private void PriceBS_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;
            _rows.Clear();
            int idx = 1;
            foreach (var o in _portfolio.Options)
            {
                double priceBS = o.Type == "C"
                    ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                    : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);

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
                    PriceMC = double.NaN
                });
            }
            UpdateTotalLabel();
        }

        private void PriceMC_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;
            int nPaths = ReadInt(MCBox);
            _rows.Clear();
            int idx = 1;
            foreach (var o in _portfolio.Options)
            {
                double priceMC = o.Type == "C"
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
                    PriceBS = double.NaN,
                    PriceMC = priceMC
                });
            }
            UpdateTotalLabel();
        }

        private void Parity_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) { MessageBox.Show("Aucune option."); return; }

            var o = _portfolio.Options[0];
            double C = BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
            double P = BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
            double lhs = C - P;
            double rhs = o.Spot * Math.Exp(-o.Q * o.T) - o.Strike * Math.Exp(-o.R * o.T);
            double gap = lhs - rhs;
            double rel = Math.Abs(gap) / Math.Max(1.0, Math.Abs(rhs));

            MessageBox.Show($"C-P={lhs:F6}\nS e^(-qT)-K e^(-rT)={rhs:F6}\nΔ={gap:+0.000000;-0.000000;0.000000}\nrel={rel:P6}");
        }

        private void PlotPayoff_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;
            double Sref = _portfolio.Options[0].Spot;
            double[] pct = Range(-10, 10, 0.25);
            double[] values = pct.Select(p =>
            {
                double Sshift = Sref * (1 + p / 100.0);
                return _portfolio.Options.Sum(o =>
                    o.Type == "C"
                        ? BlackScholes.CallPrice(Sshift, o.Strike, o.T, o.R, o.Q, o.Sigma)
                        : BlackScholes.PutPrice(Sshift, o.Strike, o.T, o.R, o.Q, o.Sigma));
            }).ToArray();

            ConfigurePlot(PlotPayoff.Plot, "Payoff / Valeur (shift S)", "ΔS (%)", "Valeur BS");
            PlotPayoff.Plot.Add.Scatter(pct, values);
            PlotPayoff.Plot.ShowLegend(); // utile si plusieurs séries plus tard
            PlotPayoff.Refresh();
        }

        private void PlotGreeks_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0) return;
            double Sref = _portfolio.Options[0].Spot;
            double[] pct = Range(-10, 10, 0.25);
            double[] deltas = new double[pct.Length];
            double[] gammas = new double[pct.Length];

            for (int i = 0; i < pct.Length; i++)
            {
                double Sshift = Sref * (1 + pct[i] / 100.0);
                double dSum = 0, gSum = 0;
                foreach (var o in _portfolio.Options)
                {
                    double d1 = BlackScholes.D1(Sshift, o.Strike, o.T, o.R, o.Q, o.Sigma);
                    double delta = o.Type == "C"
                        ? Math.Exp(-o.Q * o.T) * BlackScholes.NormCdf(d1)
                        : Math.Exp(-o.Q * o.T) * (BlackScholes.NormCdf(d1) - 1.0);
                    double gamma = Math.Exp(-o.Q * o.T) * BlackScholes.NormPdf(d1) /
                                   (Sshift * o.Sigma * Math.Sqrt(o.T));
                    dSum += delta;
                    gSum += gamma;
                }
                deltas[i] = dSum;
                gammas[i] = gSum;
            }

            ConfigurePlot(PlotDelta.Plot, "Delta (portefeuille)", "ΔS (%)", "Δ");
            PlotDelta.Plot.Add.Scatter(pct, deltas);
            PlotDelta.Refresh();

            ConfigurePlot(PlotGamma.Plot, "Gamma (portefeuille)", "ΔS (%)", "Γ");
            PlotGamma.Plot.Add.Scatter(pct, gammas);
            PlotGamma.Refresh();
        }
    }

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

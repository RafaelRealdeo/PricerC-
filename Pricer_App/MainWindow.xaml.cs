using Pricer.Core;
using ScottPlot;
using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Pricer_App
{
    /// <summary>
    /// Fenêtre principale — gestion du portefeuille d'options et de futures,
    /// pricing Black-Scholes / Monte-Carlo, et tracé des grecs.
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly Portfolio _portfolio = new();
        private readonly ObservableCollection<OptionRow> _rows = new();
        private readonly ObservableCollection<FuturePosition> _futRows = new();

        public MainWindow()
        {
            InitializeComponent();

            GridOptions.ItemsSource = _rows;
            FuturesGrid.ItemsSource = _futRows;

            UpdateTotalLabel();

            TickerBox.TextChanged += TickerBox_TextChanged;
            TBox.TextChanged      += TBox_TextChanged;

            BtnAdd.Click              += AddOption_Click;
            BtnClear.Click            += ClearInputs_Click;
            BtnClearPortfolio.Click   += ClearPortfolio_Click;
            BtnPlot.Click             += PlotSelectedMetric_Click;
            BtnReset.Click            += (_, __) => { PlotMain.Plot.Axes.AutoScale(); PlotMain.Refresh(); };

            DeviseBox.Text = RateService.GuessDevise(TickerBox.Text);
            _ = UpdateRateFromTAsync();

            BtnRemoveSelected.IsEnabled = false;
        }

        // --- événements automatiques ---

        private async void TickerBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded || DeviseBox is null) return;
            DeviseBox.Text = RateService.GuessDevise(TickerBox.Text);
            await UpdateRateFromTAsync();
        }

        private async void TBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            await UpdateRateFromTAsync();
        }

        /// <summary>Interroge <see cref="RateService"/> et met à jour le champ taux.</summary>
        private async Task UpdateRateFromTAsync()
        {
            try
            {
                if (!double.TryParse(TBox.Text.Replace(',', '.'),
                        NumberStyles.Float, CultureInfo.InvariantCulture, out double T)) return;

                string dev = string.IsNullOrWhiteSpace(DeviseBox.Text)
                    ? "USD" : DeviseBox.Text.Trim().ToUpperInvariant();

                double r = await RateService.GetRiskFreeAsync(dev, Math.Max(T, 1e-6));
                RateBox.Text = r.ToString("0.####", CultureInfo.InvariantCulture);
            }
            catch { }
        }

        // --- lecture des inputs ---

        private (double S, double K, double T, double r, double q, double sigma,
                 string type, string ticker, string devise, TradeSide side, int qty) ReadInputs()
        {
            var ci      = CultureInfo.InvariantCulture;
            string type = ((ComboBoxItem)TypeBox.SelectedItem).Content?.ToString() ?? "C";
            string sideTxt = ((ComboBoxItem)SideBox.SelectedItem).Content?.ToString() ?? "Achat";
            int qty = int.TryParse(QtyBox.Text.Trim(), out var qtmp) ? Math.Max(1, qtmp) : 1;

            string ticker = TickerBox.Text.Trim().ToUpperInvariant();
            string devise = DeviseBox.Text.Trim().ToUpperInvariant();

            double s = double.Parse(SpotBox.Text.Replace(',', '.'), ci);
            double k = double.Parse(StrikeBox.Text.Replace(',', '.'), ci);
            double t = double.Parse(TBox.Text.Replace(',', '.'), ci);
            double r = double.Parse(RateBox.Text.Replace(',', '.'), ci);
            double q = double.Parse(QBox.Text.Replace(',', '.'), ci);
            double v = double.Parse(VolBox.Text.Replace(',', '.'), ci);

            var side = sideTxt.StartsWith("V", StringComparison.OrdinalIgnoreCase)
                ? TradeSide.Sell : TradeSide.Buy;

            return (s, k, t, r, q, v, type, ticker, devise, side, qty);
        }

        // --- options ---

        private void AddOption_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var (S, K, T, r, q, sigma, type, ticker, devise, side, qty) = ReadInputs();
                bool isCall  = (type == "C");
                int  nPaths  = ParseInt(MCBox.Text, 100_000);

                double priceBS = isCall ? BlackScholes.CallPrice(S, K, T, r, q, sigma)
                                        : BlackScholes.PutPrice(S, K, T, r, q, sigma);
                double priceMC = isCall ? MonteCarlo.CallPrice(S, K, T, r, q, sigma, nPaths)
                                        : MonteCarlo.PutPrice(S, K, T, r, q, sigma, nPaths);

                var opt = new Option
                {
                    Type   = type,   Side    = side, Quantity = qty,
                    Ticker = ticker, Devise  = devise,
                    Spot   = S,      Strike  = K,     T = T,
                    Q      = q,      Sigma   = sigma, R = r,
                };
                _portfolio.AddOption(opt);

                _rows.Add(new OptionRow
                {
                    Index    = _rows.Count + 1,
                    Type     = type,   Side   = side == TradeSide.Buy ? "Buy" : "Sell",
                    Qty      = qty,    Ticker = ticker, Devise = devise,
                    Spot     = S,      Strike = K,      T      = T,
                    Q        = q,      Sigma  = sigma,  R      = r,
                    PriceBS  = priceBS,  PriceMC = priceMC,
                    OptionRef = opt,
                });

                UpdateTotalLabel();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Entrée invalide",
                                MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearInputs_Click(object sender, RoutedEventArgs e)
        {
            SpotBox.Text = "100"; StrikeBox.Text = "100"; TBox.Text = "1";
            QBox.Text    = "0";   VolBox.Text    = "0.2"; TickerBox.Text = "AAPL";
            TypeBox.SelectedIndex = 0; SideBox.SelectedIndex = 0; QtyBox.Text = "1";
            DeviseBox.Text = RateService.GuessDevise(TickerBox.Text);
            _ = UpdateRateFromTAsync();
        }

        // --- futures ---

        private void BtnAddFuture_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string ticker    = (FutureTickerBox.Text ?? "").Trim();
                int    qtyUnsigned = ParseInt(FutureQtyBox.Text, 1);
                bool   isBuy     = (FutureSideCombo?.SelectedIndex ?? 0) <= 0;
                int    qty       = isBuy ? +qtyUnsigned : -qtyUnsigned;
                double mult      = ParseDouble(MultiplierBox.Text);

                double s0 = ParseDouble(SpotBox.Text);
                double r  = ParseDouble(RateBox.Text);
                double q  = ParseDouble(QBox.Text);
                double t  = ParseDouble(TBox.Text);

                bool hasEntry = double.TryParse(
                    (EntryFutureBox.Text ?? "").Replace(',', '.'),
                    NumberStyles.Float, CultureInfo.InvariantCulture, out double entryParsed);
                double entry = hasEntry ? entryParsed : 0.0;

                var fut = new FuturePosition(ticker, qty, mult, s0, r, q, t, entry);
                _portfolio.AddFuture(fut);
                _futRows.Add(fut);

                _portfolio.RevalueFutures(s0, r, q, t);
                FuturesGrid?.Items.Refresh();
                UpdateTotalLabel();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Erreur ajout future : {ex.Message}", "Erreur",
                                MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // --- suppression unifiée (option ou future) ---

        private void RemoveSelected_Click(object sender, RoutedEventArgs e)
        {
            bool removed = false;

            if (GridOptions.SelectedItem is OptionRow row)
            {
                if (row.OptionRef is not null)
                    removed = _portfolio.Options.Remove(row.OptionRef);

                if (!removed)
                {
                    int idxFound = -1;
                    for (int i = 0; i < _portfolio.Options.Count; i++)
                    {
                        var o = _portfolio.Options[i];
                        if (string.Equals(o.Type, row.Type, StringComparison.Ordinal) &&
                            o.Side == (row.Side == "Buy" ? TradeSide.Buy : TradeSide.Sell) &&
                            o.Quantity == row.Qty &&
                            string.Equals(o.Ticker, row.Ticker, StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(o.Devise, row.Devise, StringComparison.OrdinalIgnoreCase) &&
                            NearlyEqual(o.Spot, row.Spot) && NearlyEqual(o.Strike, row.Strike) &&
                            NearlyEqual(o.T,    row.T)    && NearlyEqual(o.Q,      row.Q)      &&
                            NearlyEqual(o.Sigma, row.Sigma) && NearlyEqual(o.R, row.R))
                        { idxFound = i; break; }
                    }
                    if (idxFound >= 0) { _portfolio.Options.RemoveAt(idxFound); removed = true; }
                }

                if (removed)
                {
                    _rows.Remove(row);
                    int i = 1;
                    foreach (var r in _rows) r.Index = i++;
                    GridOptions.SelectedItem = null;
                }
            }
            else if (FuturesGrid.SelectedItem is FuturePosition fut)
            {
                _portfolio.RemoveFuture(fut);
                _futRows.Remove(fut);
                FuturesGrid.SelectedItem = null;
                removed = true;
            }

            if (removed)
            {
                FuturesGrid?.Items.Refresh();
                UpdateTotalLabel();
                ClearPlots();
            }

            BtnRemoveSelected.IsEnabled =
                GridOptions.SelectedItem != null || FuturesGrid.SelectedItem != null;
        }

        private void GridOptions_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (GridOptions.SelectedItem != null) FuturesGrid.SelectedItem = null;
            BtnRemoveSelected.IsEnabled =
                GridOptions.SelectedItem != null || FuturesGrid.SelectedItem != null;
        }

        private void FuturesGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (FuturesGrid.SelectedItem != null) GridOptions.SelectedItem = null;
            BtnRemoveSelected.IsEnabled =
                GridOptions.SelectedItem != null || FuturesGrid.SelectedItem != null;
        }

        private void ClearPortfolio_Click(object sender, RoutedEventArgs e)
        {
            _portfolio.Options.Clear();
            _portfolio.ClearFutures();
            _rows.Clear();
            _futRows.Clear();
            UpdateTotalLabel();
            ClearPlots();
            BtnRemoveSelected.IsEnabled = false;
        }

        // --- recalcul ---

        private void RecalculateAll_Click(object sender, RoutedEventArgs e) =>
            Recalc_Click(sender, e);

        private void Recalc_Click(object sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0 && _portfolio.Futures.Count == 0)
            {
                _rows.Clear(); _futRows.Clear();
                UpdateTotalLabel(); ClearPlots();
                return;
            }

            double s0 = ParseDouble(SpotBox.Text);
            double r  = ParseDouble(RateBox.Text);
            double q  = ParseDouble(QBox.Text);
            double t  = ParseDouble(TBox.Text);
            _portfolio.RevalueAll(s0, r, q, t);

            int nPaths = ParseInt(MCBox.Text, 100_000);
            _rows.Clear();
            int idx = 1;
            foreach (var o in _portfolio.Options)
            {
                bool isCall  = o.Type == "C";
                double priceBS = isCall ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                                        : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
                double priceMC = isCall ? MonteCarlo.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma, nPaths)
                                        : MonteCarlo.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma, nPaths);

                _rows.Add(new OptionRow
                {
                    Index    = idx++,
                    Type     = o.Type,   Side   = o.Side == TradeSide.Buy ? "Buy" : "Sell",
                    Qty      = o.Quantity, Ticker = o.Ticker, Devise = o.Devise,
                    Spot     = o.Spot,   Strike = o.Strike, T      = o.T,
                    Q        = o.Q,      Sigma  = o.Sigma,  R      = o.R,
                    PriceBS  = priceBS,  PriceMC = priceMC,
                    OptionRef = o,
                });
            }

            FuturesGrid?.Items.Refresh();
            UpdateTotalLabel();
        }

        // --- tracé ---

        private void PlotSelectedMetric_Click(object? sender, RoutedEventArgs e)
        {
            if (_portfolio.Options.Count == 0 && _portfolio.Futures.Count == 0)
            {
                PlotMain.Plot.Clear();
                PlotMain.Plot.Axes.SetLimits(0, 1, -1, 1);
                PlotMain.Refresh();
                return;
            }

            string metric = ((ComboBoxItem)MetricBox.SelectedItem)?.Content?.ToString() ?? "Payoff / PnL";
            bool showIndividuals = ChkShowIndividuals.IsChecked == true;

            MakeSGrid(_portfolio, out double[] S, out int N, out _, out _);
            PlotMain.Plot.Clear();

            switch (metric)
            {
                case "Payoff / PnL":
                    PlotPayoffAndPnL(S, N, showIndividuals);
                    break;
                case "Delta (Δ)":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (isCall, s, o) => BlackScholes.Delta(isCall, s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Δ — overlay options + somme", "Δ");
                    break;
                case "Gamma (Γ)":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Gamma(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Γ — overlay options + somme", "Γ");
                    break;
                case "Vega":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Vega(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Vega — overlay options + somme", "€ (par 1 de vol)");
                    break;
                case "Rho":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (isCall, s, o) => BlackScholes.Rho(isCall, s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Rho — overlay options + somme", "€ / 1% taux");
                    break;
                case "Theta / jour":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (isCall, s, o) => BlackScholes.Theta(isCall, s, o.Strike, o.T, o.R, o.Q, o.Sigma) / 365.0,
                        "Theta/j — overlay options + somme", "€/jour");
                    break;
                case "Vanna":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Vanna(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Vanna — overlay options + somme", "∂²V/∂S∂σ");
                    break;
                case "Vomma":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Vomma(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Vomma — overlay options + somme", "∂²V/∂σ²");
                    break;
                case "Charm / jour":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (isCall, s, o) => BlackScholes.Charm(isCall, s, o.Strike, o.T, o.R, o.Q, o.Sigma) / 365.0,
                        "Charm/j — overlay options + somme", "∂Δ/∂t (j)");
                    break;
                case "Color / jour":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Color(s, o.Strike, o.T, o.R, o.Q, o.Sigma) / 365.0,
                        "Color/j — overlay options + somme", "∂Γ/∂t (j)");
                    break;
                case "Zomma":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Zomma(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Zomma — overlay options + somme", "∂Γ/∂σ");
                    break;
                case "Ultima":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Ultima(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Ultima — overlay options + somme", "∂³V/∂σ³");
                    break;
                case "Speed":
                    PlotGreekOverlay(S, N, showIndividuals,
                        (_, s, o) => BlackScholes.Speed(s, o.Strike, o.T, o.R, o.Q, o.Sigma),
                        "Speed — overlay options + somme", "∂Γ/∂S");
                    break;
                default:
                    PlotPayoffAndPnL(S, N, showIndividuals);
                    break;
            }

            PlotMain.Plot.Axes.AutoScale();
            PlotMain.Plot.ShowLegend(Alignment.UpperLeft);
            PlotMain.Refresh();
        }

        // --- payoff + PnL (options et futures) ---

        private void PlotPayoffAndPnL(double[] S, int N, bool showIndividuals)
        {
            double[] payoffTotal = new double[N];
            double premiumTotal  = 0.0;
            var plt = PlotMain.Plot;
            plt.Title("Portfolio — Payoff & PnL (signé)");
            plt.XLabel("S"); plt.YLabel("€");

            int colorIdx = 0;
            foreach (var o in _portfolio.Options)
            {
                int    qty  = Math.Max(1, o.Quantity);
                double sign = (o.Side == TradeSide.Sell ? -1.0 : 1.0) * qty;

                double prem = (o.Type == "C")
                    ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                    : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
                premiumTotal += sign * prem;

                double[] po = new double[N];
                for (int i = 0; i < N; i++)
                {
                    double ST = S[i];
                    po[i] = sign * ((o.Type == "C") ? Math.Max(0.0, ST - o.Strike)
                                                    : Math.Max(0.0, o.Strike - ST));
                    payoffTotal[i] += po[i];
                }

                if (showIndividuals)
                {
                    var sc = plt.Add.Scatter(S, po);
                    sc.LegendText = $"Opt{colorIdx + 1} {o.Type}@K={o.Strike:g} (×{qty}, {(o.Side == TradeSide.Buy ? "Buy" : "Sell")})";
                    sc.LineWidth  = 1.5f;
                    sc.Color      = GetOptionColor(colorIdx);
                }
                colorIdx++;
            }

            double s0  = ParseDouble(SpotBox.Text);
            double r   = ParseDouble(RateBox.Text);
            double q   = ParseDouble(QBox.Text);
            double t   = ParseDouble(TBox.Text);

            foreach (var f in _portfolio.Futures)
            {
                double F0 = (f.EntryPrice > 0.0)
                    ? f.EntryPrice
                    : s0 * Math.Exp((r - q) * t);

                double[] pf = new double[N];
                for (int i = 0; i < N; i++)
                    pf[i] = f.Quantity * f.Multiplier * (S[i] - F0);

                for (int i = 0; i < N; i++)
                    payoffTotal[i] += pf[i];

                if (showIndividuals)
                {
                    var sc = plt.Add.Scatter(S, pf);
                    sc.LegendText = $"Fut {f.Ticker} (×{f.Quantity}, mult={f.Multiplier})";
                    sc.LineWidth  = 1.5f;
                }
            }

            double[] pnlTotal = payoffTotal.Select(x => x - premiumTotal).ToArray();

            var scPay = plt.Add.Scatter(S, payoffTotal);
            scPay.LegendText = "Payoff signé (somme)"; scPay.LineWidth = 3f;

            var scPnl = plt.Add.Scatter(S, pnlTotal);
            scPnl.LegendText = "PnL total (Payoff − Σ primes)";

            plt.Add.HorizontalLine(0);

            (double? sBE, _) = FindZeroBySignChange(S, pnlTotal);
            if (sBE.HasValue)
            {
                var vline = plt.Add.VerticalLine(sBE.Value);
                vline.LegendText = $"Break-even ≈ {sBE.Value:0.###}";
                vline.LineWidth  = 2f;
                plt.Add.Scatter(new[] { sBE.Value }, new[] { 0.0 }).LegendText = "BE";
            }

            double yMin = Math.Min(payoffTotal.Min(), pnlTotal.Min());
            double yMax = Math.Max(payoffTotal.Max(), pnlTotal.Max());
            double pad  = 0.05 * Math.Max(1.0, yMax - yMin);
            PlotMain.Plot.Axes.SetLimitsY(yMin - pad, yMax + pad);
        }

        private static (double? S, int Index) FindZeroBySignChange(double[] xs, double[] ys)
        {
            for (int i = 1; i < xs.Length; i++)
            {
                double y0 = ys[i - 1], y1 = ys[i];
                if (double.IsNaN(y0) || double.IsNaN(y1)) continue;
                if (y0 == 0) return (xs[i - 1], i - 1);
                if ((y0 < 0 && y1 > 0) || (y0 > 0 && y1 < 0))
                {
                    double frac = Math.Abs(y1 - y0) < 1e-12 ? 0.0 : (-y0) / (y1 - y0);
                    return (xs[i - 1] + frac * (xs[i] - xs[i - 1]), i);
                }
            }
            return (null, -1);
        }

        // --- overlay grecs (Δ inclut les futures) ---

        private void PlotGreekOverlay(
            double[] S, int N, bool showIndividuals,
            Func<bool, double, Option, double> perOption,
            string title, string yLabel)
        {
            var plt = PlotMain.Plot;
            plt.Title(title); plt.XLabel("S"); plt.YLabel(yLabel);

            double[] sum = new double[N];
            int colorIdx = 0;

            foreach (var o in _portfolio.Options)
            {
                int    qty    = Math.Max(1, o.Quantity);
                double sign   = (o.Side == TradeSide.Sell ? -1.0 : 1.0) * qty;
                bool   isCall = o.Type == "C";

                double[] ys = new double[N];
                for (int i = 0; i < N; i++)
                {
                    ys[i]  = sign * perOption(isCall, S[i], o);
                    sum[i] += ys[i];
                }

                if (showIndividuals)
                {
                    var sc = plt.Add.Scatter(S, ys);
                    sc.LegendText = $"Opt{colorIdx + 1} {o.Type}@K={o.Strike:g}";
                    sc.LineWidth  = 1.5f;
                    sc.Color      = GetOptionColor(colorIdx);
                }
                colorIdx++;
            }

            // Contribution des futures sur le delta uniquement
            if (title.StartsWith("Δ"))
            {
                foreach (var f in _portfolio.Futures)
                {
                    double contrib = f.Quantity * f.Multiplier;
                    double[] flat  = Enumerable.Repeat(contrib, N).ToArray();
                    for (int i = 0; i < N; i++) sum[i] += flat[i];

                    if (showIndividuals)
                    {
                        var sc = plt.Add.Scatter(S, flat);
                        sc.LegendText = $"Δ Fut {f.Ticker} (×{f.Quantity}, mult={f.Multiplier})";
                        sc.LineWidth  = 1.5f;
                    }
                }
            }

            var sumSc = plt.Add.Scatter(S, sum);
            sumSc.LegendText = "Somme (portefeuille)"; sumSc.LineWidth = 3f;
            plt.Add.HorizontalLine(0);
        }

        // --- helpers ---

        private static readonly ScottPlot.Color[] OptionPalette =
        {
            ScottPlot.Color.FromHex("#1f77b4"), ScottPlot.Color.FromHex("#ff7f0e"),
            ScottPlot.Color.FromHex("#2ca02c"), ScottPlot.Color.FromHex("#d62728"),
            ScottPlot.Color.FromHex("#9467bd"), ScottPlot.Color.FromHex("#8c564b"),
            ScottPlot.Color.FromHex("#e377c2"), ScottPlot.Color.FromHex("#7f7f7f"),
            ScottPlot.Color.FromHex("#bcbd22"), ScottPlot.Color.FromHex("#17becf"),
        };

        private static ScottPlot.Color GetOptionColor(int index) =>
            OptionPalette[(index % OptionPalette.Length + OptionPalette.Length) % OptionPalette.Length];

        private static void MakeSGrid(Portfolio p, out double[] S, out int N,
                                      out double sMin, out double sMax)
        {
            double baseMin = 100, baseMax = 100;
            if (p.Options.Count > 0)
            {
                baseMin = p.Options.SelectMany(o => new[] { o.Spot, o.Strike }).Min();
                baseMax = p.Options.SelectMany(o => new[] { o.Spot, o.Strike }).Max();
            }
            sMin = Math.Max(0.01, baseMin * 0.4);
            sMax = baseMax * 1.8;
            if (sMax <= sMin) { sMin = Math.Max(0.01, sMin * 0.5); sMax = sMin * 2.0; }
            N = 800;
            S = Linspace(sMin, sMax, N);
        }

        private static double[] Linspace(double min, double max, int n)
        {
            if (n <= 1) return new[] { min };
            double[] x    = new double[n];
            double   step = (max - min) / (n - 1);
            for (int i = 0; i < n; i++) x[i] = min + i * step;
            return x;
        }

        private void ClearPlots()
        {
            PlotMain.Plot.Clear();
            PlotMain.Refresh();
        }

        private void UpdateTotalLabel()
        {
            TotalLabel.Text = $"TOTAL signé (Σ primes BS avec sens×qty) = {_portfolio.TotalBS():F6}";
            if (TotalPVLabel  != null) TotalPVLabel.Text  = _portfolio.TotalPV().ToString("F2", CultureInfo.InvariantCulture);
            if (TotalMtMLabel != null) TotalMtMLabel.Text = _portfolio.TotalMtM().ToString("F2", CultureInfo.InvariantCulture);
            BtnClearPortfolio.IsEnabled = _portfolio.Options.Count > 0 || _portfolio.Futures.Count > 0;
        }

        private static int    ParseInt(string txt, int defVal) =>
            int.TryParse(txt, out var v) ? v : defVal;

        private static double ParseDouble(string txt) =>
            double.Parse((txt ?? "0").Replace(',', '.'), CultureInfo.InvariantCulture);

        private static bool NearlyEqual(double a, double b, double eps = 1e-9) =>
            Math.Abs(a - b) <= eps * Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));

        // --- modèle de ligne pour le DataGrid ---

        private class OptionRow
        {
            public int    Index     { get; set; }
            public string Type      { get; set; } = "C";
            public string Side      { get; set; } = "Buy";
            public int    Qty       { get; set; } = 1;
            public string Ticker    { get; set; } = "";
            public string Devise    { get; set; } = "USD";
            public double Spot      { get; set; }
            public double Strike    { get; set; }
            public double T         { get; set; }
            public double Q         { get; set; }
            public double Sigma     { get; set; }
            public double R         { get; set; }
            public double PriceBS   { get; set; }
            public double PriceMC   { get; set; }
            public Option OptionRef { get; set; }
        }

        private void BtnRemoveFuture_Click(object sender, RoutedEventArgs e) =>
            RemoveSelected_Click(sender, e);
    }
}
                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                        
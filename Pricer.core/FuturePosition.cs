using System;

namespace Pricer.core
{
    /// F théorique = S0 * e^{(r - q)T}
    /// MtM = (F - Entry) * Multiplier * Qty
    /// Qty > 0 = long, < 0 = short
    public sealed class FuturePosition
    {
        // Identité
        public string Ticker { get; }
        public int Quantity { get; }
        public double Multiplier { get; } // valeur par point (ex: 10)

        // Inputs courants
        public double S0 { get; private set; }
        public double R { get; private set; }
        public double Q { get; private set; }
        public double T { get; private set; }

        // Prix & PnL
        public double EntryPrice { get; }
        public double LastPrice { get; private set; }
        public double MtM { get; private set; }

        // Exposition
        public double Delta { get; private set; }  // Mult*Qty*e^{(r-q)T}

        public FuturePosition(string ticker, int quantity, double multiplier,
                              double s0, double r, double q, double t,
                              double? entryPrice = null)
        {
            if (string.IsNullOrWhiteSpace(ticker)) throw new ArgumentException("Ticker requis.", nameof(ticker));
            if (multiplier <= 0) throw new ArgumentException("Multiplier doit être > 0.", nameof(multiplier));

            Ticker = ticker.Trim();
            Quantity = quantity;
            Multiplier = multiplier;

            S0 = s0; R = r; Q = q; T = Math.Max(0.0, t);

            var f0 = PriceFrom(S0, R, Q, T);
            EntryPrice = entryPrice ?? f0;

            Revalue(S0, R, Q, T);
        }

        public static double PriceFrom(double s0, double r, double q, double t)
            => s0 * Math.Exp((r - q) * Math.Max(0.0, t));

        public void Revalue(double spot, double r, double q, double t)
        {
            S0 = spot; R = r; Q = q; T = Math.Max(0.0, t);
            LastPrice = PriceFrom(S0, R, Q, T);
            MtM = (LastPrice - EntryPrice) * Multiplier * Quantity;
            Delta = Multiplier * Quantity * Math.Exp((R - Q) * T);
        }
    }
}

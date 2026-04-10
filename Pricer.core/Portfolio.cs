using System;
using System.Collections.Generic;
using System.Linq;
using Pricer.Core;

namespace Pricer.core
{
    public class Portfolio
    {
        // ===================== OPTIONS =====================
        public List<Option> Options { get; } = new();
        public void AddOption(Option o) => Options.Add(o);

        /// Valeur BS des options (prix * quantité * signe achat/vente)
        public double TotalBS()
            => Options.Sum(o =>
            {
                double price = (o.Type == "C")
                    ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                    : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);

                int qty = (o.Quantity == 0) ? 1 : Math.Abs(o.Quantity);
                double side = (o.Side == TradeSide.Sell) ? -1.0 : 1.0;

                return side * qty * price;
            });

        // Delta total options (signé + quantités)
        public double OptionsTotalDelta() => Options.Sum(o => o.LineDelta());

        // ===================== FUTURES =====================
        private readonly List<FuturePosition> _futures = new();
        public IReadOnlyList<FuturePosition> Futures => _futures;

        public void AddFuture(FuturePosition p) => _futures.Add(p);
        public void RemoveFuture(FuturePosition p) => _futures.Remove(p);
        public void ClearFutures() => _futures.Clear();

        public void RevalueFutures(double spot, double r, double q, double t)
        {
            foreach (var f in _futures) f.Revalue(spot, r, q, t);
        }

        /// Met à jour options + revalorise futures
        public void RevalueAll(double spot, double r, double q, double t)
        {
            foreach (var o in Options) { o.Spot = spot; o.R = r; o.Q = q; o.T = t; }
            foreach (var f in _futures) f.Revalue(spot, r, q, t);
        }

        // -------- Agrégats Futures --------
        public double FuturesPV() => _futures.Sum(f => f.LastPrice * f.Multiplier * f.Quantity);
        public double FuturesMtM() => _futures.Sum(f => f.MtM);
        public double FuturesDelta() => _futures.Sum(f => f.Delta);

        // -------- Agrégats Globaux --------
        public double TotalPV() => TotalBS() + FuturesPV();
        public double TotalMtM() => FuturesMtM(); // options sans EntryPrice
        public double TotalDelta() => OptionsTotalDelta() + FuturesDelta();

        // ===================== HEDGE =====================

        // 1 future = 1 delta
        public int FuturesToHedgeWithUnitDelta()
        {
            double n = -OptionsTotalDelta();
            return (int)Math.Round(n, MidpointRounding.AwayFromZero);
        }

        // Exécute le hedge en ajoutant une FuturePosition (n>0=achat ; n<0=vente)
        public void ExecuteHedge(string ticker, int nFutures, double multiplier,
                                 double spot, double r, double q, double t)
        {
            if (nFutures == 0) return;
            var pos = new FuturePosition(ticker, nFutures, multiplier, spot, r, q, t);
            _futures.Add(pos);
        }
    }
}

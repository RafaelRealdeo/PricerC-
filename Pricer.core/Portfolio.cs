using System;
using System.Collections.Generic;
using System.Linq;

namespace Pricer.Core
{
    /// <summary>
    /// Agrège des positions optionnelles et des positions futures.
    /// Expose les métriques de valorisation et de sensibilité au niveau du portefeuille.
    /// </summary>
    public class Portfolio
    {
        // --- options ---

        /// <summary>Liste des options du portefeuille.</summary>
        public List<Option> Options { get; } = new();

        /// <summary>Ajoute une option au portefeuille.</summary>
        public void AddOption(Option o) => Options.Add(o);

        /// <summary>
        /// Valeur Black-Scholes totale des options, pondérée par les quantités et le sens.
        /// </summary>
        public double TotalBS()
            => Options.Sum(o =>
            {
                double price = (o.Type == "C")
                    ? BlackScholes.CallPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma)
                    : BlackScholes.PutPrice(o.Spot, o.Strike, o.T, o.R, o.Q, o.Sigma);
                int qty  = (o.Quantity == 0) ? 1 : Math.Abs(o.Quantity);
                double sign = (o.Side == TradeSide.Sell) ? -1.0 : 1.0;
                return sign * qty * price;
            });

        /// <summary>Delta total du portefeuille d'options (signé, pondéré par quantités).</summary>
        public double OptionsTotalDelta() => Options.Sum(o => o.LineDelta());

        // --- futures ---

        private readonly List<FuturePosition> _futures = new();

        /// <summary>Liste en lecture seule des positions futures.</summary>
        public IReadOnlyList<FuturePosition> Futures => _futures;

        /// <summary>Ajoute une position future au portefeuille.</summary>
        public void AddFuture(FuturePosition p) => _futures.Add(p);

        /// <summary>Supprime une position future du portefeuille.</summary>
        public void RemoveFuture(FuturePosition p) => _futures.Remove(p);

        /// <summary>Supprime toutes les positions futures.</summary>
        public void ClearFutures() => _futures.Clear();

        /// <summary>Revalurise toutes les positions futures avec les paramètres de marché courants.</summary>
        public void RevalueFutures(double spot, double r, double q, double t)
        {
            foreach (var f in _futures) f.Revalue(spot, r, q, t);
        }

        /// <summary>
        /// Met à jour le spot, le taux, le dividende et la maturité de toutes les positions
        /// (options et futures), puis revalurise les futures.
        /// </summary>
        public void RevalueAll(double spot, double r, double q, double t)
        {
            foreach (var o in Options) { o.Spot = spot; o.R = r; o.Q = q; o.T = t; }
            foreach (var f in _futures) f.Revalue(spot, r, q, t);
        }

        // --- agrégats futures ---

        /// <summary>Valeur notionnelle totale des futures (LastPrice × Multiplier × Quantity).</summary>
        public double FuturesPV()  => _futures.Sum(f => f.LastPrice * f.Multiplier * f.Quantity);

        /// <summary>Mark-to-Market total des positions futures.</summary>
        public double FuturesMtM() => _futures.Sum(f => f.MtM);

        /// <
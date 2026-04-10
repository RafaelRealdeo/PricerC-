using System;
using System.Collections.Generic;
using System.Linq;

namespace Pricer.Core
{
    /// <summary>
    /// Utilitaires de delta-hedging : calcul du nombre de futures à trader
    /// pour neutraliser le delta d'un portefeuille d'options.
    /// </summary>
    public static class DeltaHedger
    {
        /// <summary>
        /// Somme des deltas du portefeuille d'options, signés et pondérés par quantités.
        /// </summary>
        public static double OptionsTotalDelta(IEnumerable<Option> options) =>
            options?.Sum(o => o.LineDelta()) ?? 0.0;

        /// <summary>
        /// Nombre de futures à trader pour annuler le delta (hypothèse : 1 future = 1 delta).
        /// Un résultat positif signifie un achat de futures, négatif une vente.
        /// </summary>
        public static int FuturesToTradeUnitDelta(IEnumerable<Option> options)
        {
            double n = -OptionsTotalDelta(options);
            return (int)Math.Round(n, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Delta d'un contrat future : Δ = Multiplier × e^{(r−q)T}.
        /// </summary>
        public static double FutureDeltaPerContract(double multiplier, double r, double q, double T) =>
            multiplier * Math.Exp((r - q) * Math.Max(0.0, 
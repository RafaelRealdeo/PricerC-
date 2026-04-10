using System;
using System.Collections.Generic;
using System.Linq;

namespace Pricer.core
{
    public static class DeltaHedger
    {
        // Somme des deltas (options) déjà signés et pondérés par quantités
        public static double OptionsTotalDelta(IEnumerable<Option> options)
            => options?.Sum(o => o.LineDelta()) ?? 0.0;

        // Hypothèse: 1 future = 1 delta  => nFut = -Δ_total_options
        public static int FuturesToTradeUnitDelta(IEnumerable<Option> options)
        {
            double n = -OptionsTotalDelta(options);
            return (int)Math.Round(n, MidpointRounding.AwayFromZero);
        }

        // Si un jour tu veux considérer le multiplier: Δ_future = M*e^{(r-q)T}
        public static double FutureDeltaPerContract(double multiplier, double r, double q, double T)
            => multiplier * Math.Exp((r - q) * Math.Max(0.0, T));

        public static int FuturesToTrade(IEnumerable<Option> options, double futureDeltaPerContract)
        {
            if (futureDeltaPerContract == 0) throw new ArgumentException("Δ_future ne peut pas être 0.");
            double n = -OptionsTotalDelta(options) / futureDeltaPerContract;
            return (int)Math.Round(n, MidpointRounding.AwayFromZero);
        }
    }
}

using System;

namespace Pricer.core
{
    public static partial class BlackScholes
    {
        // ======== DELTAS ========

        public static double CallDelta(double S, double K, double T, double r, double q, double sigma)
        {
            if (T <= 0 || sigma <= 0)
                return (S > K) ? Math.Exp(-q * T) : 0.0;

            double vsqrtT = sigma * Math.Sqrt(T);
            double d1 = (Math.Log(S / K) + (r - q + 0.5 * sigma * sigma) * T) / vsqrtT;
            return Math.Exp(-q * T) * CND(d1);
        }

        public static double PutDelta(double S, double K, double T, double r, double q, double sigma)
        {
            if (T <= 0 || sigma <= 0)
                return (S < K) ? -Math.Exp(-q * T) : 0.0;

            double vsqrtT = sigma * Math.Sqrt(T);
            double d1 = (Math.Log(S / K) + (r - q + 0.5 * sigma * sigma) * T) / vsqrtT;
            return Math.Exp(-q * T) * (CND(d1) - 1.0);
        }

        // ======== helper ========
        private static double CND(double x)
        {
            double L = Math.Abs(x);
            double k = 1.0 / (1.0 + 0.2316419 * L);
            double ksum = k * (0.319381530 + k * (-0.356563782
                + k * (1.781477937 + k * (-1.821255978 + 1.330274429 * k))));
            double phi = Math.Exp(-0.5 * L * L) / Math.Sqrt(2.0 * Math.PI);
            double cnd = 1.0 - phi * ksum;
            return (x >= 0) ? cnd : 1.0 - cnd;
        }
    }
}

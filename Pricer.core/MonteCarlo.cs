using System;

namespace Pricer.Core
{
    public static class MonteCarlo
    {
        private static readonly Random rng = new Random();

        private static double NextGaussian()
        {
            double u1 = 1.0 - rng.NextDouble();
            double u2 = 1.0 - rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        public static double CallPrice(double S, double K, double T, double r, double q, double sigma, int n)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, S - K);
            double drift = (r - q - 0.5 * sigma * sigma) * T;
            double vol = sigma * Math.Sqrt(T);
            double sum = 0.0;
            for (int i = 0; i < n; i++)
            {
                double z = NextGaussian();
                double ST = S * Math.Exp(drift + vol * z);
                sum += Math.Max(0.0, ST - K);
            }
            return Math.Exp(-r * T) * (sum / n);
        }

        public static double PutPrice(double S, double K, double T, double r, double q, double sigma, int n)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, K - S);
            double drift = (r - q - 0.5 * sigma * sigma) * T;
            double vol = sigma * Math.Sqrt(T);
            double sum = 0.0;
            for (int i = 0; i < n; i++)
            {
                double z = NextGaussian();
                double ST = S * Math.Exp(drift + vol * z);
                sum += Math.Max(0.0, K - ST);
            }
            return Math.Exp(-r * T) * (sum / n);
        }
    }
}

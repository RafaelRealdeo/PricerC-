using System;

namespace Pricer.Core
{
    /// <summary>
    /// Pricing Monte-Carlo d'options européennes vanilles par simulation GBM.
    /// </summary>
    public static class MonteCarlo
    {
        private static readonly Random _rng = new();

        /// <summary>Génère un tirage gaussien N(0,1) par la méthode de Box-Muller.</summary>
        private static double NextGaussian()
        {
            double u1 = 1.0 - _rng.NextDouble();
            double u2 = 1.0 - _rng.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }

        /// <summary>
        /// Prix d'un call européen par simulation Monte-Carlo (n trajectoires GBM).
        /// </summary>
        /// <param name="n">Nombre de simulations.</param>
        public static double CallPrice(double S, double K, double T, double r, double q, double sigma, int n)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, S - K);
            double drift = (r - q - 0.5 * sigma * sigma) * T;
            double vol   = sigma * Math.Sqrt(T);
            double sum   = 0.0;
            for (int i = 0; i < n; i++)
            {
                double ST = S * Math.Exp(drift + vol * NextGaussian());
                sum += Math.Max(0.0, ST - K);
            }
            return Math.Exp(-r * T) * (sum / n);
        }

        /// <summary>
        /// Prix d'un put européen par simulation Monte-Carlo (n trajectoires GBM).
        /// </summary>
        /// <param name="n">Nombre de simulations.</param>
        public static double PutPrice(double S, double K, double T, double r, double q, double
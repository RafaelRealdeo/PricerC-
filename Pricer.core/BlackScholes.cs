using System;

namespace Pricer.Core
{
    /// <summary>
    /// Formules analytiques Black-Scholes-Merton pour options européennes vanilles.
    /// Tous les taux et dividendes sont en continu ; T est exprimé en années.
    /// </summary>
    public static class BlackScholes
    {
        // --- fonctions de base ---

        /// <summary>CDF de la loi normale standard N(0,1), approximation d'Abramowitz &amp; Stegun.</summary>
        public static double NormCdf(double x)
        {
            double sign = x < 0 ? -1 : 1;
            x = Math.Abs(x) / Math.Sqrt(2.0);
            double t = 1.0 / (1.0 + 0.3275911 * x);
            double y = 1.0 - (((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t
                                - 0.284496736) * t + 0.254829592) * t) * Math.Exp(-x * x);
            return 0.5 * (1.0 + sign * y);
        }

        /// <summary>PDF de la loi normale standard.</summary>
        public static double NormPdf(double x) =>
            Math.Exp(-0.5 * x * x) / Math.Sqrt(2.0 * Math.PI);

        /// <summary>Paramètre d1 de Black-Scholes. Retourne NaN si les inputs sont invalides.</summary>
        public static double D1(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            return (Math.Log(S / K) + (r - q + 0.5 * sigma * sigma) * T)
                   / (sigma * Math.Sqrt(T));
        }

        /// <summary>Paramètre d2 = d1 − σ√T.</summary>
        public static double D2(double S, double K, double T, double r, double q, double sigma) =>
            D1(S, K, T, r, q, sigma) - sigma * Math.Sqrt(T);

        private static bool Invalid(double T, double sigma, double S, double K) =>
            T <= 0 || sigma <= 0 || S <= 0 || K <= 0;

        // --- prix ---

        /// <summary>Prix d'un call européen (BS analytique).</summary>
        public static double CallPrice(double S, double K, double T, double r, double q, double sigma)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, S - K);
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            return Math.Exp(-q * T) * S * NormCdf(d1)
                 - Math.Exp(-r * T) * K * NormCdf(d2);
        }

        /// <summary>Prix d'un put européen (BS analytique).</summary>
        public static double PutPrice(double S, double K, double T, double r, double q, double sigma)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, K - S);
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            return Math.Exp(-r * T) * K * NormCdf(-d2)
                 - Math.Exp(-q * T) * S * NormCdf(-d1);
        }

        // --- grecs du premier ordre ---

        /// <summary>Delta d'un call ou d'un put : ∂V/∂S.</summary>
        public static double Delta(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double discQ = Math.Exp(-q * T);
            return isCall ? discQ * NormCdf(d1) : discQ * (NormCdf(d1) - 1.0);
        }

        /// <summary>Delta d'un call (raccourci).</summary>
        public static double CallDelta(double S, double K, double T, double r, double q, double sigma) =>
            Delta(true, S, K, T, r, q, sigma);

        /// <summary>Delta d'un put (raccourci).</summary>
        public static double PutDelta(double S, double K, double T, double r, double q, double sigma) =>
            Delta(false, S, K, T, r, q, sigma);

        /// <summary>Gamma : ∂²V/∂S² (identique pour call et put).</summary>
        public static double Gamma(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return Math.Exp(-q * T) * NormPdf(d1) / (S * sigma * Math.Sqrt(T));
        }

        /// <summary>Vega : ∂V/∂σ (pour 1 point de volatilité absolue).</summary>
        public static double Vega(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return S * Math.Exp(-q * T) * NormPdf(d1) * Math.Sqrt(T);
        }

        /// <summary>Theta : ∂V/∂t (décroissance temporelle, par an).</summary>
        public static double Theta(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double term1 = -S * Math.Exp(-q * T) * NormPdf(d1) * sigma / (2.0 * Math.Sqrt(T));
            double term2 = isCall
                ? q * Math.Exp(-q * T) * S * NormCdf(d1)  - r * Math.Exp(-r * T) * K * NormCdf(d2)
                : q * Math.Exp(-q * T) * S * NormCdf(-d1) - r * Math.Exp(-r * T) * K * NormCdf(-d2);
            return term1 + term2;
        }

        /// <summary>Rho : ∂V/∂r.</summary>
        public static double Rho(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d2 = D2(S, K, T, r, q, sigma);
            return isCall
                ?  K * T * Math.Exp(-r * T) * NormCdf(d2)
                : -K * T * Math.Exp(-r * T) * NormCdf(-d2);
        }

        // --- grecs du second ordre ---

        /// <summary>Vanna : ∂²V/∂S∂σ.</summary>
        public static double Vanna(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return Math.Exp(-q * T) * NormPdf(d1) * Math.Sqrt(T);
        }

        /// <summary>Vomma (Volga) : ∂²V/∂σ².</summary>
        public static double Vomma(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            return Vega(S, K, T, r, q, sigma) * d1 * d2 / sigma;
        }

        /// <summary>Charm : ∂²V/∂S∂t (variation du delta dans le temps).</summary>
        public static double Charm(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double discQ = Math.Exp(-q * T);
            double term = -discQ * NormPdf(d1)
                          * (2 * (r - q) * T - d2 * sigma * Math.Sqrt(T))
                          / (2 * T * sigma * Math.Sqrt(T));
            return isCall
                ? term - q * discQ * NormCdf(d1)
                : term - q * discQ * (NormCdf(d1) - 1.0);
        }

        /// <summary>Speed : ∂³V/∂S³ (variation du gamma par rapport au spot).</summary>
        public static double Speed(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) 
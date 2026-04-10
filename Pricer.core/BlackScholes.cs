using System;

namespace Pricer.Core
{
    public static class BlackScholes
    {
        public static double NormCdf(double x)
        {
            double sign = x < 0 ? -1 : 1;
            x = Math.Abs(x) / Math.Sqrt(2.0);
            double t = 1.0 / (1.0 + 0.3275911 * x);
            double y = 1.0 - (((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - 0.284496736) * t + 0.254829592) * t) * Math.Exp(-x * x);
            return 0.5 * (1.0 + sign * y);
        }
        public static double NormPdf(double x) => Math.Exp(-0.5 * x * x) / Math.Sqrt(2.0 * Math.PI);

        public static double D1(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            return (Math.Log(S / K) + (r - q + 0.5 * sigma * sigma) * T) / (sigma * Math.Sqrt(T));
        }
        public static double D2(double S, double K, double T, double r, double q, double sigma) => D1(S, K, T, r, q, sigma) - sigma * Math.Sqrt(T);
        static bool Invalid(double T, double sigma, double S, double K) => (T <= 0 || sigma <= 0 || S <= 0 || K <= 0);

        // Prix
        public static double CallPrice(double S, double K, double T, double r, double q, double sigma)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, S - K);
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            return Math.Exp(-q * T) * S * NormCdf(d1) - Math.Exp(-r * T) * K * NormCdf(d2);
        }
        public static double PutPrice(double S, double K, double T, double r, double q, double sigma)
        {
            if (T <= 0 || sigma <= 0) return Math.Max(0.0, K - S);
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            return Math.Exp(-r * T) * K * NormCdf(-d2) - Math.Exp(-q * T) * S * NormCdf(-d1);
        }

        // Grecs primaires
        public static double Delta(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double discQ = Math.Exp(-q * T);
            return isCall ? discQ * NormCdf(d1) : discQ * (NormCdf(d1) - 1.0);
        }
        public static double Gamma(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return Math.Exp(-q * T) * NormPdf(d1) / (S * sigma * Math.Sqrt(T));
        }
        public static double Vega(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return S * Math.Exp(-q * T) * NormPdf(d1) * Math.Sqrt(T); // par 1 de vol
        }
        public static double Theta(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double term1 = -S * Math.Exp(-q * T) * NormPdf(d1) * sigma / (2.0 * Math.Sqrt(T));
            double term2 = isCall ? q * Math.Exp(-q * T) * S * NormCdf(d1) - r * Math.Exp(-r * T) * K * NormCdf(d2)
                                  : q * Math.Exp(-q * T) * S * NormCdf(-d1) - r * Math.Exp(-r * T) * K * NormCdf(-d2);
            return term1 + term2; // par an
        }
        public static double Rho(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            return isCall ? K * T * Math.Exp(-r * T) * NormCdf(d2)
                          : -K * T * Math.Exp(-r * T) * NormCdf(-d2);
        }

        // Grecs secondaires
        public static double Vanna(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return Math.Exp(-q * T) * NormPdf(d1) * Math.Sqrt(T);
        }
        public static double Vomma(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double vega = Vega(S, K, T, r, q, sigma);
            return vega * d1 * d2 / sigma;
        }
        public static double Charm(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double discQ = Math.Exp(-q * T);
            double term = -discQ * NormPdf(d1) * (2 * (r - q) * T - d2 * sigma * Math.Sqrt(T)) / (2 * T * sigma * Math.Sqrt(T));
            return isCall ? term - q * discQ * NormCdf(d1) : term - q * discQ * (NormCdf(d1) - 1.0);
        }
        public static double Speed(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double g = Gamma(S, K, T, r, q, sigma);
            double d1 = D1(S, K, T, r, q, sigma);
            return -g * (d1 / (S * sigma * Math.Sqrt(T)) + 1.0 / S);
        }
        public static double Color(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double discQ = Math.Exp(-q * T);
            double num = discQ * NormPdf(d1);
            double t32 = 2 * T * Math.Sqrt(T);
            return num * (2 * q * T + 1 + d1 * d2) / (S * sigma * t32);
        }
        public static double Zomma(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            return Gamma(S, K, T, r, q, sigma) * (d1 * (d1 - sigma * Math.Sqrt(T)) - 1) / sigma;
        }
        public static double Ultima(double S, double K, double T, double r, double q, double sigma)
        {
            if (Invalid(T, sigma, S, K)) return double.NaN;
            double d1 = D1(S, K, T, r, q, sigma);
            double d2 = d1 - sigma * Math.Sqrt(T);
            double vega = Vega(S, K, T, r, q, sigma);
            return -vega * (d1 * d2 * (1 - d1 * d2) + d1 * d1 + d2 * d2) / (sigma * sigma);
        }
        public static double LambdaElasticity(bool isCall, double S, double K, double T, double r, double q, double sigma)
        {
            double price = isCall ? CallPrice(S, K, T, r, q, sigma) : PutPrice(S, K, T, r, q, sigma);
            if (price <= 1e-12) return double.NaN;
            double delta = Delta(isCall, S, K, T, r, q, sigma);
            return delta * S / price;
        }
    }
}

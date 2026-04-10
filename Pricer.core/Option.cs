namespace Pricer.Core
{
    /// <summary>
    /// Représente une position optionnelle (call ou put européen) dans le portefeuille.
    /// </summary>
    public class Option
    {
        /// <summary>Type de l'option : "C" (call) ou "P" (put).</summary>
        public string Type { get; set; }

        /// <summary>Prix spot du sous-jacent.</summary>
        public double Spot { get; set; }

        /// <summary>Prix d'exercice.</summary>
        public double Strike { get; set; }

        /// <summary>Maturité résiduelle en années.</summary>
        public double T { get; set; }

        /// <summary>Taux sans risque en continu.</summary>
        public double R { get; set; }

        /// <summary>Taux de dividende continu.</summary>
        public double Q { get; set; }

        /// <summary>Volatilité implicite.</summary>
        public double Sigma { get; set; }

        /// <summary>Nombre de contrats (valeur absolue utilisée dans les calculs).</summary>
        public int Quantity { get; set; }

        /// <summary>Sens de la transaction : achat ou vente.</summary>
        public TradeSide Side { get; set; }

        /// <summary>Ticker Yahoo Finance du sous-jacent (ex. : "AAPL", "BNP.PA").</summary>
        public string Ticker { get; set; } = string.Empty;

        /// <summary>Devise de cotation déduite du ticker (ex. : "USD", "EUR").</summary>
        public string Devise { get;
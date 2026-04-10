using System;

namespace Pricer.Core
{
    /// <summary>
    /// Position sur un contrat future.
    /// Prix théorique : F = S₀ × e^{(r−q)T}.
    /// Mark-to-Market : MtM = (F − EntryPrice) × Multiplier × Quantity.
    /// Une quantité positive représente une position longue, négative une position courte.
    /// </summary>
    public sealed class FuturePosition
    {
        /// <summary>Ticker du sous-jacent.</summary>
        public string Ticker { get; }

        /// <summary>Nombre de contrats (positif = long, négatif = short).</summary>
        public int Quantity { get; }

        /// <summary>Valeur d'un point de l'indice (ex. : 10 €/point).</summary>
        public double Multiplier { get; }

        /// <summary>Prix spot courant du sous-jacent.</summary>
        public double S0 { get; private set; }

        /// <summary>Taux sans risque en continu.</summary>
        public double R { get; private set; }

        /// <summary>Taux de dividende continu.</summary>
        public double Q { get; private set; }

        /// <summary>Maturité résiduelle en années.</summary>
        public double T { get; private set; }

        /// <summary>Prix future au moment de l'entrée en position.</summary>
        public double EntryPrice { get; }

        /// <summary>Dernier prix future théorique calculé.</summary>
        public double LastPrice { get; private set; }

        /// <summary>Mark-to-Market de la position.</summary>
        public double MtM { get; private set; }

        /// <summary>Delta de la position : Multiplier × Quantity × e^{(r−q)T}.</summary>
        public double Delta { get; private set; }

        /// <summary>
        /// Initialise la position et calcule les métriques initiales.
        /// </summary>
        /// <param name="entryPrice">Prix d'entrée optionnel ; si null, utilise le prix théorique courant.</param>
        public FuturePosition(string ticker, int quantity, double multiplier,
                              double s0, double r, double q, double t,
                              double? entryPrice = null)
        {
            if 
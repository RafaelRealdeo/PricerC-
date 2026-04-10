using Pricer.Core;

namespace Pricer.core
{
    public class Option
    {
        // Hypothèse: ces propriétés existent déjà chez toi
        public string Type { get; set; }   // "C" ou "P"
        public double Spot { get; set; }
        public double Strike { get; set; }
        public double T { get; set; }      // années
        public double R { get; set; }      // taux sans risque (continu)
        public double Q { get; set; }      // dividende (continu)
        public double Sigma { get; set; }  // volatilité
        public int Quantity { get; set; }  // nb contrats
        public TradeSide Side { get; set; }// Buy / Sell

        // --- AJOUTS ---

        // Delta par option, signé finance (call>0, put<0) puis côté (Sell inverse le signe)
        public double SignedDeltaPerOption()
        {
            double raw = (Type == "C")
                ? BlackScholes.CallDelta(Spot, Strike, T, R, Q, Sigma)
                : BlackScholes.PutDelta(Spot, Strike, T, R, Q, Sigma);
            double side = (Side == TradeSide.Sell) ? -1.0 : 1.0;
            return side * raw;
        }

        // Delta de la LIGNE (delta/option * quantité absolue ; si Quantity==0 => 1)
        public double LineDelta()
        {
            int qty = (Quantity == 0) ? 1 : System.Math.Abs(Quantity);
            return SignedDeltaPerOption() * qty;
        }
    }
}

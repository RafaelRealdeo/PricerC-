# PricerC# — Options & Futures Pricer (WPF)

Application de bureau WPF (.NET 8) pour pricer des options européennes vanilles et des futures, calculer les grecs Black-Scholes, et visualiser payoff / PnL par le biais de ScottPlot.

---

## Prérequis

| Outil | Version minimale |
|---|---|
| [.NET SDK](https://dotnet.microsoft.com/download) | 8.0 |
| Visual Studio | 2022 (avec charge de travail **Développement .NET Desktop**) |
| Windows | 10 / 11 (application WPF) |

Les dépendances NuGet sont restaurées automatiquement au build.

---

## Structure du projet

```
Pricer App.sln
├── Pricer.core/          # Bibliothèque de calcul (.NET 8)
│   ├── BlackScholes.cs       Formules BS analytiques + grecs (1er et 2e ordre)
│   ├── MonteCarlo.cs         Pricing Monte-Carlo GBM
│   ├── Option.cs             Modèle d'une position optionnelle
│   ├── Portfolio.cs          Agrégation options + futures
│   ├── FuturePosition.cs     Modèle d'une position future
│   ├── DeltaHedge.cs         Utilitaires de delta-hedging
│   ├── Class1.cs             Enum TradeSide (Buy / Sell)
│   └── Services/
│       └── Rates.cs          Taux sans risque (FRED API + fallback statique)
└── Pricer_App/           # Application WPF (.NET 8-windows)
    ├── MainWindow.xaml       Interface utilisateur
    └── MainWindow.xaml.cs    Logique : saisie, portfolio, plots
```

---

## Lancer l'application

### Via Visual Studio 2022

1. Ouvrir `Pricer App.sln`
2. Définir `Pricer_App` comme projet de démarrage
3. `Ctrl+F5` (exécuter sans débogage)

### Via la CLI .NET

```bash
cd Pricer_App
dotnet run
```

---

## Fonctionnalités

### Pricing

- **Black-Scholes analytique** — call et put européens vanilles
- **Monte-Carlo GBM** — simulation de n trajectoires (configurable, défaut 100 000)
- **Taux sans risque automatique** — interrogation de l'API FRED pour l'USD, courbes statiques pour EUR / GBP / autres (configurable via `FRED_API_KEY` dans `Rates.cs`)

### Grecs Black-Scholes

| Ordre | Grecs |
|---|---|
| 1er ordre | Delta (Δ), Gamma (Γ), Vega, Theta, Rho |
| 2e ordre | Vanna, Vomma, Charm, Speed, Color, Zomma, Ultima, Lambda |

### Portefeuille

- Ajout / suppression de positions optionnelles et futures
- Recalcul en temps réel après modification des paramètres de marché
- Delta-hedging automatique (1 future = 1 delta ou delta par contrat pondéré)

### Visualisation (ScottPlot 5)

- **Payoff / PnL** — payoff signé + PnL net des primes, avec break-even automatique
- **Overlay grecs** — courbe par position + somme du portefeuille
- Support des positions futures dans le payoff et le delta overlay

---

## Configuration

### Clé API FRED (optionnel)

Pour récupérer les taux USD en temps réel, renseigner la clé dans `Pricer.core/Services/Rates.cs` :

```csharp
private const string FRED_API_KEY = "votre_clé_ici";
```

Clé gratuite disponible sur [fred.stlouisfed.org](https://fred.stlouisfed.org/docs/api/api_key.html).
Sans clé, l'application utilise des courbes de taux statiques (USD / EUR / GBP).

---

## Packages NuGet

Voir [`PACKAGES.md`](PACKAGES.md) pour le détail des dépendances.

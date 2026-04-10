# Dépendances NuGet

## Pricer_App (application WPF)

| Package | Version | Description |
|---|---|---|
| [ScottPlot](https://www.nuget.org/packages/ScottPlot) | 5.0.56 | Bibliothèque de tracé 2D haute performance |
| [ScottPlot.WPF](https://www.nuget.org/packages/ScottPlot.WPF) | 5.0.56 | Contrôle WPF `WpfPlot` pour ScottPlot |

## Pricer.core (bibliothèque)

Aucune dépendance NuGet externe — uniquement les APIs du framework .NET 8 :

| Namespace utilisé | Rôle |
|---|---|
| `System.Math` | Calculs mathématiques (exp, log, sqrt…) |
| `System.Net.Http.HttpClient` | Appels HTTP vers l'API FRED |
| `System.Text.Json` | Désérialisation des réponses FRED |
| `System.Threading.Tasks` | Méthodes asynchrones (`async/await`) |

## Restauration des packages

Les packages sont restaurés automatiquement par Visual Studio ou via :

```bash
dotnet restore
```

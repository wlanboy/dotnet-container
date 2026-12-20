# Projektdatei

`dotnetrest/dotnetrest.csproj` nutzt das SDK `Microsoft.NET.Sdk.Web` mit `net10.0`. Das Target-Framework
muss zu den Image-Tags `10.0` passen.

| Property | Wert | Wirkung |
| --- | --- | --- |
| `Version` | `1.0.0` | Quelle für OCI-Label `version` und Chart-`appVersion` |
| `RuntimeIdentifiers` | `linux-x64` | AOT baut pro Plattform |
| `Nullable`, `ImplicitUsings` | `enable` | Standard |
| `InvariantGlobalization` | `true` | keine ICU-Daten, kein `libicu` im Image |
| `SelfContained`, `PublishSelfContained` | `true` | Runtime im Output |
| `PublishAot` | `true` | nativer Code |
| `EventSourceSupport` | `false` | Trimmer entfernt EventSource-Code |
| `HttpActivityPropagationSupport` | `false` | nur solange kein Tracing-Backend existiert |
| `CopyOutputSymbolsToPublishDirectory` | `false` | `.dbg`-Datei (~25 MB) bleibt aus dem Image |
| `TreatWarningsAsErrors` | `true` | Trim-, AOT- und Compiler-Warnungen brechen den Build |

## Weitere Einträge

- `appsettings.Development.json` hat `CopyToPublishDirectory="Never"` und landet nicht im Image.
- `Microsoft.AspNetCore.OpenApi` in der Version 10.0.x, passend zum Framework.

## Plattformwechsel

Ein Wechsel auf `linux-arm64` ändert den RID an drei Stellen: in der csproj sowie bei `restore -r` und `publish -r` im Dockerfile.

## Updates prüfen

```bash
dotnet list package --outdated
```

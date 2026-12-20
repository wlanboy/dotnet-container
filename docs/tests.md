# Tests

Das Projekt `dotnetrest.Tests/` nutzt xUnit v3 und `WebApplicationFactory<Program>`. Die App läuft im
Testprozess, ohne AOT und ohne Container.

## Ausführen

```bash
dotnet test --solution dotnetrest.slnx
```

`global.json` stellt `dotnet test` auf die Microsoft.Testing.Platform um. Deshalb wird die Solution mit
`--solution` übergeben.

## Dateien

| Datei | Inhalt |
| --- | --- |
| `TodoApiFactory.cs` | ersetzt `TimeProvider` durch einen `FakeTimeProvider` (15.01.2026 12:00 UTC) |
| `TodoEndpointsTests.cs` | alle fünf IDs, Fälligkeitsdaten, `200` und `404`, camelCase, ISO-Datum, `null` |
| `HealthEndpointsTests.cs` | `/health/live` und `/health/ready` antworten `200` mit `Healthy` |

## Feste Uhrzeit

`TodoService` bekommt die Zeit über `TimeProvider`. Die Fälligkeitsdaten einiger Todos hängen am aktuellen
Tag, mit dem festen Datum bleiben die Tests stabil.

## Self-Contained-Referenz

`dotnetrest` ist self-contained, das Testprojekt nicht. `dotnetrest.Tests.csproj` setzt deshalb
`ValidateExecutableReferencesMatchSelfContained=false`, sonst bricht der Build mit `NETSDK1151` ab.

## Grenzen

Die Tests laufen auf der JIT-Runtime. AOT-spezifische Fehler, etwa ein fehlender Eintrag im
`AppJsonSerializerContext`, zeigen sich erst im Container. Ein Smoke-Test gegen das Image (siehe
[docker-image.md](docker-image.md)) deckt das ab.

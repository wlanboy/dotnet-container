# Das Projekt dotnetrest

Diese Seite beschreibt die Todo-REST-API in `dotnetrest/`, also den Aufbau von `Program.cs` mit Minimal APIs, die AOT-Schalter in `dotnetrest.csproj`, die Endpunkte, die Konfiguration sowie Logging und Health-Checks.
Am Ende steht, was das Testprojekt `dotnetrest.Tests/` prüft.

## Dateien

| Datei | Inhalt |
| --- | --- |
| `Program.cs` | Host-Setup mit `CreateSlimBuilder`, Konfigurations-Overlay, Logging, Services, Middleware und Endpunkt-Mapping |
| `TodoEndpoints.cs` | Extension-Methode `MapTodoEndpoints` mit der Route-Gruppe `/todos` |
| `TodoService.cs` | In-Memory-Datenhaltung mit fünf Beispiel-Todos |
| `Todo.cs` | Record `Todo(int Id, string? Title, DateOnly? DueBy = null, bool IsComplete = false)` |
| `AppJsonSerializerContext.cs` | JSON-Source-Generator-Context für `Todo[]` |
| `appsettings.json` | Basis-Konfiguration mit Log-Levels, `AllowedHosts` und Kestrel-Limits |
| `appsettings.Development.json` | Log-Levels für die lokale Entwicklung, wird nicht publiziert |
| `Properties/launchSettings.json` | Profil `http` für `dotnet run` auf `http://localhost:5230` mit `ASPNETCORE_ENVIRONMENT=Development` |
| `dotnetrest.http` | Beispiel-Requests für `GET /todos/` und `GET /todos/1` |
| `Dockerfile`, `.dockerignore` | Multi-Stage-Build für das AOT-Image, beschrieben in der [readme.md](../readme.md) |

## Aufbau von Program.cs

`Program.cs` nutzt Top-Level-Statements und arbeitet diese Schritte der Reihe nach ab:

1. `WebApplication.CreateSlimBuilder(args)` erzeugt den Builder. Der Slim-Builder registriert weniger Features als `CreateBuilder` und ist für Native AOT gedacht.
2. Die Konfiguration bekommt `/app/config/appsettings.Production.json` als optionale Datei ohne Reload. Danach hängt `Program.cs` Environment-Variablen und Kommandozeilen-Argumente erneut an, damit sie weiter Vorrang vor allen JSON-Dateien haben.
3. Außerhalb von `Development` aktiviert `builder.Logging.AddJsonConsole()` den JSON-Formatter für die Konsole.
4. `HostOptions.ShutdownTimeout` steht auf 30 Sekunden. Laufende Requests haben nach `SIGTERM` so lange Zeit, bevor sich der Host hart beendet.
5. `ConfigureHttpJsonOptions` setzt `AppJsonSerializerContext.Default` an die erste Stelle der `TypeInfoResolverChain`.
6. `Program.cs` ruft `AddOpenApi()` auf und registriert `TimeProvider.System` und `TodoService` als Singletons, dazu zwei Health-Checks mit den Tags `live` und `ready` sowie `AddProblemDetails()`.
7. Nach `builder.Build()` folgen `UseExceptionHandler()`, in `Development` zusätzlich `MapOpenApi()`, die beiden Health-Endpunkte und `MapTodoEndpoints()`.
8. `app.Run()` startet Kestrel.

Die Endpunkte liegen nicht in `Program.cs`, sondern in `TodoEndpoints.cs`. `MapTodoEndpoints` legt mit `MapGroup("/todos")` eine Route-Gruppe an und hängt die Handler als Lambdas daran. Die Handler bekommen `TodoService` per Parameter aus der Dependency Injection.

## AOT-Schalter in dotnetrest.csproj

Das Projekt nutzt das SDK `Microsoft.NET.Sdk.Web` mit dem Target-Framework `net10.0`. Die Eigenschaften im `PropertyGroup` haben diese Wirkung:

| Eigenschaft | Wert | Wirkung |
| --- | --- | --- |
| `PublishAot` | `true` | Der Publish erzeugt nativen Maschinencode statt IL mit JIT. |
| `RuntimeIdentifiers` | `linux-x64` | AOT-Binaries sind plattformspezifisch. Der Docker-Build nutzt `linux-x64`, weitere RIDs stehen als Kommentar in der Datei. |
| `SelfContained`, `PublishSelfContained` | `true` | Die Runtime liegt im Output, das Runtime-Image braucht kein `dotnet`- oder `aspnet`-Image. |
| `InvariantGlobalization` | `true` | Ohne ICU- und Kulturdaten wird das Binary kleiner, und das Runtime-Image braucht kein `libicu`. |
| `EventSourceSupport` | `false` | Der Trimmer entfernt die EventSource/EventPipe-Infrastruktur. Im Container ist sie wegen `DOTNET_EnableDiagnostics=0` ohnehin abgeschaltet. |
| `HttpActivityPropagationSupport` | `false` | Die automatische Activity-Propagation für Distributed Tracing entfällt, weil es kein Tracing-Backend gibt. |
| `CopyOutputSymbolsToPublishDirectory` | `false` | Die Debug-Symbole `dotnetrest.dbg` (laut Kommentar etwa 25 MB) landen nicht im Publish-Ordner und damit nicht im Image. Unter `bin/` und `obj/` bleiben sie erhalten. |
| `Nullable` | `enable` | Nullable-Referenztypen mit Compiler-Warnungen |
| `ImplicitUsings` | `enable` | Implizite `using`-Direktiven |

Zwei Einträge im `ItemGroup` ergänzen die Schalter. `appsettings.Development.json` hat `CopyToPublishDirectory="Never"` und kommt nicht ins Image. Das Paket `Microsoft.AspNetCore.OpenApi` (Version 10.0.14) zieht den OpenAPI-Support nach, den `CreateSlimBuilder` nicht mitbringt.

Native AOT erlaubt keine Serialisierung per Reflection zur Laufzeit. Deshalb erzeugt der Source-Generator in `AppJsonSerializerContext` den Serialisierungscode für `Todo[]` schon beim Build. Ein neuer Typ, den ein Endpunkt als JSON zurückgibt oder annimmt, braucht dort ein eigenes `[JsonSerializable(typeof(...))]`-Attribut.

## Endpunkte

| Methode | Pfad | Antwort |
| --- | --- | --- |
| GET | `/todos` | `200` mit allen Todos als JSON-Array |
| GET | `/todos/{id}` | `200` mit dem Todo oder `404`, wenn die ID nicht existiert |
| GET | `/health/live` | `200` mit dem Text `Healthy` |
| GET | `/health/ready` | `200` mit dem Text `Healthy` |
| GET | `/openapi/v1.json` | OpenAPI-Dokument, nur bei `ASPNETCORE_ENVIRONMENT=Development` |

`GET /todos` heißt intern `GetTodos`, `GET /todos/{id}` heißt `GetTodoById` (`WithName`). Der Handler für `/todos/{id}` gibt `Results<Ok<Todo>, NotFound>` zurück. Durch den typisierten Rückgabewert kennt OpenAPI beide Statuscodes.

Das JSON nutzt camelCase-Feldnamen und ISO-Datumswerte, zum Beispiel:

```json
{ "id": 3, "title": "Do the laundry", "dueBy": "2026-01-16", "isComplete": false }
```

Ein Todo ohne Fälligkeitsdatum liefert `"dueBy": null`.

`TodoService` erzeugt die fünf Beispiel-Todos einmal beim Erstellen des Singletons. Die Fälligkeitsdaten von Todo 2, 3 und 5 liegen relativ zum aktuellen Tag (heute, morgen, übermorgen). Den Tag liefert der injizierte `TimeProvider`, damit die Tests ein festes Datum setzen können. Schreibende Endpunkte gibt es nicht.

## Konfiguration

Die Konfiguration kommt aus diesen Quellen, von niedriger zu hoher Priorität:

1. `appsettings.json` aus dem Image und die Datei zur Environment, falls vorhanden (`appsettings.Development.json` lokal),
2. `/app/config/appsettings.Production.json` als optionales Overlay, in Kubernetes aus der ConfigMap, die das Helm-Chart aus dem Value `appsettings` erzeugt,
3. Environment-Variablen,
4. Kommandozeilen-Argumente.

Das Overlay lädt `Program.cs` mit `reloadOnChange: false`. Laut Kommentar rollt Kubernetes ConfigMap-Updates über einen Tausch des `..data`-Symlinks aus, den der `FileSystemWatcher` meist nicht bemerkt, und die Kestrel-Limits liest Kestrel ohnehin nur beim Start. Das Helm-Chart setzt deshalb eine Checksumme der ConfigMap als Pod-Annotation, sodass `helm upgrade` die Pods bei Änderungen neu ausrollt.

`appsettings.json` setzt diese Werte:

| Schlüssel | Wert |
| --- | --- |
| `Logging:LogLevel:Default` | `Information` |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` |
| `AllowedHosts` | `*` |
| `Kestrel:Limits:MaxRequestBodySize` | `1048576` (1 MiB) |
| `Kestrel:Limits:MaxConcurrentConnections` | `100` |

Die Kestrel-Limits begrenzen Request-Größe und Verbindungszahl schon in der App, bevor ein vorgelagerter Reverse Proxy oder Ingress eingreift. Die `appsettings` in `dotnetrest-chart/values.yaml` heben `MaxConcurrentConnections` auf 500 und setzt das Default-Log-Level auf `Warning`.

Den HTTP-Port setzt das Dockerfile über `ASPNETCORE_HTTP_PORTS=8080`. Lokal gilt die `applicationUrl` aus `launchSettings.json`, also Port 5230.

## Logging

In `Development` bleibt der `simple`-Formatter aktiv, den `CreateSlimBuilder` mit `AddSimpleConsole()` registriert. In allen anderen Environments schaltet `AddJsonConsole()` auf JSON-Ausgabe um, damit Log-Aggregatoren die Zeilen ohne eigenes Parsing lesen können.

Die Einstellung `Logging:Console:FormatterName` in den appsettings hat mit dem Slim-Builder keine Wirkung. `AddSimpleConsole()` setzt den Formatter fest auf `simple`, und erst der spätere Aufruf von `AddJsonConsole()` überschreibt ihn. Die Log-Levels aus `Logging:LogLevel` wirken dagegen normal.

## Health-Checks und Fehlerbehandlung

Kubernetes erwartet getrennte Endpunkte für Liveness (der Prozess läuft) und Readiness (der Prozess kann Traffic annehmen). `AddHealthChecks()` registriert dafür zwei Checks, `live` und `ready`, die beide fest `HealthCheckResult.Healthy()` zurückgeben. `MapHealthChecks` filtert über das Tag, sodass `/health/live` nur den Check `live` und `/health/ready` nur den Check `ready` ausführt. Das Helm-Chart nutzt `/health/ready` als Readiness-Probe und `/health/live` als Liveness-Probe auf Port 8080.

Externe Abhängigkeiten gibt es nicht, deshalb prüft keiner der Checks etwas Reales. Eine Datenbank oder ein Message-Broker bräuchte einen eigenen Check mit dem Tag `ready`.

`AddProblemDetails()` zusammen mit `UseExceptionHandler()` sorgt dafür, dass eine unbehandelte Exception eine Antwort mit Status 500 und einem `ProblemDetails`-Body nach RFC 7807 liefert statt einer leeren 500er-Antwort.

## Tests in dotnetrest.Tests

Das Testprojekt `dotnetrest.Tests/` nutzt xUnit v3 und startet die App mit `WebApplicationFactory<Program>` im Testprozess, also ohne AOT und ohne Container.

| Datei | Inhalt |
| --- | --- |
| `TodoApiFactory.cs` | Ersetzt `TimeProvider` durch einen `FakeTimeProvider` mit dem festen Zeitpunkt 15.01.2026 12:00 UTC |
| `TodoEndpointsTests.cs` | Prüft alle fünf IDs, die Fälligkeitsdaten relativ zum festen Datum, `200` und `404` für `/todos/{id}`, camelCase und ISO-Datum im JSON und `null` für ein fehlendes Datum |
| `HealthEndpointsTests.cs` | Prüft, dass `/health/live` und `/health/ready` mit `200` und `Healthy` antworten |

Weil `dotnetrest` self-contained ist und das Testprojekt nicht, setzt `dotnetrest.Tests.csproj` den Schalter `ValidateExecutableReferencesMatchSelfContained=false`. Ohne ihn bricht der Build laut Kommentar mit `NETSDK1151` ab. `global.json` stellt `dotnet test` auf die Microsoft.Testing.Platform um, deshalb braucht der Aufruf `--solution`:

```bash
dotnet test --solution dotnetrest.slnx
```

## Lokal starten

```bash
dotnet run --project dotnetrest
curl http://localhost:5230/todos
curl http://localhost:5230/openapi/v1.json
```

`launchSettings.json` setzt dabei `ASPNETCORE_ENVIRONMENT=Development`, sodass das OpenAPI-Dokument verfügbar ist und die Logs im `simple`-Format erscheinen. Build und Start des Container-Images beschreibt die [readme.md](../readme.md).

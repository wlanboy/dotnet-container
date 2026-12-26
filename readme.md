# dotnet-container

Minimale Todo-REST-API auf Basis von ASP.NET Core Minimal APIs (.NET 10), gebaut als
schlankes, produktionsnahes Container-Image mit Native AOT.

Aufbau von `Program.cs`, AOT-Schalter im csproj, Endpunkte, Konfiguration, Logging, Health-Checks
und Tests beschreibt [dotnetrest/dotnetrest.md](dotnetrest/dotnetrest.md).

## Projektstruktur

```
dotnetrest/
├── Program.cs                      # App-Setup, Middleware, Health-Check-Wiring
├── TodoEndpoints.cs                 # Endpunkt-Definitionen (MapTodoEndpoints)
├── LlmsTxtEndpoints.cs              # GET /llms.txt aus eingebetteter Ressource
├── llms.txt                         # Projektbeschreibung für LLMs, im Binary eingebettet
├── AppJsonSerializerContext.cs      # JSON-Source-Generator-Context (AOT)
├── Todo.cs                          # Todo-Record
├── TodoService.cs                   # In-Memory-Datenhaltung (Demo, kein DB-Zugriff)
├── appsettings.json                 # Basis-Konfiguration (Prod)
├── appsettings.Development.json     # Override für lokale Entwicklung
├── dotnetrest.csproj
├── dotnetrest.md                   # Erklärung von Program.cs, csproj, Endpunkten und Konfiguration
├── Dockerfile
dotnetrest.Tests/                   # Integrationstests (xUnit v3, WebApplicationFactory)
├── TodoApiFactory.cs                # startet die App in-memory mit fester Uhrzeit (FakeTimeProvider)
├── TodoEndpointsTests.cs            # /todos, /todos/{id} (200/404), JSON-Format
├── HealthEndpointsTests.cs          # /health/live, /health/ready
dotnetrest-chart/                   # Helm-Chart (Istio, Traefik oder ohne Ingress)
├── Chart.yaml                       # appVersion = <Version> aus dotnetrest.csproj, Image-Tag latest
├── values.yaml                      # Replicas, Ressourcen, Probes, Shutdown, appsettings-Overlay
├── values-istio.yaml / values-traefik.yaml
├── templates/                       # Deployment, Service, ConfigMap, PDB, Istio-/Traefik-Ressourcen
├── dotnetrest-chart.md              # Values, Installation, Prüfen
```

## Endpunkte

| Methode | Pfad             | Zweck                          |
|---------|------------------|---------------------------------|
| GET     | `/todos`         | Alle Todos auflisten            |
| GET     | `/todos/{id}`    | Einzelnes Todo per ID           |
| GET     | `/health/live`   | Liveness-Probe (K8s)            |
| GET     | `/health/ready`  | Readiness-Probe (K8s)           |
| GET     | `/openapi/v1.json` | OpenAPI-Doku (nur in Development) |
| GET     | `/llms.txt`      | Projektbeschreibung für LLMs (`text/plain`, eingebettet aus `dotnetrest/llms.txt`) |

Schreibende Endpunkte (POST/PUT/DELETE) sind aktuell nicht implementiert, die
`TodoService`-Daten sind rein statisch für Demo-Zwecke.

### OpenAPI

Das Paket `Microsoft.AspNetCore.OpenApi` ist bewusst im Production-Binary enthalten.
`AddOpenApi()` wird immer registriert, der Endpunkt `/openapi/v1.json` aber nur bei
`ASPNETCORE_ENVIRONMENT=Development` gemappt (`Program.cs`). Das Image setzt keine
Environment, läuft also als `Production`, dort liefert `/openapi/v1.json` 404.

Damit gibt es ein Binary für alle Umgebungen, ohne Build-Varianten oder bedingte
Paketreferenzen. Der Preis ist etwas mehr Binary-Größe für Code, der in Production nicht
läuft.

Dokument lokal abrufen:

```bash
dotnet run --project dotnetrest          # launchSettings.json setzt Development
curl http://localhost:5230/openapi/v1.json
```

Im Container nur zum Debuggen, nicht in Kubernetes:

```bash
docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Development dotnetrest
curl http://localhost:8080/openapi/v1.json
```

## Tests

```bash
dotnet test --solution dotnetrest.slnx
```

`global.json` stellt `dotnet test` auf die Microsoft.Testing.Platform um, die xunit.v3
mitbringt. Deshalb wird die Solution mit `--solution` übergeben.

Die Tests starten die App per `WebApplicationFactory<Program>` im Testprozess, ohne AOT
und ohne Container. `TodoService` bekommt die Uhrzeit über `TimeProvider`, die Tests
setzen einen `FakeTimeProvider` mit festem Datum ein. Das Testprojekt referenziert die
Self-Contained-App und braucht dafür
`ValidateExecutableReferencesMatchSelfContained=false`.

## Konfiguration überschreiben (`/app/config`-Overlay)

`Program.cs` lädt zusätzlich zur image-gebackenen `appsettings.json` optional
`/app/config/appsettings.Production.json`, danach erneut Environment-Variablen
(siehe Kommentar in `Program.cs`). Priorität, von niedrig nach hoch:

1. `appsettings.json` (im Image, `ASPNETCORE_ENVIRONMENT`-Datei falls vorhanden)
2. `/app/config/appsettings.Production.json` (Overlay, optional)
3. Environment-Variablen (z.B. `ASPNETCORE_...`, per ConfigMap/Secret als env oder direkt gesetzt)

### Updates
```
dotnet list package --outdated
dotnet tool install --global dotnet-outdated-tool 
dotnet outdated -u
```

### Docker run

```bash
docker build --build-arg REVISION=$(git rev-parse HEAD) -t dotnetrest ./dotnetrest

# ohne Overlay - appsettings.json aus dem Image greift
docker run --rm -p 8080:8080 dotnetrest

# mit lokalem Overlay, analog zum ConfigMap-Mount aus dem Helm-Chart
docker run --rm -p 8080:8080 \
  -v "$(pwd)/appsettings.Production.json:/app/config/appsettings.Production.json:ro" \
  dotnetrest
```

### Kubernetes

```bash
kubectl create namespace dotnetrest
kubectl label namespace dotnetrest istio-injection=enabled --overwrite
helm upgrade --install dotnetrest ./dotnetrest-chart -n dotnetrest -f dotnetrest-chart/values-istio.yaml
```

Das Overlay für `/app/config/appsettings.Production.json` steht als YAML-Objekt unter `appsettings` in
`dotnetrest-chart/values.yaml`. Mit `--set appsettings=null` entfällt es, dann gilt die `appsettings.json`
aus dem Image. Bei `ingress.controller: istio` erzwingt eine `PeerAuthentication` STRICT-mTLS im Namespace.
Values, Traefik-Variante, lokaler Test mit kind und Troubleshooting stehen in
[`dotnetrest-chart/dotnetrest-chart.md`](dotnetrest-chart/dotnetrest-chart.md).

## Warum Native AOT?

Statt eines JIT-basierten `dotnet`-Runtime-Images wird die App zu nativem
Maschinencode kompiliert (`PublishAot=true` in der `.csproj`). Das bringt für den
Container-Betrieb:

- **Schnellerer Kaltstart** (Millisekunden statt Sekunden), relevant bei
  Scale-to-Zero / häufigen Neustarts (K8s, Cloud Run, etc.)
- **Kleineres Image**, da keine .NET-Runtime mitgeliefert werden muss, sondern nur
  das kompilierte Binary + OS-Bibliotheken (`runtime-deps`-Basisimage)
- **Weniger Angriffsfläche**, da kein JIT/Reflection-Stack im Container läuft

Preis dafür: kein Reflection zur Laufzeit, daher `CreateSlimBuilder()` +
JSON-Source-Generator (`AppJsonSerializerContext`) statt Standard-Serializer.

## Design-Entscheidungen im Dockerfile

- **Multi-Stage-Build**: Build-Stage (`sdk:10.0-aot`, enthält die für AOT nötige
  Clang-Toolchain) und Runtime-Stage (`runtime-deps:10.0`, keine .NET-Runtime)
  sind getrennt, damit SDK/Toolchain/Sourcecode nicht im finalen Image landen.
- **Layer-Caching für `restore`**: Zuerst nur die `.csproj` kopieren und
  restaurieren, danach erst den Sourcecode. Solange sich Abhängigkeiten nicht
  ändern, bleibt der Restore-Layer im Docker-Cache erhalten.
- **NuGet-Cache-Mount** (`--mount=type=cache,target=/root/.nuget/packages`):
  zusätzlich zum Layer-Cache wird der NuGet-Paket-Cache über BuildKit gemountet,
  damit auch bei einem Cache-Miss (z.B. nach `git clean` oder auf einem neuen
  Build-Agent) nicht jedes Mal alle Pakete erneut aus dem Netz geladen werden.
- **`.dockerignore`**: verhindert, dass lokale `bin/`, `obj/`, `.git/` etc. in den
  Build-Context gelangen. Sonst bläht das den Context auf und es können stale
  lokale Build-Artefakte in den Publish-Schritt einfließen.
- **Non-root User** (`USER $APP_UID`): begrenzt den Schaden im Fall einer
  Container-Escape/RCE-Schwachstelle.
- **`DOTNET_EnableDiagnostics=0`**: deaktiviert Diagnose-Pipes (Debugger-Attach,
  Profiling), die in Produktion nur Angriffsfläche und Overhead bringen.
- **Port 8080 statt 80**: liegt über 1024, damit der non-root User ihn binden
  darf, ohne zusätzliche Capabilities zu benötigen.
- **Exec-Form beim `ENTRYPOINT`**: das Binary läuft als PID 1 und bekommt Signale
  (z.B. `SIGTERM` bei `kubernetes stop`) direkt, ohne Shell-Zwischenschicht. Dadurch
  reagiert der Container sauber auf Graceful Shutdown.
- **OCI-Labels** (`org.opencontainers.image.*`): machen im Image nachvollziehbar,
  aus welchem Repo/Commit es gebaut wurde, wichtig für Traceability in Registry
  und CI/CD-Pipeline. `REVISION` wird beim Build gesetzt (siehe `docker build`
  oben unter "Docker run").

## Konfiguration und Logging

JSON-Konsolen-Logging außerhalb von Development, Kestrel-Limits, `ProblemDetails` und die
Health-Checks beschreibt [dotnetrest/dotnetrest.md](dotnetrest/dotnetrest.md).

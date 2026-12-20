# Docker-Image

Das Dockerfile liegt in `dotnetrest/`, der Build-Kontext ist dieser Ordner.

## Stages

| Stage | Base Image | Zweck |
| --- | --- | --- |
| `build` | `mcr.microsoft.com/dotnet/sdk:10.0-aot` | bringt Clang für AOT mit |
| `runtime` | `mcr.microsoft.com/dotnet/runtime-deps:10.0` | nur OS-Bibliotheken, keine .NET-Runtime |

## Build-Stage

- Erst die `.csproj` kopieren und `restore` ausführen, danach den Sourcecode. Solange sich die
  Abhängigkeiten nicht ändern, bleibt der Restore-Layer im Cache.
- `--mount=type=cache,target=/root/.nuget/packages` hält den NuGet-Cache auch bei einem Cache-Miss.
- `restore -r` und `publish -r` nutzen denselben RID (`linux-x64`) wie die csproj.
- Tests laufen nicht im Image-Build, sondern in der CI.

## Runtime-Stage

| Einstellung | Grund |
| --- | --- |
| `USER $APP_UID` (1654) | kein Root, der User ist seit .NET 8 im Image |
| `ASPNETCORE_HTTP_PORTS=8080` | Port über 1024, ohne Capabilities bindbar |
| `DOTNET_EnableDiagnostics=0` | kein Debugger-Attach, Profiling oder EventPipe |
| `ENTRYPOINT ["./dotnetrest"]` | Exec-Form, das Binary ist PID 1 und bekommt `SIGTERM` direkt |
| keine `RUN`-Befehle | kein Shell-Skript, keine Zusatzschicht |

## OCI-Labels

`title`, `description`, `version`, `vendor`, `source`, `revision`, `licenses` und `base.name`. `version`
entspricht `<Version>` der csproj, `licenses` der `LICENSE` (Apache-2.0), `base.name` dem `FROM` der
Runtime-Stage. `revision` kommt per Build-Argument.

## .dockerignore

Schließt `bin/`, `obj/`, `.git/`, IDE-Ordner, `*.md`, `*.http`, `Dockerfile` und `.dockerignore` aus. Sonst
landen lokale Build-Artefakte im Kontext und über `COPY . .` im Publish.

## Bauen und lokal testen

```bash
docker build --build-arg REVISION=$(git rev-parse HEAD) -t dotnetrest ./dotnetrest
docker run --rm -d --name dotnetrest-test --read-only -p 18080:8080 dotnetrest
curl http://localhost:18080/health/ready
curl http://localhost:18080/todos
docker logs dotnetrest-test
docker stop dotnetrest-test
```

`--read-only` entspricht `readOnlyRootFilesystem` im Cluster und deckt Schreibzugriffe vor dem Deployment
auf.

## Chiseled-Variante

`runtime-deps:10.0-noble-chiseled` hat keine Shell und keinen Paketmanager und ist deutlich kleiner
(Referenzmessung 36 MB statt 196 MB). Es enthält kein `tzdata`, für Zeitzonen gibt es
`10.0-noble-chiseled-extra`. Debuggen geht dann nur mit `kubectl debug` und einem ephemeren Container. Das
Label `base.name` muss zum gewählten Image passen.

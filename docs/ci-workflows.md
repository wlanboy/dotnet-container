# CI und Workflows

Zwei GitHub-Workflows unter `.github/workflows/`.

## dotnet.yml: Build und Test

| Eigenschaft | Wert |
| --- | --- |
| Trigger | Push und Pull Request auf `main` |
| SDK | `actions/setup-dotnet` mit `10.0.x` |
| Schritte | `restore`, `build --no-restore -c Release`, `test --solution --no-build -c Release` |

Alle Schritte laufen auf `dotnetrest.slnx`. Hier laufen auch die Tests, nie im Image-Build.

## dockerpublish.yml: Image bauen und pushen

| Eigenschaft | Wert |
| --- | --- |
| Trigger | Tags `v*` und `workflow_dispatch` |
| Login | `docker/login-action` mit den Secrets `DOCKER_USERNAME` und `DOCKER_PASSWORD` |
| Tags | Git-Tag ohne `v` (bei manuellem Lauf `manual-<sha7>`) und `latest` |
| Build-Argument | `REVISION=${{ github.sha }}` für das OCI-Label |
| Ziel | `wlanboy/dotnet-container` |

Release-Ablauf: `<Version>` in der csproj anheben, Tag `v<Version>` setzen und pushen.

## Regeln

- `permissions: contents: read` auf Workflow-Ebene.
- Actions per Commit-SHA gepinnt, die Version steht als Kommentar dahinter.
- `persist-credentials: false` beim Checkout.
- Werte aus `steps.*.outputs` gehen über `env` in die Shell, nicht direkt ins Skript.

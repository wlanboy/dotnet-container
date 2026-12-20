# Kubernetes und Helm

Das Chart liegt in `dotnetrest-chart/`. Die vollständige Beschreibung mit allen Values, Installation und
Prüfbefehlen steht in [dotnetrest-chart.md](../dotnetrest-chart/dotnetrest-chart.md). Diese Seite fasst die
Entscheidungen zusammen.

## Ingress

`ingress.controller` schaltet zwischen `istio` (Standard), `traefik` und `none` um. Die Beispiel-Values
liegen in `values-istio.yaml` und `values-traefik.yaml`. Bei Istio erzwingt eine `PeerAuthentication`
STRICT-mTLS im Namespace.

## Pod-Härtung

- UID und GID 1654 (Benutzer `app` aus dem Image), `readOnlyRootFilesystem`, keine Capabilities,
  `seccompProfile: RuntimeDefault`, kein ServiceAccount-Token.
- Die App schreibt nicht ins Dateisystem, deshalb gibt es kein `emptyDir` für `/tmp`.

## Verfügbarkeit

- `replicaCount: 2`, daher rendert das Chart PodDisruptionBudget (`minAvailable: 1`) und Spread über Nodes.
- Graceful Shutdown: `preStop` 10 s plus `appSeconds` 30 s plus Puffer 5 s ergibt
  `terminationGracePeriodSeconds: 45`. `appSeconds` muss zu `ShutdownTimeout` in `Program.cs` passen.

## Ressourcen

Requests `50m`/`32Mi`, Limits `1` CPU und `96Mi`. Grundlage ist eine Messung in kind, rund 11.600 req/s,
`memory.peak` 24 MiB pro App-Container. GC-Variablen setzt das Chart bewusst nicht.

## Konfiguration

Der Value `appsettings` wird als `toPrettyJson` in die ConfigMap `dotnetrest-config` gerendert und nach
`/app/config` gemountet (siehe [konfiguration.md](konfiguration.md)). Mit `--set appsettings=null` entfällt
die ConfigMap.

## Image-Tag

Standard ist `latest` mit `pullPolicy: Always`. Für feste Versionen:

```bash
helm upgrade --install dotnetrest ./dotnetrest-chart -n dotnetrest \
  --set image.tag=1.0.0 --set image.pullPolicy=IfNotPresent
```

## Prüfen

```bash
helm lint dotnetrest-chart -f dotnetrest-chart/values-istio.yaml
helm template t dotnetrest-chart --set ingress.controller=none
```

# Helm-Chart: dotnetrest

Helm-Chart für das Deployment von `dotnetrest` in Kubernetes. Ingress wahlweise über Istio (Standard),
Traefik oder gar nicht, gesteuert über `ingress.controller`.

| Eigenschaft | Wert |
|---|---|
| Chart-Name | `dotnetrest` |
| Chart-Version | 0.1.0 |
| App-Version | `1.0.0` (= `<Version>` in `dotnetrest/dotnetrest.csproj`) |

## Komponenten

| Template | Wann gerendert |
|---|---|
| `deployment.yaml` | immer |
| `service.yaml` | immer, ClusterIP auf Port 8080, Portname `http` |
| `configmap.yaml` | wenn `appsettings` nicht leer ist |
| `pdb.yaml` | bei `replicaCount > 1`, `minAvailable: 1` |
| `gateway.yaml`, `virtualservice.yaml`, `peerauthentication.yaml` | `ingress.controller: istio` |
| `traefik-ingressroute.yaml` | `ingress.controller: traefik` |
| `certificate.yaml` | `certManager.enabled: true` und ein Ingress-Controller ist gewählt |

Die Ingress-Templates prüfen zusätzlich mit `.Capabilities.APIVersions.Has`, ob die CRDs im Cluster
vorhanden sind. Fehlen sie, entfällt die Ressource, statt die Installation abzubrechen.

## Wichtige Values

| Key | Bedeutung | Default |
|---|---|---|
| `image.repository` / `image.tag` / `image.pullPolicy` | Image, ein leerer Tag nimmt `appVersion` | `wlanboy/dotnet-container`, `latest`, `Always` |
| `replicaCount` | Replicas, ab 2 mit PDB und Spread über Nodes | `2` |
| `appsettings` | Overlay als YAML-Objekt, landet als `appsettings.Production.json` in `/app/config` | Log-Level `Warning`, 500 Verbindungen |
| `shutdown.preStopSeconds` / `appSeconds` / `bufferSeconds` | ergeben zusammen `terminationGracePeriodSeconds` | `10` / `30` / `5` → 45 s |
| `resources` | Requests und Limits | `50m`/`32Mi` → `1`/`96Mi` |
| `probes.liveness` / `probes.readiness` | Pfad und Timing der Probes | `/health/live` alle 10 s, `/health/ready` alle 5 s, je 2 s Timeout |
| `ingress.controller` | `istio`, `traefik` oder `none` | `istio` |
| `ingress.hosts` | externe Hostnamen | `dotnetrest.tp.lan`, `dotnetrest.gmk.lan`, `dotnetrest.localhost` |
| `certManager.*` | cert-manager-`Certificate` für das TLS-Secret des Istio-Gateways | an, `ClusterIssuer local-ca-issuer` |

### Image-Tag

Das Chart zieht `latest`, also den jüngsten Build aus `dockerpublish.yml`. Deshalb steht `pullPolicy` auf
`Always`. Mit `IfNotPresent` würde ein Node, der `latest` schon einmal geladen hat, beim nächsten Rollout
das alte Image starten. `helm upgrade` allein startet die Pods bei einem neuen Image nicht neu, weil sich
das Manifest nicht ändert. Ein neues `latest` rollt erst `kubectl rollout restart deployment/dotnetrest -n
dotnetrest` aus. Eine feste Version setzt `--set image.tag=1.0.0 --set image.pullPolicy=IfNotPresent`.

### Konfiguration

Das Template rendert `appsettings` mit `toPrettyJson` in die ConfigMap `dotnetrest-config`. `Program.cs`
liest die Datei nur beim Start (`reloadOnChange: false`). Die Annotation `checksum/config` am Pod ändert
sich mit jeder Änderung an `appsettings`, `helm upgrade` rollt die Pods dann neu aus. Mit
`--set appsettings=null` entfällt die ConfigMap, es gilt die `appsettings.json` aus dem Image.

### Graceful Shutdown

`preStop` wartet `shutdown.preStopSeconds`, bis Service und Ingress den Pod aus dem Routing genommen haben.
Danach bekommt die App SIGTERM und hat `HostOptions.ShutdownTimeout` (30 s in `Program.cs`) für offene
Requests. Ändert sich der Wert in `Program.cs`, muss `shutdown.appSeconds` mitziehen. Der Hook nutzt die
`sleep`-Aktion von Kubernetes (ab 1.30) und braucht keine Shell im Image.

### Ressourcen und Security-Context

Gemessen in kind (Kubernetes 1.37, 2 Replicas mit Istio-Sidecar, fortio mit 50 Verbindungen für 60 s über
den Service): rund 11.600 req/s, alle Antworten 200, `memory.peak` 24 MiB pro App-Container, keine
OOM-Events. Die Werte gelten nur für den App-Container, der `istio-proxy` hat eigene Requests und Limits.
GC-Variablen setzt das Chart nicht. Ohne Angabe nutzt .NET die Workstation-GC und begrenzt den Heap im
Container auf 75 % des Memory-Limits.

Der Pod läuft als UID/GID 1654 (`app` aus dem Image) mit `readOnlyRootFilesystem`, ohne Capabilities, mit
`seccompProfile: RuntimeDefault` und ohne ServiceAccount-Token. Die App schreibt nicht ins Dateisystem,
deshalb gibt es kein `emptyDir` für `/tmp`.

## Installation

Die Istio-Variante setzt ein im Cluster installiertes Istio voraus (`istioctl version`). Der Namespace
braucht das Label für die Sidecar-Injection.

```bash
kubectl create namespace dotnetrest
kubectl label namespace dotnetrest istio-injection=enabled --overwrite
helm upgrade --install dotnetrest ./dotnetrest-chart -n dotnetrest -f dotnetrest-chart/values-istio.yaml
```

Mit Traefik:

```bash
helm upgrade --install dotnetrest ./dotnetrest-chart -n dotnetrest --create-namespace \
  -f dotnetrest-chart/values-traefik.yaml
```

Lokal mit kind und selbst gebautem Image:

```bash
docker build --build-arg REVISION=$(git rev-parse HEAD) -t dotnetrest:dev ./dotnetrest
kind load docker-image dotnetrest:dev
helm upgrade --install dotnetrest ./dotnetrest-chart -n dotnetrest-test --create-namespace \
  --set image.repository=dotnetrest --set image.tag=dev --set image.pullPolicy=Never \
  --set ingress.controller=none
```

Deinstallieren:

```bash
helm uninstall dotnetrest -n dotnetrest
```

## Prüfen

Nach der Installation sollte jeder Pod `2/2` Container zeigen (`dotnetrest` und `istio-proxy`). Zeigt er
`1/1`, fehlte beim Start das Namespace-Label, `kubectl rollout restart deployment/dotnetrest -n dotnetrest`
holt den Sidecar nach.

```bash
kubectl get pods -n dotnetrest
istioctl analyze -n dotnetrest
istioctl x describe pod -n dotnetrest <pod-name>   # erwartet: mTLS is currently STRICT

kubectl run curl-test --rm -it --restart=Never -n dotnetrest --image=curlimages/curl -- \
  curl -sf http://dotnetrest:8080/health/ready

kubectl exec -n dotnetrest <pod-name> -c dotnetrest -- \
  cat /sys/fs/cgroup/memory.current /sys/fs/cgroup/memory.peak
```

Chart rendern und linten. `helm template` kennt ohne Cluster keine CRDs, die `--api-versions` schalten die
Ingress-Templates frei:

```bash
API="--api-versions networking.istio.io/v1beta1 --api-versions security.istio.io/v1 \
  --api-versions traefik.io/v1alpha1 --api-versions cert-manager.io/v1"
helm lint dotnetrest-chart -f dotnetrest-chart/values-istio.yaml
helm lint dotnetrest-chart -f dotnetrest-chart/values-traefik.yaml
helm template t dotnetrest-chart $API -f dotnetrest-chart/values-istio.yaml
helm template t dotnetrest-chart $API -f dotnetrest-chart/values-traefik.yaml
helm template t dotnetrest-chart $API --set ingress.controller=none
helm template t dotnetrest-chart $API --set replicaCount=1   # ohne PDB und Spread
```

# Konfiguration

## Quellen

Von niedriger zu hoher Priorität:

1. `appsettings.json` aus dem Image, dazu `appsettings.<Environment>.json` falls vorhanden.
2. `/app/config/appsettings.Production.json`, optionales Overlay.
3. Environment-Variablen.
4. Kommandozeilen-Argumente.

`Program.cs` hängt Environment und Argumente nach dem Overlay erneut an, damit sie vor allen JSON-Dateien
Vorrang behalten.

## Overlay ohne Reload

Das Overlay lädt mit `reloadOnChange: false`. Kubernetes aktualisiert ConfigMaps durch Tausch eines
Symlinks, den der FileSystemWatcher meist nicht sieht. Kestrel liest seine Limits ohnehin nur beim Start.
Nach einer Änderung muss der Pod neu starten. Das Chart erledigt das über die Pod-Annotation
`checksum/config`, sonst hilft `kubectl rollout restart`.

## Werte in appsettings.json

| Schlüssel | Wert |
| --- | --- |
| `Logging:LogLevel:Default` | `Information` |
| `Logging:LogLevel:Microsoft.AspNetCore` | `Warning` |
| `AllowedHosts` | `*` |
| `Kestrel:Limits:MaxRequestBodySize` | `1048576` (1 MiB) |
| `Kestrel:Limits:MaxConcurrentConnections` | `100` |

Die Kestrel-Limits greifen in der App, bevor ein Proxy davor eingreift. Das Chart überschreibt
`MaxConcurrentConnections` mit 500 und das Default-Log-Level mit `Warning`.

## Port

Das Dockerfile setzt `ASPNETCORE_HTTP_PORTS=8080`. Lokal gilt `applicationUrl` aus `launchSettings.json`
(Port 5230).

## Overlay lokal testen

```bash
docker run --rm -p 8080:8080 \
  -v "$(pwd)/appsettings.Production.json:/app/config/appsettings.Production.json:ro" \
  dotnetrest
```

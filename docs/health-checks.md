# Health-Checks und Fehlerbehandlung

## Endpunkte

| Pfad | Zweck | Check-Tag |
| --- | --- | --- |
| `/health/live` | Liveness: der Prozess läuft | `live` |
| `/health/ready` | Readiness: der Prozess nimmt Traffic an | `ready` |

`AddHealthChecks()` registriert zwei Checks mit den Tags `live` und `ready`. `MapHealthChecks` filtert per
Tag, jeder Pfad führt nur seinen eigenen Check aus. Beide liefern `200` mit dem Text `Healthy`.

## Abhängigkeiten

Die App hat keine externen Abhängigkeiten, deshalb prüft kein Check etwas Reales. Liveness bleibt auch
später ohne Abhängigkeiten. Eine Datenbank oder ein Broker bekommt einen eigenen Check mit dem Tag `ready`:

```csharp
builder.Services.AddHealthChecks()
    .AddCheck<DbCheck>("db", tags: ["ready"]);
```

## Probes in Kubernetes

Das Chart nutzt `/health/ready` als Readiness-Probe (alle 5 s) und `/health/live` als Liveness-Probe
(alle 10 s), beide auf Port 8080 mit 2 s Timeout. Eine `startupProbe` gibt es nicht, AOT startet in
Millisekunden.

## Fehlerbehandlung

`AddProblemDetails()` zusammen mit `UseExceptionHandler()` liefert bei unbehandelten Exceptions Status 500
mit einem `ProblemDetails`-Body nach RFC 7807 statt einer leeren Antwort.

## Graceful Shutdown

`HostOptions.ShutdownTimeout` steht auf 30 Sekunden. Nach `SIGTERM` haben laufende Requests so lange Zeit.
Der Wert muss zu `shutdown.appSeconds` im Chart passen.

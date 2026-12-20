# Logging

## Formate

- In `Development` bleibt der `simple`-Formatter aktiv.
- In allen anderen Environments schaltet `builder.Logging.AddJsonConsole()` auf JSON um. Log-Aggregatoren
  lesen die Zeilen dann ohne eigenes Parsing.

## Stolperstein mit dem Slim-Builder

`CreateSlimBuilder` ruft intern `AddSimpleConsole()` auf und setzt den Formatter fest auf `simple`.
`Logging:Console:FormatterName` in den appsettings bleibt deshalb wirkungslos. Erst der spätere Aufruf von
`AddJsonConsole()` in `Program.cs` überschreibt den Formatter.

## Log-Levels

Die Levels aus `Logging:LogLevel` wirken normal. Im Image gilt `Information` (für `Microsoft.AspNetCore` gilt `Warning`), das
Chart setzt per Overlay `Warning`. Einzelne Kategorien lassen sich per Environment-Variable ändern:

```bash
docker run --rm -p 8080:8080 -e Logging__LogLevel__Default=Debug dotnetrest
```

## Prüfen

```bash
docker logs <container>
```

Die Ausgabe muss in Production JSON-Zeilen enthalten und darf keine Schreibfehler zeigen, wenn der
Container mit `--read-only` läuft.

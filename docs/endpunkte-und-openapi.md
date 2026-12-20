# Endpunkte und OpenAPI

## Endpunkte

| Methode | Pfad | Antwort |
| --- | --- | --- |
| GET | `/todos` | `200` mit allen Todos |
| GET | `/todos/{id}` | `200` mit dem Todo oder `404` |
| GET | `/health/live` | `200` |
| GET | `/health/ready` | `200` |
| GET | `/openapi/v1.json` | OpenAPI-Dokument, nur in Development |

Schreibende Endpunkte gibt es nicht. `TodoService` hält fünf Beispiel-Todos im Speicher.

## Aufbau

Die Endpunkte liegen nicht in `Program.cs`, sondern in `TodoEndpoints.cs`. `MapTodoEndpoints` legt mit
`MapGroup("/todos")` die Gruppe an, jeder Endpunkt hat ein `WithName` (`GetTodos`, `GetTodoById`). Der Handler
für `/todos/{id}` gibt `Results<Ok<Todo>, NotFound>` zurück, damit OpenAPI beide Statuscodes kennt.

Eine neue Ressource bekommt eine eigene `Map<Ressource>Endpoints`-Datei, einen Service und einen Record. Die
Typen gehören in den `AppJsonSerializerContext` (siehe [native-aot.md](native-aot.md)).

## JSON-Format

camelCase und ISO-Datum:

```json
{ "id": 3, "title": "Do the laundry", "dueBy": "2026-01-16", "isComplete": false }
```

Ohne Fälligkeitsdatum steht `"dueBy": null`.

## OpenAPI

`AddOpenApi()` ist immer registriert, `MapOpenApi()` nur bei `ASPNETCORE_ENVIRONMENT=Development`. Das Image
läuft als `Production`, dort liefert `/openapi/v1.json` 404. So gibt es ein Binary für alle Umgebungen. Der
Preis ist etwas Binary-Größe.

```bash
dotnet run --project dotnetrest
curl http://localhost:5230/openapi/v1.json
```

Im Container nur zum Debuggen:

```bash
docker run --rm -p 8080:8080 -e ASPNETCORE_ENVIRONMENT=Development dotnetrest
```

Beispiel-Requests stehen in `dotnetrest/dotnetrest.http`.

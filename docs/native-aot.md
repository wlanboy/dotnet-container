# Native AOT

`PublishAot=true` kompiliert die App zu nativem Maschinencode. Das Image braucht keine .NET-Runtime, nur
OS-Bibliotheken (`runtime-deps`).

## Vorteile

- Kaltstart in Millisekunden statt Sekunden.
- Kleineres Image, weniger Angriffsfläche (kein JIT).
- Weniger Speicher: gemessen 11 bis 18 MiB RSS unter Last.

## Einschränkungen

Zur Laufzeit gibt es keine Reflection. Daraus folgt:

- `WebApplication.CreateSlimBuilder(args)` statt `CreateBuilder`.
- JSON nur über den Source-Generator. Jeder Typ, den ein Endpunkt annimmt oder zurückgibt, steht in
  `AppJsonSerializerContext` als `[JsonSerializable(typeof(...))]`. Der Context hängt in
  `ConfigureHttpJsonOptions` an erster Stelle der `TypeInfoResolverChain`.
- OpenAPI bringt der Slim-Builder nicht mit, deshalb die Paketreferenz `Microsoft.AspNetCore.OpenApi`.

## Warnungen

Trim- und AOT-Warnungen (`IL2xxx`, `IL3xxx`) zeigen Code, der im Binary zur Laufzeit fehlschlägt. Sie werden
behoben, nicht unterdrückt. `TreatWarningsAsErrors` macht sie zu Fehlern, schon bei `dotnet build`.

## Neuen Typ ergänzen

```csharp
[JsonSerializable(typeof(Todo[]))]
[JsonSerializable(typeof(NeuerTyp))]
internal partial class AppJsonSerializerContext : JsonSerializerContext;
```

Ohne Eintrag liefert der Endpunkt zur Laufzeit einen Fehler, obwohl der Build durchläuft.

// Liefert die eingebettete llms.txt (EmbeddedResource in dotnetrest.csproj) unter GET /llms.txt aus.
// Ressourcen per GetManifestResourceStream sind AOT-tauglich, es braucht kein Reflection.
internal static class LlmsTxtEndpoints
{
    private const string ResourceName = "llms.txt";

    public static void MapLlmsTxtEndpoints(this WebApplication app)
    {
        // Einmal beim Start lesen: die Datei ist Teil des Binaries und ändert sich zur Laufzeit nicht
        var content = ReadResource();

        app.MapGet("/llms.txt", () => TypedResults.Text(content, "text/plain; charset=utf-8"))
            .WithName("GetLlmsTxt");
    }

    private static string ReadResource()
    {
        using var stream = typeof(LlmsTxtEndpoints).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Eingebettete Ressource '{ResourceName}' fehlt.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

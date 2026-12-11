namespace DocLedger.Infrastructure.Extraction;

public class OllamaOptions
{
    public const string Section = "Ollama";

    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "qwen2.5:7b";
    public int ContextTokens { get; set; } = 8192;
    public int ChunkChars { get; set; } = 12_000;
    public int TimeoutSeconds { get; set; } = 300;

    /// <summary>Documents are private: refuse any setup that would send their text off this machine.</summary>
    public void EnsureLocal()
    {
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri) || !uri.IsLoopback)
            throw new InvalidOperationException("Ollama:BaseUrl must point to this machine (localhost).");

        if (Model.EndsWith("cloud", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ollama cloud models send text off this machine. Use a local model.");
    }
}

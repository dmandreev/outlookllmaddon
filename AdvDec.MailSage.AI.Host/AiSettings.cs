using System.Collections.Generic;

namespace AdvDec.MailSage.AI.Host;

public class AiSettings
{
    public string DefaultModel { get; set; } = "stub-llama";

    public List<ModelEntry> Models { get; set; } = new();
}

public class ModelEntry
{
    public string Id { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string? Path { get; set; }

    public int ContextSize { get; set; } = 4096;

    public string? ModelId { get; set; }

    public string? ApiKey { get; set; }
}

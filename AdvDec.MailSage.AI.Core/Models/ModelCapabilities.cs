namespace AdvDec.MailSage.AI.Core.Models;

public class ModelCapabilities
{
    public int MaxContextLength { get; set; }
    public bool SupportsSystemPrompt { get; set; } = true;
    public bool SupportsJsonMode { get; set; }
}

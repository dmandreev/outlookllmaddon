namespace AdvDec.MailSage.Contracts.Dto;

public class AnalysisChunk
{
    public string Text { get; set; } = string.Empty;

    public bool IsComplete { get; set; }

    public int? TokensUsed { get; set; }

    public string? ErrorMessage { get; set; }
}

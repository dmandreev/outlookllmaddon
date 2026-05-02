using System;

namespace AdvDec.MailSage.Contracts.Dto;

public class AnalysisResult
{
    public bool Success { get; set; }
    public string OutputText { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public int TokensUsed { get; set; }
    public TimeSpan Duration { get; set; }
}

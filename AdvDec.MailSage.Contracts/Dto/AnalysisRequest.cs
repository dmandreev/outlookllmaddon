using AdvDec.MailSage.Contracts.Enums;

namespace AdvDec.MailSage.Contracts.Dto;

public class AnalysisRequest
{
    public EmailMessageDto Email { get; set; } = new();
    public AnalysisType Type { get; set; }
    public string? PreferredModel { get; set; }
}

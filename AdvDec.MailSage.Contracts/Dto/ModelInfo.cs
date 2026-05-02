namespace AdvDec.MailSage.Contracts.Dto;

public class ModelInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public bool IsLocal { get; set; }
    public bool IsAvailable { get; set; }
}

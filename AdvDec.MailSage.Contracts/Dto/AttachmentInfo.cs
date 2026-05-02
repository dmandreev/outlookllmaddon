namespace AdvDec.MailSage.Contracts.Dto;

public class AttachmentInfo
{
    public string FileName { get; set; } = string.Empty;
    public long Size { get; set; }
    public string ContentType { get; set; } = string.Empty;
}

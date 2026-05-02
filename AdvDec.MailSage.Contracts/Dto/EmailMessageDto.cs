using System;
using System.Collections.Generic;

namespace AdvDec.MailSage.Contracts.Dto;

public class EmailMessageDto
{
    public string EntryId { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string PlainTextBody { get; set; } = string.Empty;
    public string HtmlBody { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = string.Empty;
    public List<string> RecipientsTo { get; set; } = new();
    public List<string> RecipientsCc { get; set; } = new();
    public DateTime ReceivedTime { get; set; }
    public List<AttachmentInfo> Attachments { get; set; } = new();
}

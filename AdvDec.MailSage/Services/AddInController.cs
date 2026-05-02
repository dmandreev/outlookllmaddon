using System;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Enums;
using AdvDec.MailSage.Contracts.Ipc;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage.Services;

public class AddInController : IDisposable
{
    private readonly OutlookService _outlookService;
    private readonly AccountMonitor _accountMonitor;
    private readonly IAiEngine _aiEngine;

    public AddInController(OutlookService outlookService, AccountMonitor accountMonitor, IAiEngine aiEngine)
    {
        _outlookService = outlookService ?? throw new ArgumentNullException(nameof(outlookService));
        _accountMonitor = accountMonitor ?? throw new ArgumentNullException(nameof(accountMonitor));
        _aiEngine = aiEngine ?? throw new ArgumentNullException(nameof(aiEngine));

        _accountMonitor.NewMailReceived += OnNewMailReceived;
        AddInLogger.Info("AddInController created.");
    }

    public void SelectAccount(string smtpAddress)
    {
        AddInLogger.Info($"AddInController.SelectAccount: {smtpAddress}");
        _accountMonitor.SetAccount(smtpAddress);
    }

    public async Task<AnalysisResult> AnalyzeSelectedEmailAsync(MailItem mailItem)
    {
        AddInLogger.Info($"AddInController.AnalyzeSelectedEmailAsync: subject='{mailItem.Subject}'");
        try
        {
            var dto = ExtractEmailDto(mailItem);
            var request = new AnalysisRequest
            {
                Email = dto,
                Type = AnalysisType.Summary
            };

            var result = await _aiEngine.AnalyzeAsync(request, System.Threading.CancellationToken.None).ConfigureAwait(false);
            AddInLogger.Info("AddInController.AnalyzeSelectedEmailAsync: analysis completed.");
            return result;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("AddInController.AnalyzeSelectedEmailAsync: analysis failed.", ex);
            throw;
        }
    }

    private void OnNewMailReceived(object sender, MailItem mailItem)
    {
        AddInLogger.Info($"AddInController.OnNewMailReceived: subject='{mailItem.Subject}'");
    }

    private static EmailMessageDto ExtractEmailDto(MailItem mailItem)
    {
        var dto = new EmailMessageDto
        {
            EntryId = mailItem.EntryID,
            Subject = mailItem.Subject,
            PlainTextBody = mailItem.Body,
            HtmlBody = mailItem.HTMLBody,
            SenderName = mailItem.SenderName,
            ReceivedTime = mailItem.ReceivedTime
        };

        if (mailItem.SenderEmailAddress != null)
            dto.SenderEmail = mailItem.SenderEmailAddress;

        foreach (Recipient recipient in mailItem.Recipients)
        {
            if (recipient.Type == (int)OlMailRecipientType.olTo)
                dto.RecipientsTo.Add(recipient.Address);
        }

        foreach (Attachment attachment in mailItem.Attachments)
        {
            dto.Attachments.Add(new AttachmentInfo
            {
                FileName = attachment.FileName,
                Size = 0, // Size property is not directly available on Attachment
                ContentType = attachment.Type.ToString()
            });
        }

        return dto;
    }

    public void Dispose()
    {
        AddInLogger.Info("AddInController.Dispose");
        _accountMonitor.NewMailReceived -= OnNewMailReceived;
        _accountMonitor.Dispose();
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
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
    private string _selectedModelId;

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

    public void SelectModel(string modelId)
    {
        _selectedModelId = modelId;
        AddInLogger.Info($"AddInController.SelectModel: {modelId}");
    }

    public string SelectedModel => _selectedModelId;

    public async Task<IReadOnlyList<ModelInfo>> GetAvailableModelsAsync()
    {
        AddInLogger.Info("AddInController.GetAvailableModelsAsync: fetching from AI engine...");
        try
        {
            var models = await _aiEngine.GetAvailableModelsAsync(CancellationToken.None).ConfigureAwait(false);
            AddInLogger.Info($"AddInController.GetAvailableModelsAsync: received {models.Count} models.");
            foreach (var model in models)
            {
                AddInLogger.Info($"  Model: {model.Id} ({model.Name}, Provider={model.Provider}, Available={model.IsAvailable})");
            }
            return models;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("AddInController.GetAvailableModelsAsync: failed.", ex);
            throw;
        }
    }

    public async Task<AnalysisResult> AnalyzeSelectedEmailAsync()
    {
        var mailItem = _outlookService.GetSelectedMailItem();
        if (mailItem == null)
        {
            AddInLogger.Warn("AddInController.AnalyzeSelectedEmailAsync: no mail item selected.");
            return new AnalysisResult { Success = false, ErrorMessage = "No email selected." };
        }

        return await AnalyzeSelectedEmailAsync(mailItem).ConfigureAwait(false);
    }

    public async Task<AnalysisResult> AnalyzeSelectedEmailAsync(MailItem mailItem)
    {
        AddInLogger.Info($"AddInController.AnalyzeSelectedEmailAsync: subject='{mailItem.Subject}', model='{_selectedModelId ?? "default"}'");
        try
        {
            var sb = new StringBuilder();
            await foreach (var chunk in AnalyzeSelectedEmailStreamingAsync(mailItem, CancellationToken.None).ConfigureAwait(false))
            {
                if (chunk.IsComplete)
                {
                    if (!string.IsNullOrEmpty(chunk.ErrorMessage))
                    {
                        return new AnalysisResult { Success = false, ErrorMessage = chunk.ErrorMessage };
                    }
                    break;
                }

                sb.Append(chunk.Text);
            }

            var result = new AnalysisResult
            {
                Success = true,
                OutputText = sb.ToString()
            };

            AddInLogger.Info($"AddInController.AnalyzeSelectedEmailAsync: analysis completed. OutputLength={result.OutputText.Length}");
            return result;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("AddInController.AnalyzeSelectedEmailAsync: analysis failed.", ex);
            throw;
        }
    }

    public async IAsyncEnumerable<AnalysisChunk> AnalyzeSelectedEmailStreamingAsync(
        MailItem mailItem,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var dto = ExtractEmailDto(mailItem);
        var request = new AnalysisRequest
        {
            Email = dto,
            Type = AnalysisType.Summary,
            PreferredModel = _selectedModelId
        };

        await foreach (var chunk in _aiEngine.AnalyzeStreamingAsync(request, cancellationToken).ConfigureAwait(false))
        {
            yield return chunk;
        }
    }

    public async Task ReplyWithAiAsync()
    {
        var mailItem = _outlookService.GetSelectedMailItem();
        if (mailItem == null)
        {
            AddInLogger.Warn("AddInController.ReplyWithAiAsync: no mail item selected.");
            throw new InvalidOperationException("No email selected.");
        }

        MailItem reply = null;
        using var cts = new CancellationTokenSource();
        UserKeyboardMonitor monitor = null;

        try
        {
            reply = ReplyComposerService.CreateReply(mailItem);

            // Install global keyboard hook immediately so the user can cancel
            // the AI request as well as the typing animation.
            monitor = UserKeyboardMonitor.Start(cts);

            var dto = ExtractEmailDto(mailItem);
            var request = new AnalysisRequest
            {
                Email = dto,
                Type = AnalysisType.ReplyDraft,
                PreferredModel = _selectedModelId
            };

            var sb = new StringBuilder();
            await foreach (var chunk in _aiEngine.AnalyzeStreamingAsync(request, cts.Token).ConfigureAwait(false))
            {
                if (chunk.IsComplete)
                {
                    if (!string.IsNullOrEmpty(chunk.ErrorMessage))
                    {
                        AddInLogger.Warn($"AddInController.ReplyWithAiAsync: AI failed - {chunk.ErrorMessage}");
                        throw new InvalidOperationException($"AI reply generation failed: {chunk.ErrorMessage}");
                    }
                    break;
                }

                sb.Append(chunk.Text);
            }

            AddInLogger.Info("AddInController.ReplyWithAiAsync: streaming analysis completed.");

            if (cts.IsCancellationRequested)
            {
                AddInLogger.Info("AddInController.ReplyWithAiAsync: cancelled by user input before typing.");
                return;
            }

            var outputText = sb.ToString();
            if (!string.IsNullOrEmpty(outputText))
            {
                var typer = ReplyTyperFactory.Create();
                await typer.TypeReplyAsync(reply, outputText, cts.Token).ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException)
        {
            AddInLogger.Info("AddInController.ReplyWithAiAsync: operation cancelled by user.");
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("AddInController.ReplyWithAiAsync: failed.", ex);
            throw;
        }
        finally
        {
            monitor?.Dispose();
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
                Size = 0,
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

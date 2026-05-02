using AdvDec.MailSage.AI.Core.Prompts;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Enums;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Prompts;

public class AnalysisPromptBuilderTests
{
    [Fact]
    public void Build_Summary_ContainsSubjectAndInstruction()
    {
        var email = new EmailMessageDto
        {
            Subject = "Test Subject",
            SenderName = "John Doe",
            SenderEmail = "john@example.com",
            PlainTextBody = "Hello world",
            RecipientsTo = new() { "me@example.com" }
        };

        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.Summary);

        Assert.Contains("Test Subject", prompt);
        Assert.Contains("Hello world", prompt);
        Assert.Contains("concise 2-3 sentence summary", prompt);
    }

    [Fact]
    public void Build_ActionItems_ContainsBulletInstruction()
    {
        var email = new EmailMessageDto
        {
            Subject = "Action needed",
            PlainTextBody = "Please review and approve"
        };

        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.ActionItems);

        Assert.Contains("action items", prompt);
        Assert.Contains("bullet points", prompt);
    }

    [Fact]
    public void Build_Sentiment_ContainsSentimentInstruction()
    {
        var email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" };
        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.Sentiment);
        Assert.Contains("sentiment", prompt);
        Assert.Contains("Positive, Neutral, or Negative", prompt);
    }

    [Fact]
    public void Build_ReplyDraft_ContainsReplyDraftInstruction()
    {
        var email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" };
        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.ReplyDraft);
        Assert.Contains("Draft a professional reply", prompt);
    }

    [Fact]
    public void Build_Custom_ContainsCustomInstruction()
    {
        var email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" };
        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.Custom);
        Assert.Contains("custom instructions", prompt);
    }

    [Fact]
    public void Build_WithAttachments_IncludesAttachmentNames()
    {
        var email = new EmailMessageDto
        {
            Subject = "Test",
            PlainTextBody = "Body",
            Attachments = new() { new AttachmentInfo { FileName = "doc.pdf" }, new AttachmentInfo { FileName = "img.png" } }
        };
        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.Summary);
        Assert.Contains("doc.pdf", prompt);
        Assert.Contains("img.png", prompt);
        Assert.Contains("Attachments:", prompt);
    }

    [Fact]
    public void Build_WithRecipients_IncludesRecipients()
    {
        var email = new EmailMessageDto
        {
            Subject = "Test",
            PlainTextBody = "Body",
            RecipientsTo = new() { "alice@example.com", "bob@example.com" }
        };
        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.Summary);
        Assert.Contains("alice@example.com", prompt);
        Assert.Contains("bob@example.com", prompt);
        Assert.Contains("To:", prompt);
    }

    [Fact]
    public void Build_EmptyEmail_HandlesGracefully()
    {
        var email = new EmailMessageDto();
        var prompt = AnalysisPromptBuilder.Build(email, AnalysisType.Summary);
        Assert.NotNull(prompt);
        Assert.Contains("You are an expert email analysis assistant.", prompt);
    }
}

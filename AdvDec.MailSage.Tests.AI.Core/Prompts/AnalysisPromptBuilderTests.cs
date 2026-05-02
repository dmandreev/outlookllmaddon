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
}

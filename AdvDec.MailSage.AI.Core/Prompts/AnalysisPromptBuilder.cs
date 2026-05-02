using System.Linq;
using System.Text;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Enums;

namespace AdvDec.MailSage.AI.Core.Prompts;

public static class AnalysisPromptBuilder
{
    public static string Build(EmailMessageDto email, AnalysisType type)
    {
        var sb = new StringBuilder();
        sb.AppendLine("You are an expert email analysis assistant.");
        sb.AppendLine();

        sb.AppendLine("Email details:");
        sb.AppendLine($"From: {email.SenderName} <{email.SenderEmail}>");
        sb.AppendLine($"Subject: {email.Subject}");
        sb.AppendLine($"Date: {email.ReceivedTime:yyyy-MM-dd HH:mm}");
        if (email.RecipientsTo.Count > 0)
            sb.AppendLine($"To: {string.Join(", ", email.RecipientsTo)}");
        if (email.Attachments.Count > 0)
            sb.AppendLine($"Attachments: {string.Join(", ", email.Attachments.Select(a => a.FileName))}");
        sb.AppendLine();
        sb.AppendLine("Body:");
        sb.AppendLine(email.PlainTextBody);
        sb.AppendLine();

        sb.AppendLine(BuildInstruction(type));

        return sb.ToString();
    }

    private static string BuildInstruction(AnalysisType type) => type switch
    {
        AnalysisType.Summary => "Provide a concise 2-3 sentence summary of this email.",
        AnalysisType.ActionItems => "List all action items mentioned in this email. Use bullet points.",
        AnalysisType.Sentiment => "Analyze the sentiment of this email. Reply with one word: Positive, Neutral, or Negative.",
        AnalysisType.ReplyDraft => "Draft a professional reply to this email. Use Markdown formatting for emphasis: **bold** and *italic*. Keep it concise and context-aware.",
        AnalysisType.Custom => "Analyze this email according to the user's custom instructions.",
        _ => "Analyze this email."
    };
}

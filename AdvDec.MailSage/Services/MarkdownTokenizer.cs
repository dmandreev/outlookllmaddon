using System;
using System.Collections.Generic;
using System.Text;

namespace AdvDec.MailSage.Services;

internal enum MarkdownTokenType
{
    Word,
    Whitespace,
    BoldToggle,
    ItalicToggle
}

internal readonly struct MarkdownToken
{
    public MarkdownTokenType Type { get; }
    public string Value { get; }

    public MarkdownToken(MarkdownTokenType type, string value)
    {
        Type = type;
        Value = value;
    }
}

internal static class MarkdownTokenizer
{
    public static List<MarkdownToken> Tokenize(string text)
    {
        var tokens = new List<MarkdownToken>();
        int i = 0;

        while (i < text.Length)
        {
            if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
            {
                tokens.Add(new MarkdownToken(MarkdownTokenType.BoldToggle, "**"));
                i += 2;
            }
            else if (text[i] == '*')
            {
                tokens.Add(new MarkdownToken(MarkdownTokenType.ItalicToggle, "*"));
                i++;
            }
            else if (char.IsWhiteSpace(text[i]))
            {
                int start = i;
                while (i < text.Length && char.IsWhiteSpace(text[i]))
                    i++;
                tokens.Add(new MarkdownToken(MarkdownTokenType.Whitespace, text.Substring(start, i - start)));
            }
            else
            {
                int start = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '*')
                    i++;
                tokens.Add(new MarkdownToken(MarkdownTokenType.Word, text.Substring(start, i - start)));
            }
        }

        return tokens;
    }

    public static string StripMarkdown(string text)
    {
        var sb = new StringBuilder(text.Length);
        int i = 0;
        while (i < text.Length)
        {
            if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
            {
                i += 2;
            }
            else if (text[i] == '*')
            {
                i++;
            }
            else
            {
                sb.Append(text[i]);
                i++;
            }
        }
        return sb.ToString();
    }
}

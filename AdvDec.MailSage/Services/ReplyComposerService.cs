using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Office.Interop.Outlook;
using Word = Microsoft.Office.Interop.Word;

namespace AdvDec.MailSage.Services;

public static class ReplyComposerService
{
    private enum TokenType
    {
        Word,
        Whitespace,
        BoldToggle,
        ItalicToggle
    }

    private readonly struct Token
    {
        public TokenType Type { get; }
        public string Value { get; }

        public Token(TokenType type, string value)
        {
            Type = type;
            Value = value;
        }
    }

    public static MailItem CreateReply(MailItem original)
    {
        if (original == null)
            throw new ArgumentNullException(nameof(original));

        var reply = original.Reply();
        reply.Display();
        return reply;
    }

    public static async Task TypeReplyAsync(MailItem replyItem, string markdownText)
    {
        if (replyItem == null)
            throw new ArgumentNullException(nameof(replyItem));

        var inspector = replyItem.GetInspector;
        if (inspector == null)
        {
            AddInLogger.Warn("ReplyComposerService: inspector is null.");
            return;
        }

        // Allow Word to initialize inside the inspector.
        await Task.Delay(300).ConfigureAwait(true);

        Word.Document wordDoc;
        try
        {
            wordDoc = inspector.WordEditor as Word.Document;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Warn($"ReplyComposerService: WordEditor access failed: {ex.Message}");
            wordDoc = null;
        }

        if (wordDoc == null)
        {
            // Fallback: strip Markdown and set plain text body.
            AddInLogger.Info("ReplyComposerService: WordEditor unavailable, using plain-text fallback.");
            var plain = StripMarkdown(markdownText);
            replyItem.Body = plain + Environment.NewLine + Environment.NewLine + replyItem.Body;
            return;
        }

        try
        {
            int offset = 0;
            bool isBold = false;
            bool isItalic = false;
            var tokens = Tokenize(markdownText);

            foreach (var token in tokens)
            {
                switch (token.Type)
                {
                    case TokenType.BoldToggle:
                        isBold = !isBold;
                        break;
                    case TokenType.ItalicToggle:
                        isItalic = !isItalic;
                        break;
                    default:
                        var range = wordDoc.Range(offset, offset);
                        range.Text = token.Value;
                        range.Font.Bold = isBold ? 1 : 0;
                        range.Font.Italic = isItalic ? 1 : 0;
                        offset += token.Value.Length;

                        if (token.Type == TokenType.Word)
                        {
                            await Task.Delay(80).ConfigureAwait(true);
                        }
                        break;
                }
            }
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("ReplyComposerService: typing failed.", ex);
            throw;
        }
        finally
        {
            if (inspector != null)
                Marshal.ReleaseComObject(inspector);
        }
    }

    private static List<Token> Tokenize(string text)
    {
        var tokens = new List<Token>();
        int i = 0;

        while (i < text.Length)
        {
            if (i + 1 < text.Length && text[i] == '*' && text[i + 1] == '*')
            {
                tokens.Add(new Token(TokenType.BoldToggle, "**"));
                i += 2;
            }
            else if (text[i] == '*')
            {
                tokens.Add(new Token(TokenType.ItalicToggle, "*"));
                i++;
            }
            else if (char.IsWhiteSpace(text[i]))
            {
                int start = i;
                while (i < text.Length && char.IsWhiteSpace(text[i]))
                    i++;
                tokens.Add(new Token(TokenType.Whitespace, text.Substring(start, i - start)));
            }
            else
            {
                int start = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '*')
                    i++;
                tokens.Add(new Token(TokenType.Word, text.Substring(start, i - start)));
            }
        }

        return tokens;
    }

    private static string StripMarkdown(string text)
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

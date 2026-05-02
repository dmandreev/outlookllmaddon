using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Office.Interop.Outlook;
using Word = Microsoft.Office.Interop.Word;

namespace AdvDec.MailSage.Services;

public class WordEditorReplyTyper : IReplyTyper
{
    public async Task TypeReplyAsync(MailItem replyItem, string markdownText, CancellationToken cancellationToken)
    {
        if (replyItem == null)
            throw new ArgumentNullException(nameof(replyItem));

        var inspector = replyItem.GetInspector;
        if (inspector == null)
        {
            AddInLogger.Warn("WordEditorReplyTyper: inspector is null.");
            return;
        }

        await Task.Delay(300, cancellationToken).ConfigureAwait(true);

        Word.Document wordDoc;
        try
        {
            wordDoc = inspector.WordEditor as Word.Document;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Warn($"WordEditorReplyTyper: WordEditor access failed: {ex.Message}");
            wordDoc = null;
        }

        if (wordDoc == null)
        {
            AddInLogger.Info("WordEditorReplyTyper: WordEditor unavailable, using plain-text fallback.");
            var plain = MarkdownTokenizer.StripMarkdown(markdownText);
            replyItem.Body = plain + Environment.NewLine + Environment.NewLine + replyItem.Body;
            return;
        }

        try
        {
            int offset = 0;
            bool isBold = false;
            bool isItalic = false;
            var tokens = MarkdownTokenizer.Tokenize(markdownText);

            foreach (var token in tokens)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (token.Type)
                {
                    case MarkdownTokenType.BoldToggle:
                        isBold = !isBold;
                        break;
                    case MarkdownTokenType.ItalicToggle:
                        isItalic = !isItalic;
                        break;
                    default:
                        var range = wordDoc.Range(offset, offset);
                        range.Text = token.Value;
                        range.Font.Bold = isBold ? 1 : 0;
                        range.Font.Italic = isItalic ? 1 : 0;
                        offset += token.Value.Length;

                        if (token.Type == MarkdownTokenType.Word)
                        {
                            await Task.Delay(80, cancellationToken).ConfigureAwait(true);
                        }
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            AddInLogger.Info("WordEditorReplyTyper: typing cancelled by user.");
            throw;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("WordEditorReplyTyper: typing failed.", ex);
            throw;
        }
        finally
        {
            if (inspector != null)
                Marshal.ReleaseComObject(inspector);
        }
    }
}

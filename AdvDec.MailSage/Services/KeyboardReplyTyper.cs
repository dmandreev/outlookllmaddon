using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage.Services;

public class KeyboardReplyTyper : IReplyTyper
{
    private const ushort VK_CONTROL = 0x11;
    private const ushort VK_B = 0x42;
    private const ushort VK_I = 0x49;
    private const ushort VK_RETURN = 0x0D;

    [ComImport, Guid("00000114-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IOleWindow
    {
        [PreserveSig]
        int GetWindow([Out] out IntPtr phwnd);

        [PreserveSig]
        int ContextSensitiveHelp([In] bool fEnterMode);
    }

    public async Task TypeReplyAsync(MailItem replyItem, string markdownText, CancellationToken cancellationToken)
    {
        if (replyItem == null)
            throw new ArgumentNullException(nameof(replyItem));

        var inspector = replyItem.GetInspector;
        if (inspector == null)
        {
            AddInLogger.Warn("KeyboardReplyTyper: inspector is null.");
            return;
        }

        await Task.Delay(300, cancellationToken).ConfigureAwait(true);

        IntPtr hwnd = IntPtr.Zero;
        try
        {
            if (inspector is IOleWindow oleWindow)
            {
                oleWindow.GetWindow(out hwnd);
            }
        }
        catch (System.Exception ex)
        {
            AddInLogger.Warn($"KeyboardReplyTyper: failed to get HWND from inspector: {ex.Message}");
        }

        if (hwnd != IntPtr.Zero)
        {
            KeyboardInputSimulator.SetForeground(hwnd);
        }
        else
        {
            // Fallback: Display() should have activated the inspector,
            // so GetForegroundWindow() is likely the target window.
            hwnd = KeyboardInputSimulator.GetForeground();
            AddInLogger.Warn("KeyboardReplyTyper: could not obtain inspector HWND via IOleWindow; using foreground window fallback.");
        }

        await Task.Delay(150, cancellationToken).ConfigureAwait(true);

        try
        {
            var tokens = MarkdownTokenizer.Tokenize(markdownText);

            foreach (var token in tokens)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (token.Type)
                {
                    case MarkdownTokenType.BoldToggle:
                        KeyboardInputSimulator.SendKeyCombo(VK_CONTROL, VK_B);
                        await Task.Delay(60, cancellationToken).ConfigureAwait(true);
                        break;

                    case MarkdownTokenType.ItalicToggle:
                        KeyboardInputSimulator.SendKeyCombo(VK_CONTROL, VK_I);
                        await Task.Delay(60, cancellationToken).ConfigureAwait(true);
                        break;

                    default:
                        foreach (var ch in token.Value)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            if (ch == '\r' || ch == '\n')
                            {
                                KeyboardInputSimulator.SendVirtualKey(VK_RETURN);
                            }
                            else
                            {
                                KeyboardInputSimulator.SendText(ch.ToString());
                            }

                            await Task.Delay(25, cancellationToken).ConfigureAwait(true);
                        }
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            AddInLogger.Info("KeyboardReplyTyper: typing cancelled by user.");
            throw;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("KeyboardReplyTyper: typing failed.", ex);
            throw;
        }
        finally
        {
            if (inspector != null)
                Marshal.ReleaseComObject(inspector);
        }
    }
}

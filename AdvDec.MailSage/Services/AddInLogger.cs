using System;
using System.IO;
using System.Threading;

namespace AdvDec.MailSage.Services;

public static class AddInLogger
{
    private static readonly object SyncRoot = new object();
    private static readonly string LogFilePath = Path.Combine(Path.GetTempPath(), "MailSage.log");

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message) => Write("ERROR", message);

    public static void Error(string message, Exception exception) => Write("ERROR", $"{message}{Environment.NewLine}{exception}");

    private static void Write(string level, string message)
    {
        try
        {
            var entry = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] [T{Thread.CurrentThread.ManagedThreadId}] {message}{Environment.NewLine}";
            lock (SyncRoot)
            {
                File.AppendAllText(LogFilePath, entry);
            }
        }
        catch
        {
            // Silently ignore logging failures to avoid destabilizing Outlook.
        }
    }
}

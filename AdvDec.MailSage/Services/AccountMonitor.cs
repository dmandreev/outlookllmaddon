using System;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage.Services;

public class AccountMonitor : IDisposable
{
    private readonly OutlookService _outlookService;
    private Items _inboxItems;
    private string _currentSmtpAddress;

    public event EventHandler<MailItem> NewMailReceived;

    public AccountMonitor(OutlookService outlookService)
    {
        _outlookService = outlookService ?? throw new ArgumentNullException(nameof(outlookService));
        AddInLogger.Info("AccountMonitor created.");
    }

    public void SetAccount(string smtpAddress)
    {
        Unsubscribe();
        _currentSmtpAddress = smtpAddress;
        AddInLogger.Info($"AccountMonitor.SetAccount: subscribing to '{smtpAddress}'");

        var inbox = _outlookService.GetInboxForAccount(smtpAddress);
        if (inbox != null)
        {
            _inboxItems = inbox.Items;
            _inboxItems.ItemAdd += OnItemAdd;
            AddInLogger.Info($"AccountMonitor.SetAccount: inbox found and event hooked for '{smtpAddress}'.");
        }
        else
        {
            AddInLogger.Warn($"AccountMonitor.SetAccount: inbox not found for '{smtpAddress}'.");
        }
    }

    private void OnItemAdd(object item)
    {
        if (item is MailItem mailItem)
        {
            AddInLogger.Info($"AccountMonitor.OnItemAdd: new mail '{mailItem.Subject}'");
            NewMailReceived?.Invoke(this, mailItem);
        }
    }

    private void Unsubscribe()
    {
        if (_inboxItems != null)
        {
            _inboxItems.ItemAdd -= OnItemAdd;
            AddInLogger.Info("AccountMonitor.Unsubscribe: removed previous inbox event hook.");
            _inboxItems = null;
        }
    }

    public void Dispose()
    {
        AddInLogger.Info("AccountMonitor.Dispose");
        Unsubscribe();
    }
}

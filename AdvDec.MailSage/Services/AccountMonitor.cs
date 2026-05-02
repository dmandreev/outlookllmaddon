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
    }

    public void SetAccount(string smtpAddress)
    {
        Unsubscribe();
        _currentSmtpAddress = smtpAddress;

        var inbox = _outlookService.GetInboxForAccount(smtpAddress);
        if (inbox != null)
        {
            _inboxItems = inbox.Items;
            _inboxItems.ItemAdd += OnItemAdd;
        }
    }

    private void OnItemAdd(object item)
    {
        if (item is MailItem mailItem)
        {
            NewMailReceived?.Invoke(this, mailItem);
        }
    }

    private void Unsubscribe()
    {
        if (_inboxItems != null)
        {
            _inboxItems.ItemAdd -= OnItemAdd;
            _inboxItems = null;
        }
    }

    public void Dispose()
    {
        Unsubscribe();
    }
}

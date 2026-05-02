using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage.Services;

public class OutlookService
{
    private readonly Application _application;

    public OutlookService(Application application)
    {
        _application = application ?? throw new ArgumentNullException(nameof(application));
    }

    public IEnumerable<AccountInfo> GetAccounts()
    {
        foreach (Account account in _application.Session.Accounts)
        {
            yield return new AccountInfo(account.SmtpAddress, account.DisplayName);
        }
    }

    public MAPIFolder GetInboxForAccount(string smtpAddress)
    {
        foreach (Account account in _application.Session.Accounts)
        {
            if (account.SmtpAddress.Equals(smtpAddress, StringComparison.OrdinalIgnoreCase))
            {
                return account.DeliveryStore.GetDefaultFolder(OlDefaultFolders.olFolderInbox);
            }
        }
        return null;
    }

    public bool IsMailItemSelected()
    {
        try
        {
            var explorer = _application.ActiveExplorer();
            if (explorer == null)
                return false;

            var selection = explorer.Selection;
            if (selection == null || selection.Count == 0)
                return false;

            return selection[1] is MailItem;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("OutlookService.IsMailItemSelected: error checking selection.", ex);
            return false;
        }
    }

    public MailItem GetSelectedMailItem()
    {
        try
        {
            var explorer = _application.ActiveExplorer();
            if (explorer == null)
                return null;

            var selection = explorer.Selection;
            if (selection == null || selection.Count == 0)
                return null;

            return selection[1] as MailItem;
        }
        catch (System.Exception ex)
        {
            AddInLogger.Error("OutlookService.GetSelectedMailItem: error getting selection.", ex);
            return null;
        }
    }
}

public class AccountInfo
{
    public string SmtpAddress { get; }
    public string DisplayName { get; }

    public AccountInfo(string smtpAddress, string displayName)
    {
        SmtpAddress = smtpAddress;
        DisplayName = displayName;
    }
}

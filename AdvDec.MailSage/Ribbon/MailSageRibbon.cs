using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using AdvDec.MailSage.Services;
using Microsoft.Office.Core;

namespace AdvDec.MailSage.Ribbon;

[ComVisible(true)]
public class MailSageRibbon : IRibbonExtensibility
{
    private IRibbonUI _ribbon;
    private List<AccountInfo> _accounts = new();
    private readonly OutlookService _outlookService;
    private readonly Action<string> _onAccountSelected;

    public MailSageRibbon(OutlookService outlookService, Action<string> onAccountSelected)
    {
        _outlookService = outlookService ?? throw new ArgumentNullException(nameof(outlookService));
        _onAccountSelected = onAccountSelected ?? throw new ArgumentNullException(nameof(onAccountSelected));
    }

    public string GetCustomUI(string ribbonID)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = "AdvDec.MailSage.Ribbon.MailSageRibbon.xml";
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
            throw new InvalidOperationException($"Ribbon resource '{resourceName}' not found.");

        using var reader = new System.IO.StreamReader(stream);
        return reader.ReadToEnd();
    }

    public void Ribbon_Load(IRibbonUI ribbonUI)
    {
        _ribbon = ribbonUI;
        RefreshAccounts();
    }

    public void RefreshAccounts()
    {
        _accounts = _outlookService.GetAccounts().ToList();
        _ribbon?.InvalidateControl("ddActiveAccount");
    }

    #region DropDown Callbacks

    public int GetItemCount(IRibbonControl control)
    {
        return _accounts.Count;
    }

    public string GetItemLabel(IRibbonControl control, int index)
    {
        if (index < 0 || index >= _accounts.Count)
            return string.Empty;

        var account = _accounts[index];
        return string.IsNullOrEmpty(account.DisplayName)
            ? account.SmtpAddress
            : $"{account.DisplayName} ({account.SmtpAddress})";
    }

    public string GetItemID(IRibbonControl control, int index)
    {
        if (index < 0 || index >= _accounts.Count)
            return string.Empty;

        return _accounts[index].SmtpAddress;
    }

    public string GetSelectedItemID(IRibbonControl control)
    {
        var saved = RegistryService.GetSelectedAccount();
        if (!string.IsNullOrEmpty(saved) && _accounts.Any(a => a.SmtpAddress == saved))
            return saved;

        return _accounts.FirstOrDefault()?.SmtpAddress ?? string.Empty;
    }

    public void OnAccountSelected(IRibbonControl control, string selectedId, int selectedIndex)
    {
        if (!string.IsNullOrEmpty(selectedId))
        {
            RegistryService.SetSelectedAccount(selectedId);
            _onAccountSelected(selectedId);
        }
    }

    #endregion
}

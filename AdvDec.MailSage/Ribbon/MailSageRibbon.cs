using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using AdvDec.MailSage.Services;
using Microsoft.Office.Core;

namespace AdvDec.MailSage.Ribbon;

[ComVisible(true)]
public class MailSageRibbon : IRibbonExtensibility
{
    private IRibbonUI _ribbon;
    private List<AccountInfo> _accounts = new();
    private OutlookService _outlookService;
    private Action<string> _onAccountSelected;

    public static void Log(string message)
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), "MailSage_Ribbon.log");
            File.AppendAllText(path, $"[{DateTime.Now:HH:mm:ss.fff}] {message}{Environment.NewLine}");
        }
        catch { }
    }

    private static string LoadRibbonXml()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = "AdvDec.MailSage.Ribbon.MailSageRibbon.xml";
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                Log($"LoadRibbonXml: resource '{resourceName}' not found. Available: {string.Join(", ", assembly.GetManifestResourceNames())}");
                return string.Empty;
            }
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (Exception ex)
        {
            Log($"LoadRibbonXml ERROR: {ex}");
            return string.Empty;
        }
    }

    public void Initialize(OutlookService outlookService, Action<string> onAccountSelected)
    {
        _outlookService = outlookService ?? throw new ArgumentNullException(nameof(outlookService));
        _onAccountSelected = onAccountSelected ?? throw new ArgumentNullException(nameof(onAccountSelected));
        RefreshAccounts();
    }

    public string GetCustomUI(string ribbonID)
    {
        Log($"GetCustomUI called for ribbonID='{ribbonID}'");
        try
        {
            return LoadRibbonXml();
        }
        catch (Exception ex)
        {
            Log($"GetCustomUI ERROR: {ex}");
            return string.Empty;
        }
    }

    public void Ribbon_Load(IRibbonUI ribbonUI)
    {
        Log("Ribbon_Load called");
        _ribbon = ribbonUI;
    }

    public void RefreshAccounts()
    {
        if (_outlookService == null)
            return;

        _accounts = _outlookService.GetAccounts().ToList();
        _ribbon?.InvalidateControl("ddActiveAccount");
    }

    public void InvalidateControl(string controlId)
    {
        _ribbon?.InvalidateControl(controlId);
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
        Log($"OnAccountSelected: {selectedId}");
        if (!string.IsNullOrEmpty(selectedId))
        {
            RegistryService.SetSelectedAccount(selectedId);
            _onAccountSelected?.Invoke(selectedId);
        }
    }

    #endregion

    #region Button Callbacks

    public bool GetEnabled(IRibbonControl control)
    {
        return _outlookService?.IsMailItemSelected() ?? false;
    }

    public void OnReplyClicked(IRibbonControl control)
    {
        Log("OnReplyClicked");
        MessageBox.Show("hello", "MailSage", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    #endregion
}

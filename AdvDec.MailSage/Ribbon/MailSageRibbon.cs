using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Services;
using Microsoft.Office.Core;

namespace AdvDec.MailSage.Ribbon;

[ComVisible(true)]
public class MailSageRibbon : IRibbonExtensibility
{
    private IRibbonUI _ribbon;
    private OutlookService _outlookService;
    private Action<string> _onAccountSelected;
    private Action<string> _onModelSelected;
    private Func<Task<AnalysisResult>> _onAnalyze;
    private Func<Task> _onReplyWithAi;
    private bool _isReplying;

    private List<AccountInfo> _accounts = new();
    private List<ModelInfo> _models = new();
    private List<string> _providers = new();
    private string _selectedProvider = string.Empty;
    private string _selectedModel = string.Empty;

    private static string LoadRibbonXml()
    {
        try
        {
            var assembly = Assembly.GetExecutingAssembly();
            var resourceName = "AdvDec.MailSage.Ribbon.MailSageRibbon.xml";
            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream == null)
            {
                AddInLogger.Error($"LoadRibbonXml: resource '{resourceName}' not found. Available: {string.Join(", ", assembly.GetManifestResourceNames())}");
                return string.Empty;
            }
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        catch (Exception ex)
        {
            AddInLogger.Error("LoadRibbonXml ERROR", ex);
            return string.Empty;
        }
    }

    public void Initialize(
        OutlookService outlookService,
        Action<string> onAccountSelected,
        Action<string> onModelSelected,
        Func<Task<AnalysisResult>> onAnalyze,
        Func<Task> onReplyWithAi)
    {
        _outlookService = outlookService ?? throw new ArgumentNullException(nameof(outlookService));
        _onAccountSelected = onAccountSelected ?? throw new ArgumentNullException(nameof(onAccountSelected));
        _onModelSelected = onModelSelected ?? throw new ArgumentNullException(nameof(onModelSelected));
        _onAnalyze = onAnalyze ?? throw new ArgumentNullException(nameof(onAnalyze));
        _onReplyWithAi = onReplyWithAi ?? throw new ArgumentNullException(nameof(onReplyWithAi));
        RefreshAccounts();
    }

    public void SetAvailableModels(IReadOnlyList<ModelInfo> models)
    {
        AddInLogger.Info($"MailSageRibbon.SetAvailableModels: received {models.Count} models");
        _models = models.ToList();
        _providers = _models.Select(m => m.Provider).Distinct().ToList();

        var savedProvider = RegistryService.GetSelectedProvider();
        var savedModel = RegistryService.GetSelectedModel();

        _selectedProvider = _providers.Contains(savedProvider) ? savedProvider : _providers.FirstOrDefault() ?? string.Empty;
        UpdateSelectedModelFromProvider(savedModel);

        AddInLogger.Info($"MailSageRibbon.SetAvailableModels: selectedProvider='{_selectedProvider}', selectedModel='{_selectedModel}'");

        _ribbon?.InvalidateControl("ddProvider");
        _ribbon?.InvalidateControl("ddModel");
    }

    public string GetCustomUI(string ribbonID)
    {
        AddInLogger.Info($"GetCustomUI called for ribbonID='{ribbonID}'");
        try
        {
            return LoadRibbonXml();
        }
        catch (Exception ex)
        {
            AddInLogger.Error("GetCustomUI ERROR", ex);
            return string.Empty;
        }
    }

    public void Ribbon_Load(IRibbonUI ribbonUI)
    {
        AddInLogger.Info("Ribbon_Load called");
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
        return control.Id switch
        {
            "ddActiveAccount" => _accounts.Count,
            "ddProvider" => _providers.Count,
            "ddModel" => GetModelsForSelectedProvider().Count,
            _ => 0
        };
    }

    public string GetItemLabel(IRibbonControl control, int index)
    {
        return control.Id switch
        {
            "ddActiveAccount" => GetAccountLabel(index),
            "ddProvider" => GetProviderLabel(index),
            "ddModel" => GetModelLabel(index),
            _ => string.Empty
        };
    }

    public string GetItemID(IRibbonControl control, int index)
    {
        return control.Id switch
        {
            "ddActiveAccount" => GetAccountId(index),
            "ddProvider" => GetProviderId(index),
            "ddModel" => GetModelId(index),
            _ => string.Empty
        };
    }

    public string GetSelectedItemID(IRibbonControl control)
    {
        return control.Id switch
        {
            "ddActiveAccount" => GetSelectedAccountId(),
            "ddProvider" => _selectedProvider,
            "ddModel" => _selectedModel,
            _ => string.Empty
        };
    }

    public void OnItemSelected(IRibbonControl control, string selectedId, int selectedIndex)
    {
        AddInLogger.Info($"OnItemSelected: control='{control.Id}', selectedId='{selectedId}', selectedIndex={selectedIndex}");
        switch (control.Id)
        {
            case "ddActiveAccount":
                if (!string.IsNullOrEmpty(selectedId))
                {
                    RegistryService.SetSelectedAccount(selectedId);
                    _onAccountSelected?.Invoke(selectedId);
                }
                break;
            case "ddProvider":
                if (!string.IsNullOrEmpty(selectedId) && _selectedProvider != selectedId)
                {
                    _selectedProvider = selectedId;
                    RegistryService.SetSelectedProvider(selectedId);
                    UpdateSelectedModelFromProvider(null);
                    _ribbon?.InvalidateControl("ddModel");
                }
                break;
            case "ddModel":
                if (!string.IsNullOrEmpty(selectedId))
                {
                    _selectedModel = selectedId;
                    RegistryService.SetSelectedModel(selectedId);
                    _onModelSelected?.Invoke(selectedId);
                }
                break;
        }
    }

    #endregion

    #region Button Callbacks

    public bool GetEnabled(IRibbonControl control)
    {
        return _outlookService?.IsMailItemSelected() ?? false;
    }

    public async void OnReplyClicked(IRibbonControl control)
    {
        if (_isReplying)
            return;

        _isReplying = true;
        AddInLogger.Info("OnReplyClicked: initiating AI reply...");

        try
        {
            await _onReplyWithAi();
        }
        catch (Exception ex)
        {
            AddInLogger.Error("OnReplyClicked: exception during AI reply.", ex);
            MessageBox.Show($"Reply error: {ex.Message}", "MailSage", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _isReplying = false;
        }
    }

    #endregion

    #region Helpers

    private string GetAccountLabel(int index)
    {
        if (index < 0 || index >= _accounts.Count)
            return string.Empty;
        var account = _accounts[index];
        return string.IsNullOrEmpty(account.DisplayName)
            ? account.SmtpAddress
            : $"{account.DisplayName} ({account.SmtpAddress})";
    }

    private string GetAccountId(int index)
    {
        if (index < 0 || index >= _accounts.Count)
            return string.Empty;
        return _accounts[index].SmtpAddress;
    }

    private string GetSelectedAccountId()
    {
        var saved = RegistryService.GetSelectedAccount();
        if (!string.IsNullOrEmpty(saved) && _accounts.Any(a => a.SmtpAddress == saved))
            return saved;
        return _accounts.FirstOrDefault()?.SmtpAddress ?? string.Empty;
    }

    private string GetProviderLabel(int index)
    {
        if (index < 0 || index >= _providers.Count)
            return string.Empty;
        return _providers[index];
    }

    private string GetProviderId(int index)
    {
        if (index < 0 || index >= _providers.Count)
            return string.Empty;
        return _providers[index];
    }

    private List<ModelInfo> GetModelsForSelectedProvider()
    {
        if (string.IsNullOrEmpty(_selectedProvider))
            return new List<ModelInfo>();
        return _models.Where(m => m.Provider == _selectedProvider).ToList();
    }

    private string GetModelLabel(int index)
    {
        var models = GetModelsForSelectedProvider();
        if (index < 0 || index >= models.Count)
            return string.Empty;
        var model = models[index];
        return model.IsAvailable ? model.Name : $"{model.Name} (unavailable)";
    }

    private string GetModelId(int index)
    {
        var models = GetModelsForSelectedProvider();
        if (index < 0 || index >= models.Count)
            return string.Empty;
        return models[index].Id;
    }

    private void UpdateSelectedModelFromProvider(string preferredModelId)
    {
        var models = GetModelsForSelectedProvider();
        if (!string.IsNullOrEmpty(preferredModelId) && models.Any(m => m.Id == preferredModelId))
        {
            _selectedModel = preferredModelId;
        }
        else
        {
            var firstAvailable = models.FirstOrDefault(m => m.IsAvailable);
            _selectedModel = firstAvailable?.Id ?? models.FirstOrDefault()?.Id ?? string.Empty;
        }
        if (!string.IsNullOrEmpty(_selectedModel))
        {
            RegistryService.SetSelectedModel(_selectedModel);
        }
    }

    #endregion
}

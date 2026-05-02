using System;
using Microsoft.Win32;

namespace AdvDec.MailSage.Services;

public static class RegistryService
{
    private const string RegistryKeyPath = @"Software\AdvDec\MailSage";
    private const string SelectedAccountValueName = "SelectedAccount";
    private const string SelectedProviderValueName = "SelectedProvider";
    private const string SelectedModelValueName = "SelectedModel";

    public static string GetSelectedAccount()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            return key?.GetValue(SelectedAccountValueName) as string;
        }
        catch (Exception ex)
        {
            AddInLogger.Error("RegistryService.GetSelectedAccount: registry read failed.", ex);
            return null;
        }
    }

    public static void SetSelectedAccount(string smtpAddress)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            key?.SetValue(SelectedAccountValueName, smtpAddress, RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            AddInLogger.Error("RegistryService.SetSelectedAccount: registry write failed.", ex);
        }
    }

    public static string GetSelectedProvider()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            return key?.GetValue(SelectedProviderValueName) as string;
        }
        catch (Exception ex)
        {
            AddInLogger.Error("RegistryService.GetSelectedProvider: registry read failed.", ex);
            return null;
        }
    }

    public static void SetSelectedProvider(string provider)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            key?.SetValue(SelectedProviderValueName, provider, RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            AddInLogger.Error("RegistryService.SetSelectedProvider: registry write failed.", ex);
        }
    }

    public static string GetSelectedModel()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryKeyPath);
            return key?.GetValue(SelectedModelValueName) as string;
        }
        catch (Exception ex)
        {
            AddInLogger.Error("RegistryService.GetSelectedModel: registry read failed.", ex);
            return null;
        }
    }

    public static void SetSelectedModel(string modelId)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RegistryKeyPath);
            key?.SetValue(SelectedModelValueName, modelId, RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            AddInLogger.Error("RegistryService.SetSelectedModel: registry write failed.", ex);
        }
    }
}

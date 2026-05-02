using System;
using Microsoft.Win32;

namespace AdvDec.MailSage.Services;

public static class RegistryService
{
    private const string RegistryKeyPath = @"Software\AdvDec\MailSage";
    private const string SelectedAccountValueName = "SelectedAccount";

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
}

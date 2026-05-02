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
            System.Diagnostics.Debug.WriteLine($"Registry read failed: {ex.Message}");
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
            System.Diagnostics.Debug.WriteLine($"Registry write failed: {ex.Message}");
        }
    }
}

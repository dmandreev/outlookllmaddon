using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using AdvDec.MailSage.Ribbon;
using AdvDec.MailSage.Services;
using Microsoft.Office.Interop.Outlook;

namespace AdvDec.MailSage
{
    public partial class ThisAddIn
    {
        private OutlookService _outlookService;
        private AccountMonitor _accountMonitor;
        private AiProxyService _aiProxy;
        private AddInController _controller;
        private MailSageRibbon _ribbon;

        private void ThisAddIn_Startup(object sender, System.EventArgs e)
        {
            try
            {
                _outlookService = new OutlookService(Application);
                _accountMonitor = new AccountMonitor(_outlookService);

                var hostPath = ResolveHostPath();
                _aiProxy = new AiProxyService(hostPath);
                _controller = new AddInController(_outlookService, _accountMonitor, _aiProxy);

                // Load saved account from registry or fallback to first available
                var savedAccount = RegistryService.GetSelectedAccount();
                var accounts = _outlookService.GetAccounts().ToList();
                var accountToSelect = accounts.FirstOrDefault(a => a.SmtpAddress == savedAccount)?.SmtpAddress
                                      ?? accounts.FirstOrDefault()?.SmtpAddress;

                if (!string.IsNullOrEmpty(accountToSelect))
                {
                    _controller.SelectAccount(accountToSelect);
                }

                System.Diagnostics.Debug.WriteLine("MailSage add-in initialized.");
            }
            catch (System.Exception ex)
            {
                MessageBox.Show($"MailSage initialization failed: {ex.Message}", "MailSage", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ThisAddIn_Shutdown(object sender, System.EventArgs e)
        {
            _controller?.Dispose();
            _aiProxy?.Dispose();
            _accountMonitor?.Dispose();
        }

        private static string ResolveHostPath()
        {
            var addInDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            return Path.Combine(addInDir, @"..\..\AdvDec.MailSage.AI.Host\bin\x64\Debug\net8.0\AdvDec.MailSage.AI.Host.exe");
        }

        protected override object RequestService(Guid serviceGuid)
        {
            if (serviceGuid == typeof(Microsoft.Office.Core.IRibbonExtensibility).GUID)
            {
                _ribbon ??= new MailSageRibbon(_outlookService, smtp => _controller?.SelectAccount(smtp));
                return _ribbon;
            }

            return base.RequestService(serviceGuid);
        }

        #region VSTO generated code

        private void InternalStartup()
        {
            this.Startup += new System.EventHandler(ThisAddIn_Startup);
            this.Shutdown += new System.EventHandler(ThisAddIn_Shutdown);
        }

        #endregion
    }
}

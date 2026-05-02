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
            AddInLogger.Info("ThisAddIn_Startup begin");
            try
            {
                _outlookService = new OutlookService(Application);
                _accountMonitor = new AccountMonitor(_outlookService);

                var hostPath = ResolveHostPath();
                AddInLogger.Info($"ThisAddIn_Startup: resolved host path '{hostPath}'");
                _aiProxy = new AiProxyService(hostPath);
                _controller = new AddInController(_outlookService, _accountMonitor, _aiProxy);

                // Initialize Ribbon after services are ready
                _ribbon?.Initialize(_outlookService, smtp => _controller?.SelectAccount(smtp));
                HookExplorerEvents();

                // Load saved account from registry or fallback to first available
                var savedAccount = RegistryService.GetSelectedAccount();
                var accounts = _outlookService.GetAccounts().ToList();
                var accountToSelect = accounts.FirstOrDefault(a => a.SmtpAddress == savedAccount)?.SmtpAddress
                                      ?? accounts.FirstOrDefault()?.SmtpAddress;

                AddInLogger.Info($"ThisAddIn_Startup: found {accounts.Count} account(s). Saved='{savedAccount}', Selected='{accountToSelect}'");

                if (!string.IsNullOrEmpty(accountToSelect))
                {
                    _controller.SelectAccount(accountToSelect);
                }

                AddInLogger.Info("ThisAddIn_Startup: MailSage add-in initialized successfully.");
            }
            catch (System.Exception ex)
            {
                AddInLogger.Error("ThisAddIn_Startup: initialization failed.", ex);
                MessageBox.Show($"MailSage initialization failed: {ex.Message}", "MailSage", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ThisAddIn_Shutdown(object sender, System.EventArgs e)
        {
            AddInLogger.Info("ThisAddIn_Shutdown begin");
            UnhookExplorerEvents();
            _controller?.Dispose();
            _aiProxy?.Dispose();
            _accountMonitor?.Dispose();
            AddInLogger.Info("ThisAddIn_Shutdown complete");
        }

        private static string ResolveHostPath()
        {
            var addInDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            return Path.Combine(addInDir, @"..\..\AdvDec.MailSage.AI.Host\bin\x64\Debug\net8.0\AdvDec.MailSage.AI.Host.exe");
        }

        protected override Microsoft.Office.Core.IRibbonExtensibility CreateRibbonExtensibilityObject()
        {
            AddInLogger.Info("CreateRibbonExtensibilityObject called");
            _ribbon ??= new MailSageRibbon();
            return _ribbon;
        }

        private void HookExplorerEvents()
        {
            foreach (Explorer explorer in Application.Explorers)
            {
                HookExplorer(explorer);
            }

            ((ExplorersEvents_Event)Application.Explorers).NewExplorer += OnNewExplorer;
        }

        private void UnhookExplorerEvents()
        {
            ((ExplorersEvents_Event)Application.Explorers).NewExplorer -= OnNewExplorer;
        }

        private void OnNewExplorer(Explorer explorer)
        {
            HookExplorer(explorer);
        }

        private void HookExplorer(Explorer explorer)
        {
            var events = (ExplorerEvents_10_Event)explorer;
            ExplorerEvents_10_SelectionChangeEventHandler selHandler = null;
            ExplorerEvents_10_CloseEventHandler closeHandler = null;

            selHandler = () => _ribbon?.InvalidateControl("btnReply");
            closeHandler = () =>
            {
                events.SelectionChange -= selHandler;
                events.Close -= closeHandler;
            };

            events.SelectionChange += selHandler;
            events.Close += closeHandler;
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

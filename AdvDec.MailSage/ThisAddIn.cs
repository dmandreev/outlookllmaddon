using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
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
                _ribbon?.Initialize(
                    _outlookService,
                    smtp => _controller?.SelectAccount(smtp),
                    modelId => _controller?.SelectModel(modelId),
                    () => _controller?.AnalyzeSelectedEmailAsync(),
                    () => _controller?.ReplyWithAiAsync());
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

                // Fetch available AI models and start host eagerly
                _ = Task.Run(async () =>
                {
                    try
                    {
                        AddInLogger.Info("ThisAddIn_Startup: eagerly fetching available models...");
                        var models = await _aiProxy.GetAvailableModelsAsync(System.Threading.CancellationToken.None).ConfigureAwait(false);
                        AddInLogger.Info($"ThisAddIn_Startup: received {models.Count} models from host.");
                        _ribbon?.SetAvailableModels(models);
                    }
                    catch (System.Exception ex)
                    {
                        AddInLogger.Error("ThisAddIn_Startup: eager model fetch failed.", ex);
                    }
                });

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
            var assembly = Assembly.GetExecutingAssembly();
            string addInDir;

            // Location points to shadow copy in VSTO; CodeBase points to the original file.
            if (!string.IsNullOrEmpty(assembly.Location) &&
                assembly.Location.Contains(@"\assembly\dl"))
            {
                addInDir = Path.GetDirectoryName(new Uri(assembly.CodeBase).LocalPath);
            }
            else
            {
                addInDir = Path.GetDirectoryName(assembly.Location);
            }

            // Walk up from the add-in directory to find the solution root
            // (the folder that contains the AI.Host project).
            var searchDir = new DirectoryInfo(addInDir);
            DirectoryInfo solutionRoot = null;
            while (searchDir != null)
            {
                var hostProjectDir = Path.Combine(searchDir.FullName, "AdvDec.MailSage.AI.Host");
                if (Directory.Exists(hostProjectDir))
                {
                    solutionRoot = searchDir;
                    break;
                }
                searchDir = searchDir.Parent;
            }

            if (solutionRoot == null)
            {
                throw new FileNotFoundException(
                    "Could not locate solution root containing 'AdvDec.MailSage.AI.Host'. " +
                    $"Searched upward from '{addInDir}'.");
            }

            var config = addInDir.Contains(@"\Release") ? "Release" : "Debug";
            var candidate = Path.Combine(solutionRoot.FullName,
                "AdvDec.MailSage.AI.Host", "bin", config, "net8.0", "win-x64",
                "AdvDec.MailSage.AI.Host.exe");

            if (!File.Exists(candidate))
            {
                // Fallback for older / alternative build output locations
                var fallback = Path.Combine(solutionRoot.FullName,
                    "AdvDec.MailSage.AI.Host", "bin", "x64", config, "net8.0", "win-x64",
                    "AdvDec.MailSage.AI.Host.exe");
                if (File.Exists(fallback))
                    return fallback;
            }

            return candidate;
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

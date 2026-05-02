using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Ipc;
using AdvDec.MailSage.Ipc.JsonRpc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AdvDec.MailSage.AI.Host;

public class HostService : BackgroundService
{
    private readonly IAiEngine _engine;
    private readonly ILogger<HostService> _logger;
    private readonly string _pipeName;

    public HostService(IAiEngine engine, ILogger<HostService> logger)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _pipeName = Environment.GetCommandLineArgs().Length > 1
            ? Environment.GetCommandLineArgs()[1]
            : $"AdvDecMailSage_{Guid.NewGuid():N}";
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("AI Host starting on pipe: {PipeName}", _pipeName);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var pipeSecurity = CreatePipeSecurity();
                await using var pipe = NamedPipeServerStreamAcl.Create(
                    _pipeName,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    65536,
                    65536,
                    pipeSecurity);

                _logger.LogInformation("Waiting for client connection...");
                await pipe.WaitForConnectionAsync(stoppingToken).ConfigureAwait(false);
                _logger.LogInformation("Client connected.");

                using var server = new JsonRpcAiServer(pipe, _engine, _logger);
                await server.RunAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Pipe IO error. Waiting before reconnect...");
                await Task.Delay(1000, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error in host service.");
                await Task.Delay(5000, stoppingToken).ConfigureAwait(false);
            }
        }

        _logger.LogInformation("AI Host stopped.");
    }

    private static PipeSecurity CreatePipeSecurity()
    {
        var security = new PipeSecurity();
        var currentUser = WindowsIdentity.GetCurrent().User!;
        security.AddAccessRule(new PipeAccessRule(currentUser, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return security;
    }
}

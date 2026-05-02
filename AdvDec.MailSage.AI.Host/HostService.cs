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
        _logger.LogTrace("HostService.ExecuteAsync entered main loop.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogTrace("Creating pipe security...");
                var pipeSecurity = CreatePipeSecurity();

                _logger.LogTrace(
                    "Creating NamedPipeServerStream (name={PipeName}, direction=InOut, maxInstances=1, mode=Byte, options=Async, inBuffer=65536, outBuffer=65536)",
                    _pipeName);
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
                _logger.LogTrace("Client connected to pipe. Spawning JsonRpcAiServer...");

                using var server = new JsonRpcAiServer(pipe, _engine, _logger);
                await server.RunAsync(stoppingToken).ConfigureAwait(false);

                _logger.LogDebug("JsonRpcAiServer.RunAsync exited. Client disconnected.");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogTrace("OperationCanceledException caught — host is shutting down.");
                break;
            }
            catch (IOException ex)
            {
                _logger.LogDebug(ex, "Pipe IO error (client likely disconnected). Reconnecting in {DelayMs}ms...", 1000);
                _logger.LogWarning(ex, "Pipe IO error. Waiting before reconnect...");
                await Task.Delay(1000, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Unexpected error in host service. Reconnecting in {DelayMs}ms...", 5000);
                _logger.LogError(ex, "Unexpected error in host service.");
                await Task.Delay(5000, stoppingToken).ConfigureAwait(false);
            }
        }

        _logger.LogInformation("AI Host stopped.");
        _logger.LogTrace("HostService.ExecuteAsync exiting.");
    }

    private static PipeSecurity CreatePipeSecurity()
    {
        var security = new PipeSecurity();
        var currentUser = WindowsIdentity.GetCurrent().User!;
        security.AddAccessRule(new PipeAccessRule(currentUser, PipeAccessRights.ReadWrite, AccessControlType.Allow));
        return security;
    }
}

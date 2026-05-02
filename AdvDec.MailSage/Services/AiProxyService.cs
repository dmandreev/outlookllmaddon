using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
using AdvDec.MailSage.Ipc.JsonRpc;

namespace AdvDec.MailSage.Services;

public class AiProxyService : IAiEngine, IDisposable
{
    private readonly string _pipeName;
    private readonly string _hostExecutablePath;
    private NamedPipeClientStream _pipe;
    private JsonRpcAiClient _client;
    private Process _hostProcess;

    public AiProxyService(string hostExecutablePath)
    {
        _hostExecutablePath = hostExecutablePath ?? throw new ArgumentNullException(nameof(hostExecutablePath));
        _pipeName = $"AdvDecMailSage_{Guid.NewGuid():N}";
    }

    public async Task EnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        if (_client != null)
            return;

        StartHostProcess();

        _pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await _pipe.ConnectAsync(30000, cancellationToken).ConfigureAwait(false);

        _client = new JsonRpcAiClient(_pipe);
    }

    private void StartHostProcess()
    {
        if (_hostProcess != null && !_hostProcess.HasExited)
            return;

        var startInfo = new ProcessStartInfo(_hostExecutablePath, _pipeName)
        {
#if DEBUG
            CreateNoWindow = false,
            UseShellExecute = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false
#else
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
#endif
        };

        _hostProcess = Process.Start(startInfo);
    }

    public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _client!.AnalyzeAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _client!.GetAvailableModelsAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken)
    {
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        return await _client!.HealthCheckAsync(cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        _client?.Dispose();
        _pipe?.Dispose();

        try
        {
            if (_hostProcess != null && !_hostProcess.HasExited)
            {
                _hostProcess.Kill();
                _hostProcess.Dispose();
            }
        }
        catch
        {
            // ignored
        }
    }
}

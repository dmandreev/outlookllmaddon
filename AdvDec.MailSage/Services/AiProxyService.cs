using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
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

    public bool IsConnected => _client != null && _pipe != null && _pipe.IsConnected;

    public AiProxyService(string hostExecutablePath)
    {
        _hostExecutablePath = hostExecutablePath ?? throw new ArgumentNullException(nameof(hostExecutablePath));
        _pipeName = $"AdvDecMailSage_{Guid.NewGuid():N}";
        AddInLogger.Info($"AiProxyService created. HostPath='{_hostExecutablePath}', PipeName='{_pipeName}'");
    }

    public async Task EnsureConnectedAsync(CancellationToken cancellationToken = default)
    {
        if (_client != null)
        {
            AddInLogger.Info("AiProxyService.EnsureConnectedAsync: already connected.");
            return;
        }

        AddInLogger.Info("AiProxyService.EnsureConnectedAsync: starting host process...");
        StartHostProcess();

        AddInLogger.Info($"AiProxyService.EnsureConnectedAsync: connecting to pipe '{_pipeName}'...");
        _pipe = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);

        try
        {
            await _pipe.ConnectAsync(30000, cancellationToken).ConfigureAwait(false);
            _client = new JsonRpcAiClient(_pipe);
            AddInLogger.Info("AiProxyService.EnsureConnectedAsync: connected to host successfully.");
        }
        catch (Exception ex)
        {
            AddInLogger.Error($"AiProxyService.EnsureConnectedAsync: failed to connect to pipe '{_pipeName}'.", ex);
            throw;
        }
    }

    private void StartHostProcess()
    {
        if (_hostProcess != null && !_hostProcess.HasExited)
        {
            AddInLogger.Info($"AiProxyService.StartHostProcess: host already running (PID {_hostProcess.Id}).");
            return;
        }

        var startInfo = new ProcessStartInfo(_hostExecutablePath, _pipeName)
        {
            WorkingDirectory = Path.GetDirectoryName(_hostExecutablePath)!,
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

        try
        {
            _hostProcess = Process.Start(startInfo);
            AddInLogger.Info($"AiProxyService.StartHostProcess: host started (PID {_hostProcess.Id}).");
        }
        catch (Exception ex)
        {
            AddInLogger.Error($"AiProxyService.StartHostProcess: failed to start host '{_hostExecutablePath}'.", ex);
            throw;
        }
    }

    public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
    {
        AddInLogger.Info("AiProxyService.AnalyzeAsync: ensuring connection...");
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        AddInLogger.Info($"AiProxyService.AnalyzeAsync: sending request (Type={request.Type}, Subject='{request.Email?.Subject}').");
        try
        {
            var result = await _client!.AnalyzeAsync(request, cancellationToken).ConfigureAwait(false);
            AddInLogger.Info("AiProxyService.AnalyzeAsync: received result.");
            return result;
        }
        catch (OperationCanceledException)
        {
            AddInLogger.Warn("AiProxyService.AnalyzeAsync: cancelled. Resetting connection.");
            ResetConnection();
            throw;
        }
        catch (Exception ex)
        {
            AddInLogger.Error("AiProxyService.AnalyzeAsync: request failed.", ex);
            throw;
        }
    }

    public async IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(
        AnalysisRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        AddInLogger.Info("AiProxyService.AnalyzeStreamingAsync: ensuring connection...");
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        AddInLogger.Info($"AiProxyService.AnalyzeStreamingAsync: sending request (Type={request.Type}, Subject='{request.Email?.Subject}').");

        var stream = _client!.AnalyzeStreamingAsync(request, cancellationToken);

        await foreach (var chunk in stream.ConfigureAwait(false))
        {
            yield return chunk;
        }
    }

    public async Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
    {
        AddInLogger.Info("AiProxyService.GetAvailableModelsAsync: ensuring connection...");
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var models = await _client!.GetAvailableModelsAsync(cancellationToken).ConfigureAwait(false);
            AddInLogger.Info($"AiProxyService.GetAvailableModelsAsync: received {models.Count} models.");
            return models;
        }
        catch (OperationCanceledException)
        {
            AddInLogger.Warn("AiProxyService.GetAvailableModelsAsync: cancelled. Resetting connection.");
            ResetConnection();
            throw;
        }
        catch (Exception ex)
        {
            AddInLogger.Error("AiProxyService.GetAvailableModelsAsync: request failed.", ex);
            throw;
        }
    }

    public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken)
    {
        AddInLogger.Info("AiProxyService.HealthCheckAsync: ensuring connection...");
        await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var healthy = await _client!.HealthCheckAsync(cancellationToken).ConfigureAwait(false);
            AddInLogger.Info($"AiProxyService.HealthCheckAsync: result={healthy}.");
            return healthy;
        }
        catch (OperationCanceledException)
        {
            AddInLogger.Warn("AiProxyService.HealthCheckAsync: cancelled. Resetting connection.");
            ResetConnection();
            throw;
        }
        catch (Exception ex)
        {
            AddInLogger.Error("AiProxyService.HealthCheckAsync: request failed.", ex);
            throw;
        }
    }

    private void ResetConnection()
    {
        try
        {
            _client?.Dispose();
        }
        catch (Exception ex)
        {
            AddInLogger.Error("AiProxyService.ResetConnection: error disposing client.", ex);
        }
        _client = null;

        try
        {
            _pipe?.Dispose();
        }
        catch (Exception ex)
        {
            AddInLogger.Error("AiProxyService.ResetConnection: error disposing pipe.", ex);
        }
        _pipe = null;
    }

    public void Dispose()
    {
        AddInLogger.Info("AiProxyService.Dispose: cleaning up...");
        ResetConnection();

        try
        {
            if (_hostProcess != null && !_hostProcess.HasExited)
            {
                AddInLogger.Info($"AiProxyService.Dispose: killing host process (PID {_hostProcess.Id}).");
                _hostProcess.Kill();
            }
        }
        catch (Exception ex)
        {
            AddInLogger.Error("AiProxyService.Dispose: error killing host process.", ex);
        }
        finally
        {
            _hostProcess?.Dispose();
        }
    }
}

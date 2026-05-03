using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
using Microsoft.Extensions.Logging;

namespace AdvDec.MailSage.Ipc.JsonRpc;

public class JsonRpcAiServer : IDisposable
{
    private readonly Stream _stream;
    private readonly IAiEngine _engine;
    private readonly ILogger? _logger;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private static readonly object StreamingSentinel = new();

    public JsonRpcAiServer(Stream stream, IAiEngine engine, ILogger? logger = null)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(_stream, Encoding.UTF8, true, 1024, leaveOpen: true);
            while (!cancellationToken.IsCancellationRequested)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync().ConfigureAwait(false);
                }
                catch (IOException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                if (line == null)
                    break;

                _logger?.LogTrace("RPC raw receive: {Line}", line);

                var request = JsonSerializer.Deserialize<JsonRpcMessage>(line);
                if (request == null || string.IsNullOrEmpty(request.Method))
                    continue;

                _logger?.LogDebug("RPC request → id={Id}, method={Method}", request.Id, request.Method);

                _ = Task.Run(async () => await HandleRequestAsync(request, cancellationToken).ConfigureAwait(false), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // expected
        }

        _logger?.LogInformation("RPC server stopped reading from stream.");
    }

    private async Task HandleRequestAsync(JsonRpcMessage request, CancellationToken ct)
    {
        JsonRpcMessage response;
        try
        {
            object? result = request.Method switch
            {
                "Analyze" => await HandleAnalyzeAsync(request, ct).ConfigureAwait(false),
                "AnalyzeStreaming" => await HandleAnalyzeStreamingAsync(request, ct).ConfigureAwait(false),
                "GetAvailableModels" => await _engine.GetAvailableModelsAsync(ct).ConfigureAwait(false),
                "HealthCheck" => await _engine.HealthCheckAsync(ct).ConfigureAwait(false),
                _ => throw new NotSupportedException($"Method '{request.Method}' is not supported.")
            };

            if (result == StreamingSentinel)
            {
                // Streaming handler already wrote all responses; nothing more to do.
                return;
            }

            response = new JsonRpcMessage
            {
                Id = request.Id,
                Result = result != null ? JsonSerializer.SerializeToElement(result) : null
            };

            _logger?.LogDebug("RPC response ← id={Id}, method={Method}", request.Id, request.Method);
        }
        catch (Exception ex)
        {
            response = new JsonRpcMessage
            {
                Id = request.Id,
                Error = ex.Message
            };

            _logger?.LogWarning(ex, "RPC error ← id={Id}, method={Method}, error={Error}", request.Id, request.Method, ex.Message);
        }

        var json = JsonSerializer.Serialize(response) + "\n";
        _logger?.LogTrace("RPC raw send: {Json}", json.TrimEnd());

        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            await _stream.WriteAsync(bytes, 0, bytes.Length, ct).ConfigureAwait(false);
            await _stream.FlushAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task<AnalysisResult> HandleAnalyzeAsync(JsonRpcMessage request, CancellationToken ct)
    {
        if (!request.Payload.HasValue)
            throw new ArgumentException("Payload is required for Analyze method.");

        var analysisRequest = JsonSerializer.Deserialize<AnalysisRequest>(request.Payload.Value.GetRawText());
        if (analysisRequest == null)
            throw new ArgumentException("Invalid payload for Analyze method.");

        return await _engine.AnalyzeAsync(analysisRequest, ct).ConfigureAwait(false);
    }

    private async Task<object?> HandleAnalyzeStreamingAsync(JsonRpcMessage request, CancellationToken ct)
    {
        if (!request.Payload.HasValue)
            throw new ArgumentException("Payload is required for AnalyzeStreaming method.");

        var analysisRequest = JsonSerializer.Deserialize<AnalysisRequest>(request.Payload.Value.GetRawText());
        if (analysisRequest == null)
            throw new ArgumentException("Invalid payload for AnalyzeStreaming method.");

        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await foreach (var chunk in _engine.AnalyzeStreamingAsync(analysisRequest, ct).ConfigureAwait(false))
            {
                var chunkResponse = new JsonRpcMessage
                {
                    Id = request.Id,
                    Result = JsonSerializer.SerializeToElement(chunk)
                };

                var json = JsonSerializer.Serialize(chunkResponse) + "\n";
                _logger?.LogTrace("RPC streaming send: {Json}", json.TrimEnd());

                var bytes = Encoding.UTF8.GetBytes(json);
                await _stream.WriteAsync(bytes, 0, bytes.Length, ct).ConfigureAwait(false);
                await _stream.FlushAsync(ct).ConfigureAwait(false);
            }
        }
        finally
        {
            _writeLock.Release();
        }

        return StreamingSentinel;
    }

    public void Dispose()
    {
        _writeLock.Dispose();
        _stream.Dispose();
    }
}

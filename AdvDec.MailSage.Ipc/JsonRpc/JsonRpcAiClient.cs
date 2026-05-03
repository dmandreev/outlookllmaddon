using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
using Microsoft.Extensions.Logging;

namespace AdvDec.MailSage.Ipc.JsonRpc;

public class JsonRpcAiClient : IAiEngine, IDisposable
{
    private readonly Stream _stream;
    private readonly ILogger<JsonRpcAiClient>? _logger;
    private readonly SemaphoreSlim _callLock = new(1, 1);
    private int _requestId;

    public JsonRpcAiClient(Stream stream, ILogger<JsonRpcAiClient>? logger = null)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _logger = logger;
    }

    public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
    {
        var result = await InvokeAsync<AnalysisRequest, AnalysisResult>("Analyze", request, cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Null result from AI engine.");
    }

    public async IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(
        AnalysisRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _requestId).ToString();
        var rpcRequest = new JsonRpcMessage
        {
            Id = id,
            Method = "AnalyzeStreaming",
            Payload = JsonSerializer.SerializeToElement(request)
        };

        _logger?.LogDebug("RPC streaming request → id={Id}, method={Method}", id, rpcRequest.Method);

        await _callLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await WriteMessageAsync(rpcRequest, cancellationToken).ConfigureAwait(false);

            while (true)
            {
                var response = await ReadMessageAsync(cancellationToken).ConfigureAwait(false);

                if (response == null)
                {
                    _logger?.LogError("RPC connection closed before streaming completed. id={Id}, method={Method}", id, rpcRequest.Method);
                    throw new InvalidOperationException("Connection closed before streaming completed.");
                }

                if (response.Id != id)
                {
                    _logger?.LogError("RPC streaming response id mismatch. Expected {ExpectedId}, got {ActualId}", id, response.Id);
                    throw new InvalidOperationException($"Response id mismatch. Expected {id}, got {response.Id}.");
                }

                if (!string.IsNullOrEmpty(response.Error))
                {
                    _logger?.LogWarning("RPC streaming error ← id={Id}, method={Method}, error={Error}", id, rpcRequest.Method, response.Error);
                    throw new InvalidOperationException($"RPC error: {response.Error}");
                }

                if (response.Result.HasValue)
                {
                    var chunk = JsonSerializer.Deserialize<AnalysisChunk>(response.Result.Value.GetRawText());
                    if (chunk == null)
                    {
                        throw new InvalidOperationException("Deserialized null AnalysisChunk from streaming response.");
                    }

                    _logger?.LogTrace("RPC streaming chunk ← id={Id}, textLength={Length}, isComplete={IsComplete}", id, chunk.Text.Length, chunk.IsComplete);
                    yield return chunk;

                    if (chunk.IsComplete)
                        yield break;
                }
                else
                {
                    throw new InvalidOperationException("Streaming response missing result.");
                }
            }
        }
        finally
        {
            _callLock.Release();
        }
    }

    public async Task<IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
    {
        var result = await InvokeAsync<object?, List<ModelInfo>>("GetAvailableModels", null, cancellationToken).ConfigureAwait(false);
        return result ?? new List<ModelInfo>();
    }

    public async Task<bool> HealthCheckAsync(CancellationToken cancellationToken)
    {
        var result = await InvokeAsync<object?, bool>("HealthCheck", null, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private async Task<TResponse?> InvokeAsync<TRequest, TResponse>(string method, TRequest? payload, CancellationToken ct)
    {
        var id = Interlocked.Increment(ref _requestId).ToString();
        var request = new JsonRpcMessage
        {
            Id = id,
            Method = method,
            Payload = payload != null ? JsonSerializer.SerializeToElement(payload) : null
        };

        _logger?.LogDebug("RPC request → id={Id}, method={Method}", id, method);

        await _callLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            await WriteMessageAsync(request, ct).ConfigureAwait(false);

            var response = await ReadMessageAsync(ct).ConfigureAwait(false);

            if (response == null)
            {
                _logger?.LogError("RPC connection closed before response received. id={Id}, method={Method}", id, method);
                throw new InvalidOperationException("Connection closed before response received.");
            }

            if (response.Id != id)
            {
                _logger?.LogError("RPC response id mismatch. Expected {ExpectedId}, got {ActualId}", id, response.Id);
                throw new InvalidOperationException($"Response id mismatch. Expected {id}, got {response.Id}.");
            }

            if (!string.IsNullOrEmpty(response.Error))
            {
                _logger?.LogWarning("RPC error ← id={Id}, method={Method}, error={Error}", id, method, response.Error);
                throw new InvalidOperationException($"RPC error: {response.Error}");
            }

            _logger?.LogDebug("RPC response ← id={Id}, method={Method}", id, method);

            if (response.Result.HasValue)
                return JsonSerializer.Deserialize<TResponse>(response.Result.Value.GetRawText());

            return default;
        }
        finally
        {
            _callLock.Release();
        }
    }

    private async Task WriteMessageAsync(JsonRpcMessage message, CancellationToken ct)
    {
        var json = JsonSerializer.Serialize(message) + "\n";
        _logger?.LogTrace("RPC raw send: {Json}", json.TrimEnd());

        var bytes = Encoding.UTF8.GetBytes(json);
        await _stream.WriteAsync(bytes, 0, bytes.Length, ct).ConfigureAwait(false);
        await _stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private async Task<JsonRpcMessage?> ReadMessageAsync(CancellationToken ct)
    {
        // In .NET Standard 2.0 StreamReader.ReadLineAsync has no CancellationToken overload.
        // We read byte-by-byte directly from the stream so cancellation is honoured
        // and we avoid StreamReader buffering issues when abandoning a read.
        using var ms = new MemoryStream(256);
        var buffer = new byte[1];

        while (true)
        {
            int read;
            try
            {
                read = await _stream.ReadAsync(buffer, 0, 1, ct).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                _logger?.LogWarning("RPC stream disposed during read.");
                return null;
            }

            if (read == 0)
                return null;

            if (buffer[0] == (byte)'\n')
                break;

            ms.WriteByte(buffer[0]);
        }

        var line = Encoding.UTF8.GetString(ms.ToArray());
        _logger?.LogTrace("RPC raw receive: {Line}", line);
        return JsonSerializer.Deserialize<JsonRpcMessage>(line);
    }

    public void Dispose()
    {
        _callLock.Dispose();
        _stream.Dispose();
    }
}

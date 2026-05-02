using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;

namespace AdvDec.MailSage.Ipc.JsonRpc;

public class JsonRpcAiServer : IDisposable
{
    private readonly Stream _stream;
    private readonly IAiEngine _engine;

    public JsonRpcAiServer(Stream stream, IAiEngine engine)
    {
        _stream = stream ?? throw new ArgumentNullException(nameof(stream));
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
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

                var request = JsonSerializer.Deserialize<JsonRpcMessage>(line);
                if (request == null || string.IsNullOrEmpty(request.Method))
                    continue;

                _ = Task.Run(async () => await HandleRequestAsync(request, cancellationToken).ConfigureAwait(false), cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
            // expected
        }
    }

    private async Task HandleRequestAsync(JsonRpcMessage request, CancellationToken ct)
    {
        JsonRpcMessage response;
        try
        {
            object? result = request.Method switch
            {
                "Analyze" => await HandleAnalyzeAsync(request, ct).ConfigureAwait(false),
                "GetAvailableModels" => await _engine.GetAvailableModelsAsync(ct).ConfigureAwait(false),
                "HealthCheck" => await _engine.HealthCheckAsync(ct).ConfigureAwait(false),
                _ => throw new NotSupportedException($"Method '{request.Method}' is not supported.")
            };

            response = new JsonRpcMessage
            {
                Id = request.Id,
                Result = result != null ? JsonSerializer.SerializeToElement(result) : null
            };
        }
        catch (Exception ex)
        {
            response = new JsonRpcMessage
            {
                Id = request.Id,
                Error = ex.Message
            };
        }

        var json = JsonSerializer.Serialize(response) + "\n";
        var bytes = Encoding.UTF8.GetBytes(json);
        await _stream.WriteAsync(bytes, 0, bytes.Length, ct).ConfigureAwait(false);
        await _stream.FlushAsync(ct).ConfigureAwait(false);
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

    public void Dispose()
    {
        _stream.Dispose();
    }
}

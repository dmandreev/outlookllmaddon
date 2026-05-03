using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;
using LLama;
using LLama.Common;

namespace AdvDec.MailSage.AI.Core.Providers;

public class LlamaSharpProvider : ILanguageModel, IDisposable
{
    private readonly string _modelPath;
    private readonly int _contextSize;
    private readonly SemaphoreSlim _initSemaphore = new(1, 1);
    private LLamaWeights? _weights;
    private StatelessExecutor? _executor;
    private bool _disposed;

    public string ModelId { get; }

    public ModelCapabilities Capabilities { get; }

    public LlamaSharpProvider(string modelId, string modelPath, int contextSize = 4096)
    {
        ModelId = modelId ?? throw new ArgumentNullException(nameof(modelId));
        _modelPath = modelPath ?? throw new ArgumentNullException(nameof(modelPath));
        _contextSize = contextSize > 0 ? contextSize : throw new ArgumentOutOfRangeException(nameof(contextSize));

        Capabilities = new ModelCapabilities
        {
            MaxContextLength = contextSize,
            SupportsSystemPrompt = true,
            SupportsJsonMode = false
        };
    }

    public async Task<string> GenerateAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();
        await foreach (var chunk in GenerateStreamingAsync(prompt, maxTokens, cancellationToken).ConfigureAwait(false))
        {
            sb.Append(chunk);
        }

        return sb.ToString();
    }

    public async IAsyncEnumerable<string> GenerateStreamingAsync(
        string prompt,
        int maxTokens,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var executor = await InitializeAsync(cancellationToken).ConfigureAwait(false);

        var inferenceParams = new InferenceParams
        {
            MaxTokens = maxTokens,
            AntiPrompts = new List<string>()
        };

        await foreach (var chunk in executor.InferAsync(prompt, inferenceParams, cancellationToken).ConfigureAwait(false))
        {
            yield return chunk;
        }
    }

    private async Task<StatelessExecutor> InitializeAsync(CancellationToken cancellationToken)
    {
        if (_executor is not null)
        {
            return _executor;
        }

        await _initSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_executor is not null)
            {
                return _executor;
            }

            ObjectDisposedException.ThrowIf(_disposed, this);

            if (!File.Exists(_modelPath))
            {
                throw new FileNotFoundException(
                    $"LLama model file not found for '{ModelId}': {_modelPath}. " +
                    "Please download the model and ensure the path is correct.",
                    _modelPath);
            }

            var parameters = new ModelParams(_modelPath)
            {
                ContextSize = (uint)_contextSize,
                GpuLayerCount = 0
            };

            _weights = await LLamaWeights.LoadFromFileAsync(parameters).ConfigureAwait(false);
            _executor = new StatelessExecutor(_weights, parameters);

            return _executor;
        }
        finally
        {
            _initSemaphore.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _initSemaphore.Dispose();
        _weights?.Dispose();
        _weights = null;
        _executor = null;
    }
}

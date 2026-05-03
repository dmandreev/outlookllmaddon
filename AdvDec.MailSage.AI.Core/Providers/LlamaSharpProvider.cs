using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;

namespace AdvDec.MailSage.AI.Core.Providers;

public class LlamaSharpProvider : ILanguageModel
{
    private readonly string _modelPath;

    public string ModelId { get; }
    public ModelCapabilities Capabilities { get; }

    public LlamaSharpProvider(string modelId, string modelPath)
    {
        ModelId = modelId ?? throw new ArgumentNullException(nameof(modelId));
        _modelPath = modelPath ?? throw new ArgumentNullException(nameof(modelPath));
        Capabilities = new ModelCapabilities { MaxContextLength = 4096 };
        // TODO: Initialize LLamaWeights and Context on first use (lazy)
    }

    public Task<string> GenerateAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        // TODO: Implement LLamaSharp inference
        throw new NotImplementedException("LLamaSharp integration is not yet implemented.");
    }

    public IAsyncEnumerable<string> GenerateStreamingAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        // TODO: Implement LLamaSharp streaming inference
        throw new NotImplementedException("LLamaSharp streaming integration is not yet implemented.");
    }
}

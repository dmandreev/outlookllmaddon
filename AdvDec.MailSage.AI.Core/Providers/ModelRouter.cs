using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;

namespace AdvDec.MailSage.AI.Core.Providers;

public class ModelRouter : ILanguageModel
{
    private readonly Dictionary<string, ILanguageModel> _providers;
    private readonly string _defaultModelId;

    public string ModelId => "Router";
    public ModelCapabilities Capabilities => _providers[_defaultModelId].Capabilities;

    public ModelRouter(IEnumerable<ILanguageModel> providers, string defaultModelId)
    {
        _providers = providers.ToDictionary(p => p.ModelId, StringComparer.OrdinalIgnoreCase);
        _defaultModelId = defaultModelId;
    }

    public Task<string> GenerateAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        return GenerateAsync(prompt, maxTokens, _defaultModelId, cancellationToken);
    }

    public Task<string> GenerateAsync(string prompt, int maxTokens, string modelId, CancellationToken cancellationToken)
    {
        if (!_providers.TryGetValue(modelId, out var provider))
            throw new InvalidOperationException($"Model '{modelId}' is not registered.");

        return provider.GenerateAsync(prompt, maxTokens, cancellationToken);
    }

    public IAsyncEnumerable<string> GenerateStreamingAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        return GenerateStreamingAsync(prompt, maxTokens, _defaultModelId, cancellationToken);
    }

    public IAsyncEnumerable<string> GenerateStreamingAsync(
        string prompt,
        int maxTokens,
        string modelId,
        CancellationToken cancellationToken)
    {
        if (!_providers.TryGetValue(modelId, out var provider))
            throw new InvalidOperationException($"Model '{modelId}' is not registered.");

        return provider.GenerateStreamingAsync(prompt, maxTokens, cancellationToken);
    }

    public IReadOnlyList<string> GetAvailableModelIds() => _providers.Keys.ToList();

    public IReadOnlyCollection<ILanguageModel> GetAllModels() => _providers.Values.ToList();
}

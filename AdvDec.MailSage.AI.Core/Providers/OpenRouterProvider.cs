using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;

namespace AdvDec.MailSage.AI.Core.Providers;

public class OpenRouterProvider : ILanguageModel
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public string ModelId { get; }
    public ModelCapabilities Capabilities { get; }

    public OpenRouterProvider(string modelId, string apiKey, HttpClient? httpClient = null)
    {
        ModelId = modelId ?? throw new ArgumentNullException(nameof(modelId));
        _apiKey = apiKey ?? string.Empty;
        _httpClient = httpClient ?? new HttpClient
        {
            BaseAddress = new Uri("https://openrouter.ai/api/")
        };
        Capabilities = new ModelCapabilities { MaxContextLength = 128000, SupportsJsonMode = true };
    }

    public Task<string> GenerateAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        // TODO: Implement OpenRouter chat completions call
        return Task.FromException<string>(new NotImplementedException("OpenRouter integration is not yet implemented."));
    }

    public IAsyncEnumerable<string> GenerateStreamingAsync(string prompt, int maxTokens, CancellationToken cancellationToken)
    {
        // TODO: Implement OpenRouter streaming chat completions
        throw new NotImplementedException("OpenRouter streaming integration is not yet implemented.");
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;

namespace AdvDec.MailSage.AI.Core.Providers;

public class StubLanguageModel : ILanguageModel
{
    public string ModelId { get; }
    public ModelCapabilities Capabilities { get; }

    public StubLanguageModel(string modelId)
    {
        ModelId = modelId ?? throw new ArgumentNullException(nameof(modelId));
        Capabilities = new ModelCapabilities
        {
            MaxContextLength = 4096,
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
        var words = new[]
        {
            "This", "is", "a", "stub", "response", "from", "the", "**default**", "LlamaSharp", "model.",
            "It", "simulates", "*word-by-word*", "generation", "to", "mimic", "real", "*neural*", "network",
            "**token**", "streaming.", "Your", "email", "was", "received", "and", "processed", "*successfully.*"
        };

        int index = 0;
        int burstIndex = 0;
        var random = new Random();

        while (index < words.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int remaining = words.Length - index;

            // Alternate chunk sizes to mimic real LLM streaming bursts:
            // 3-4 words, pause, 5-7 words, pause, and so on.
            int minChunk = (burstIndex % 2 == 0) ? 3 : 5;
            int maxChunk = (burstIndex % 2 == 0) ? 4 : 7;
            int chunkSize = random.Next(minChunk, maxChunk + 1);
            if (chunkSize > remaining)
                chunkSize = remaining;

            var sb = new StringBuilder();
            if (index > 0)
                sb.Append(' ');
            for (int i = 0; i < chunkSize; i++)
            {
                if (i > 0)
                    sb.Append(' ');
                sb.Append(words[index + i]);
            }
            index += chunkSize;
            burstIndex++;

            yield return sb.ToString();

            // Simulate inference pause between bursts (150-400 ms)
            if (index < words.Length)
            {
                int pauseMs = 150 + random.Next(0, 251);
                await Task.Delay(pauseMs, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}

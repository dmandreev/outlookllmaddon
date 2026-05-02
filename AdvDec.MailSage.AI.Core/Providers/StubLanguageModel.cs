using System;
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
        var words = new[]
        {
            "This", "is", "a", "stub", "response", "from", "the", "default", "LlamaSharp", "model.",
            "It", "simulates", "word-by-word", "generation", "to", "mimic", "real", "neural", "network",
            "token", "streaming.", "Your", "email", "was", "received", "and", "processed", "successfully."
        };

        var sb = new StringBuilder();
        foreach (var word in words)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (sb.Length > 0)
                sb.Append(' ');
            sb.Append(word);

            // Simulate token generation delay (50–150 ms per word, varying)
            await Task.Delay(50 + (word.Length % 3) * 30, cancellationToken).ConfigureAwait(false);
        }

        return sb.ToString();
    }
}

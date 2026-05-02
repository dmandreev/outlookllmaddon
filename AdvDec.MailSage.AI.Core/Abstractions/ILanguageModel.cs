using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Models;

namespace AdvDec.MailSage.AI.Core.Abstractions;

public interface ILanguageModel
{
    string ModelId { get; }
    ModelCapabilities Capabilities { get; }
    Task<string> GenerateAsync(string prompt, int maxTokens, CancellationToken cancellationToken);
}

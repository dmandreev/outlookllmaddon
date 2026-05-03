using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;

namespace AdvDec.MailSage.Contracts.Ipc;

public interface IAiEngine
{
    Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken);

    IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(AnalysisRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken);

    Task<bool> HealthCheckAsync(CancellationToken cancellationToken);
}

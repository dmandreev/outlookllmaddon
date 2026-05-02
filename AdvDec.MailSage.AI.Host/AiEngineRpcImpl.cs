using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Prompts;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
using Microsoft.Extensions.Logging;

namespace AdvDec.MailSage.AI.Host;

public class AiEngineRpcImpl : IAiEngine
{
    private readonly ILanguageModel _model;
    private readonly ILogger<AiEngineRpcImpl> _logger;

    public AiEngineRpcImpl(ILanguageModel model, ILogger<AiEngineRpcImpl> logger)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            _logger.LogInformation("Analyzing email '{Subject}' with type {Type}", request.Email.Subject, request.Type);

            var prompt = AnalysisPromptBuilder.Build(request.Email, request.Type);
            var output = await _model.GenerateAsync(prompt, maxTokens: 1024, cancellationToken).ConfigureAwait(false);

            sw.Stop();
            return new AnalysisResult
            {
                Success = true,
                OutputText = output,
                Duration = sw.Elapsed,
                TokensUsed = 0 // TODO: estimate or get from model
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Analysis failed for email '{Subject}'", request.Email.Subject);
            return new AnalysisResult
            {
                Success = false,
                ErrorMessage = ex.Message,
                Duration = sw.Elapsed
            };
        }
    }

    public Task<IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
    {
        // TODO: expose actual registered models
        var models = new List<ModelInfo>
        {
            new() { Id = _model.ModelId, Name = _model.ModelId, Provider = "Default", IsLocal = true, IsAvailable = true }
        };
        return Task.FromResult<IReadOnlyList<ModelInfo>>(models);
    }

    public Task<bool> HealthCheckAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(true);
    }
}

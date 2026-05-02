using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Providers;
using AdvDec.MailSage.AI.Core.Prompts;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
using Microsoft.Extensions.Logging;

namespace AdvDec.MailSage.AI.Host;

public class AiEngineRpcImpl : IAiEngine
{
    private readonly ILanguageModel _model;
    private readonly IReadOnlyList<ModelInfo> _modelInfos;
    private readonly ILogger<AiEngineRpcImpl> _logger;

    public AiEngineRpcImpl(ILanguageModel model, IReadOnlyList<ModelInfo> modelInfos, ILogger<AiEngineRpcImpl> logger)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _modelInfos = modelInfos ?? throw new ArgumentNullException(nameof(modelInfos));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            _logger.LogInformation(
                "Analyzing email '{Subject}' (type={Type}, preferredModel={PreferredModel})",
                request.Email.Subject, request.Type, request.PreferredModel ?? "(default)");

            _logger.LogTrace("Building prompt for email '{Subject}' (type={Type})", request.Email.Subject, request.Type);
            var prompt = AnalysisPromptBuilder.Build(request.Email, request.Type);
            _logger.LogTrace("Prompt built (length={PromptLength} chars)", prompt.Length);

            string output;

            if (_model is ModelRouter router && !string.IsNullOrEmpty(request.PreferredModel))
            {
                _logger.LogDebug("Routing to specific model: {ModelId}", request.PreferredModel);
                _logger.LogTrace("Calling router.GenerateAsync (maxTokens={MaxTokens})", 1024);
                output = await router.GenerateAsync(prompt, maxTokens: 1024, request.PreferredModel, cancellationToken).ConfigureAwait(false);
            }
            else
            {
                _logger.LogDebug("Using default model: {ModelId}", _model.ModelId);
                _logger.LogTrace("Calling model.GenerateAsync (maxTokens={MaxTokens})", 1024);
                output = await _model.GenerateAsync(prompt, maxTokens: 1024, cancellationToken).ConfigureAwait(false);
            }

            _logger.LogTrace("Model generated output (length={OutputLength} chars)", output.Length);

            sw.Stop();
            _logger.LogInformation(
                "Analysis completed in {DurationMs}ms (model={ModelId}, outputLength={Length})",
                sw.ElapsedMilliseconds, request.PreferredModel ?? _model.ModelId, output.Length);

            return new AnalysisResult
            {
                Success = true,
                OutputText = output,
                Duration = sw.Elapsed,
                TokensUsed = 0
            };
        }
        catch (OperationCanceledException)
        {
            sw.Stop();
            _logger.LogDebug("Analysis operation cancelled after {DurationMs}ms", sw.ElapsedMilliseconds);
            _logger.LogWarning("Analysis was cancelled after {DurationMs}ms", sw.ElapsedMilliseconds);
            throw;
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogDebug(ex, "Analysis failed after {DurationMs}ms. Exception type: {ExceptionType}", sw.ElapsedMilliseconds, ex.GetType().Name);
            _logger.LogError(ex, "Analysis failed for email '{Subject}' after {DurationMs}ms", request.Email.Subject, sw.ElapsedMilliseconds);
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
        _logger.LogInformation("Returning {Count} available models", _modelInfos.Count);
        _logger.LogTrace("Enumerating model metadata...");
        foreach (var model in _modelInfos)
        {
            _logger.LogDebug("Model: {ModelId} ({Name}, Provider={Provider}, Available={IsAvailable})",
                model.Id, model.Name, model.Provider, model.IsAvailable);
        }
        _logger.LogTrace("Finished enumerating models.");

        return Task.FromResult<IReadOnlyList<ModelInfo>>(_modelInfos);
    }

    public Task<bool> HealthCheckAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Health check requested");
        _logger.LogTrace("Health check returning true immediately.");
        return Task.FromResult(true);
    }
}

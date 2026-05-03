using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Providers;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

namespace AdvDec.MailSage.AI.Host;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(args);

        builder.Logging.ClearProviders();
        builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
        builder.Logging.AddSimpleConsole(options =>
        {
            options.ColorBehavior = LoggerColorBehavior.Enabled;
            options.SingleLine = true;
            options.TimestampFormat = "[HH:mm:ss] ";
        });

        var aiSettings = builder.Configuration.GetSection("AiSettings").Get<AiSettings>() ?? new AiSettings();

        var sharedHttpClient = new HttpClient { BaseAddress = new Uri("https://openrouter.ai/api/") };

        var logger = builder.Services.BuildServiceProvider().GetRequiredService<ILogger<Program>>();

        var models = new List<ILanguageModel>();
        var modelInfos = new List<ModelInfo>();

        // Always register stub as a safe fallback
        var stubModel = new StubLanguageModel("stub-llama");
        models.Add(stubModel);
        modelInfos.Add(new ModelInfo
        {
            Id = stubModel.ModelId,
            Name = "Stub Llama (Demo)",
            Provider = "LlamaSharp",
            IsLocal = true,
            IsAvailable = true
        });
        logger.LogDebug("Registered stub model: {ModelId}", stubModel.ModelId);

        foreach (var entry in aiSettings.Models)
        {
            if (string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Type))
            {
                logger.LogWarning("Skipping invalid model entry (missing Id or Type)");
                continue;
            }

            switch (entry.Type.ToLowerInvariant())
            {
                case "llama":
                {
                    var path = entry.Path ?? string.Empty;
                    var provider = new LlamaSharpProvider(entry.Id, path, entry.ContextSize);
                    models.Add(provider);
                    modelInfos.Add(new ModelInfo
                    {
                        Id = entry.Id,
                        Name = entry.Id,
                        Provider = "LlamaSharp",
                        IsLocal = true,
                        IsAvailable = File.Exists(path)
                    });
                    logger.LogDebug(
                        "Registered LlamaSharp model: {ModelId} (path={Path}, exists={Exists})",
                        entry.Id, path, File.Exists(path));
                    break;
                }

                case "openrouter":
                {
                    var apiKey = entry.ApiKey ?? string.Empty;
                    var provider = new OpenRouterProvider(entry.Id, apiKey, sharedHttpClient);
                    models.Add(provider);
                    modelInfos.Add(new ModelInfo
                    {
                        Id = entry.Id,
                        Name = entry.ModelId ?? entry.Id,
                        Provider = "OpenRouter",
                        IsLocal = false,
                        IsAvailable = !string.IsNullOrEmpty(apiKey) && apiKey != "${OPENROUTER_API_KEY}"
                    });
                    logger.LogDebug("Registered OpenRouter model: {ModelId}", entry.Id);
                    break;
                }

                default:
                    logger.LogWarning("Unknown model type '{Type}' for model '{Id}'. Skipping.", entry.Type, entry.Id);
                    break;
            }
        }

        var defaultModelId = aiSettings.DefaultModel;
        if (!models.Exists(m => m.ModelId.Equals(defaultModelId, StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogWarning(
                "Default model '{DefaultModel}' not found among registered models. Falling back to '{Fallback}'.",
                defaultModelId, stubModel.ModelId);
            defaultModelId = stubModel.ModelId;
        }

        var router = new ModelRouter(models, defaultModelId);
        logger.LogInformation(
            "AI Host configured with {Count} models. Default: {DefaultModelId}",
            router.GetAvailableModelIds().Count, router.ModelId);

        builder.Services.AddSingleton(router);
        builder.Services.AddSingleton<IAiEngine>(sp => new AiEngineRpcImpl(
            sp.GetRequiredService<ModelRouter>(),
            modelInfos,
            sp.GetRequiredService<ILogger<AiEngineRpcImpl>>()));
        builder.Services.AddHostedService<HostService>();

        var host = builder.Build();
        await host.RunAsync().ConfigureAwait(false);
    }
}

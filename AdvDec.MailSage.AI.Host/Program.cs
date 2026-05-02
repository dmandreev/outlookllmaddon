using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Providers;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Ipc;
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

        // Configure AI models
        var sharedHttpClient = new HttpClient { BaseAddress = new Uri("https://openrouter.ai/api/") };

        var stubModel = new StubLanguageModel("stub-llama");
        var llamaModel = new LlamaSharpProvider("qwen2.5-3b", @"C:\Models\qwen2.5-3b-instruct-q4_0.gguf");
        var openRouterGpt4o = new OpenRouterProvider("openrouter-gpt4o", "not-set", sharedHttpClient);
        var openRouterClaude = new OpenRouterProvider("openrouter-claude-sonnet", "not-set", sharedHttpClient);

        var router = new ModelRouter(new ILanguageModel[] { stubModel, llamaModel, openRouterGpt4o, openRouterClaude }, "stub-llama");

        var modelInfos = new List<ModelInfo>
        {
            new() { Id = "stub-llama", Name = "Stub Llama (Demo)", Provider = "LlamaSharp", IsLocal = true, IsAvailable = true },
            new() { Id = "qwen2.5-3b", Name = "Qwen 2.5 3B", Provider = "LlamaSharp", IsLocal = true, IsAvailable = File.Exists(@"C:\Models\qwen2.5-3b-instruct-q4_0.gguf") },
            new() { Id = "openrouter-gpt4o", Name = "OpenAI GPT-4o", Provider = "OpenRouter", IsLocal = false, IsAvailable = false },
            new() { Id = "openrouter-claude-sonnet", Name = "Anthropic Claude 3.5 Sonnet", Provider = "OpenRouter", IsLocal = false, IsAvailable = false }
        };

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

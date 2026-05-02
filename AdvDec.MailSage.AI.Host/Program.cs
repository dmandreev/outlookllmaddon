using System;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Providers;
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

        // TODO: Replace with configuration-driven provider initialization
        builder.Services.AddSingleton<ILanguageModel>(sp =>
        {
            // Placeholder: will be wired to real providers via config
            return new ModelRouter(
                new[] { new LlamaSharpProvider("placeholder", "C:\\Models\\placeholder.gguf") },
                "placeholder");
        });

        builder.Services.AddSingleton<IAiEngine, AiEngineRpcImpl>();
        builder.Services.AddHostedService<HostService>();

        var host = builder.Build();
        await host.RunAsync().ConfigureAwait(false);
    }
}

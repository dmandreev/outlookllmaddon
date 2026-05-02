using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Enums;
using AdvDec.MailSage.Contracts.Ipc;
using AdvDec.MailSage.Ipc.JsonRpc;
using Xunit;

namespace AdvDec.MailSage.Tests.Integration.Ipc;

public class NamedPipeIntegrationTests
{
    [Fact]
    public async Task JsonRpcClientServer_HealthCheck_ReturnsTrue()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var mockEngine = new MockAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, mockEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        using var client = new JsonRpcAiClient(clientPipe);
        var result = await client.HealthCheckAsync(cts.Token);

        Assert.True(result);

        // Graceful teardown: dispose both ends to break server's ReadLineAsync
        clientPipe.Dispose();
        serverPipe.Dispose();
        await Task.WhenAny(serverTask, Task.Delay(2000));
    }

    [Fact]
    public async Task JsonRpcClientServer_Analyze_ReturnsResult()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var mockEngine = new MockAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, mockEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        using var client = new JsonRpcAiClient(clientPipe);
        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Integration Test", PlainTextBody = "Hello" },
            Type = AnalysisType.Summary
        };

        var result = await client.AnalyzeAsync(request, cts.Token);

        Assert.True(result.Success);
        Assert.Contains("mock", result.OutputText);

        // Graceful teardown
        clientPipe.Dispose();
        serverPipe.Dispose();
        await Task.WhenAny(serverTask, Task.Delay(2000));
    }

    private class MockAiEngine : IAiEngine
    {
        public Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AnalysisResult
            {
                Success = true,
                OutputText = "mock analysis result"
            });
        }

        public Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<System.Collections.Generic.IReadOnlyList<ModelInfo>>(
                new[] { new ModelInfo { Id = "mock", Name = "Mock Model" } });
        }

        public Task<bool> HealthCheckAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    [Fact]
    public async Task JsonRpcClientServer_GetAvailableModels_ReturnsModels()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var mockEngine = new MockAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, mockEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        using var client = new JsonRpcAiClient(clientPipe);
        var models = await client.GetAvailableModelsAsync(cts.Token);

        Assert.Single(models);
        Assert.Equal("mock", models[0].Id);

        clientPipe.Dispose();
        serverPipe.Dispose();
        await Task.WhenAny(serverTask, Task.Delay(2000));
    }

    [Fact]
    public async Task JsonRpcClientServer_Analyze_ServerError_ReturnsError()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var errorEngine = new ErrorAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, errorEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        using var client = new JsonRpcAiClient(clientPipe);
        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Error Test", PlainTextBody = "Hello" },
            Type = AnalysisType.Summary
        };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => client.AnalyzeAsync(request, cts.Token));

        Assert.Contains("simulated error", ex.Message);

        clientPipe.Dispose();
        serverPipe.Dispose();
        await Task.WhenAny(serverTask, Task.Delay(2000));
    }

    [Fact]
    public async Task JsonRpcClientServer_UnsupportedMethod_ReturnsError()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var mockEngine = new MockAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, mockEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        var json = "{\"id\":\"99\",\"method\":\"UnsupportedMethod\"}\n";
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);
        await clientPipe.WriteAsync(bytes, 0, bytes.Length, cts.Token);
        await clientPipe.FlushAsync(cts.Token);

        using var reader = new System.IO.StreamReader(clientPipe, System.Text.Encoding.UTF8, true, 1024, leaveOpen: true);
        var line = await reader.ReadLineAsync();
        Assert.NotNull(line);
        using var doc = System.Text.Json.JsonDocument.Parse(line);
        var root = doc.RootElement;
        Assert.Equal("99", root.GetProperty("id").GetString());
        var error = root.GetProperty("error").GetString();
        Assert.Contains("UnsupportedMethod", error);

        clientPipe.Dispose();
        serverPipe.Dispose();
        await Task.WhenAny(serverTask, Task.Delay(2000));
    }

    private class ErrorAiEngine : IAiEngine
    {
        public Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
            => throw new InvalidOperationException("simulated error");

        public Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
            => throw new InvalidOperationException("simulated error");

        public Task<bool> HealthCheckAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }
}

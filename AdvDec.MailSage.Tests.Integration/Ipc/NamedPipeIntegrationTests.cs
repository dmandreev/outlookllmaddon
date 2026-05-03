using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Runtime.CompilerServices;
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

    [Fact]
    public async Task JsonRpcClientServer_AnalyzeStreaming_ReturnsChunks()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var streamingEngine = new MockStreamingAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, streamingEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        using var client = new JsonRpcAiClient(clientPipe);
        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Streaming Test", PlainTextBody = "Hello" },
            Type = AnalysisType.Summary
        };

        var chunks = new List<AnalysisChunk>();
        await foreach (var chunk in client.AnalyzeStreamingAsync(request, cts.Token))
        {
            chunks.Add(chunk);
        }

        Assert.Equal(3, chunks.Count);
        Assert.Equal("chunk1", chunks[0].Text);
        Assert.False(chunks[0].IsComplete);
        Assert.Equal("chunk2", chunks[1].Text);
        Assert.False(chunks[1].IsComplete);
        Assert.True(chunks[2].IsComplete);

        // Graceful teardown
        clientPipe.Dispose();
        serverPipe.Dispose();
        await Task.WhenAny(serverTask, Task.Delay(2000));
    }

    [Fact]
    public async Task JsonRpcClientServer_AnalyzeStreaming_Cancellation_StopsStream()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var pipeName = $"TestPipe_{Guid.NewGuid():N}";

        using var serverPipe = new NamedPipeServerStream(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var slowEngine = new MockSlowStreamingAiEngine();
        var rpcServer = new JsonRpcAiServer(serverPipe, slowEngine);

        using var clientPipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        var connectTask = clientPipe.ConnectAsync(5000, cts.Token);
        await serverPipe.WaitForConnectionAsync(cts.Token);
        await connectTask;

        var serverTask = Task.Run(async () => await rpcServer.RunAsync(cts.Token));

        using var client = new JsonRpcAiClient(clientPipe);
        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Cancel Test", PlainTextBody = "Hello" },
            Type = AnalysisType.Summary
        };

        using var requestCts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in client.AnalyzeStreamingAsync(request, requestCts.Token))
            {
            }
        });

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

        public IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(AnalysisRequest request, CancellationToken cancellationToken)
        {
            return ToAsyncEnumerable(
                new AnalysisChunk { Text = "mock analysis result" },
                new AnalysisChunk { IsComplete = true });
        }

        public Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<System.Collections.Generic.IReadOnlyList<ModelInfo>>(
                new[] { new ModelInfo { Id = "mock", Name = "Mock Model" } });
        }

        public Task<bool> HealthCheckAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private class MockStreamingAiEngine : IAiEngine
    {
        public Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AnalysisResult
            {
                Success = true,
                OutputText = "mock analysis result"
            });
        }

        public async IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(
            AnalysisRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await Task.Yield();
            yield return new AnalysisChunk { Text = "chunk1" };
            yield return new AnalysisChunk { Text = "chunk2" };
            yield return new AnalysisChunk { IsComplete = true };
        }

        public Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult<System.Collections.Generic.IReadOnlyList<ModelInfo>>(
                new[] { new ModelInfo { Id = "mock", Name = "Mock Model" } });
        }

        public Task<bool> HealthCheckAsync(CancellationToken cancellationToken) => Task.FromResult(true);
    }

    private class MockSlowStreamingAiEngine : IAiEngine
    {
        public Task<AnalysisResult> AnalyzeAsync(AnalysisRequest request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new AnalysisResult
            {
                Success = true,
                OutputText = "mock analysis result"
            });
        }

        public async IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(
            AnalysisRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            yield return new AnalysisChunk { Text = "slow1" };
            await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
            yield return new AnalysisChunk { Text = "slow2" };
            yield return new AnalysisChunk { IsComplete = true };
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

        public IAsyncEnumerable<AnalysisChunk> AnalyzeStreamingAsync(AnalysisRequest request, CancellationToken cancellationToken)
            => throw new InvalidOperationException("simulated error");

        public Task<System.Collections.Generic.IReadOnlyList<ModelInfo>> GetAvailableModelsAsync(CancellationToken cancellationToken)
            => throw new InvalidOperationException("simulated error");

        public Task<bool> HealthCheckAsync(CancellationToken cancellationToken) => Task.FromResult(false);
    }

    private static async IAsyncEnumerable<T> ToAsyncEnumerable<T>(params T[] items)
    {
        await Task.Yield();
        foreach (var item in items)
            yield return item;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Providers;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Providers;

public class StubLanguageModelTests
{
    [Fact]
    public void Constructor_NullModelId_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new StubLanguageModel(null!));
    }

    [Fact]
    public async Task GenerateAsync_ReturnsExpectedStubText()
    {
        var model = new StubLanguageModel("stub");
        var result = await model.GenerateAsync("any prompt", 100, CancellationToken.None);
        Assert.Contains("stub response", result);
        Assert.Contains("LlamaSharp", result);
    }

    [Fact]
    public async Task GenerateAsync_RespectsCancellationToken()
    {
        var model = new StubLanguageModel("stub");
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => model.GenerateAsync("prompt", 100, cts.Token));
    }

    [Fact]
    public void Capabilities_AreSetCorrectly()
    {
        var model = new StubLanguageModel("stub");
        Assert.Equal(4096, model.Capabilities.MaxContextLength);
        Assert.True(model.Capabilities.SupportsSystemPrompt);
        Assert.False(model.Capabilities.SupportsJsonMode);
    }

    [Fact]
    public async Task GenerateStreamingAsync_YieldsChunks()
    {
        var model = new StubLanguageModel("stub");
        var chunks = new List<string>();

        await foreach (var chunk in model.GenerateStreamingAsync("prompt", 100, CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        Assert.True(chunks.Count > 1, "Expected multiple chunks from streaming stub.");
        var fullText = string.Join(" ", chunks);
        Assert.Contains("stub response", fullText);
        Assert.Contains("LlamaSharp", fullText);
    }

    [Fact]
    public async Task GenerateStreamingAsync_RespectsCancellationToken()
    {
        var model = new StubLanguageModel("stub");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in model.GenerateStreamingAsync("prompt", 100, cts.Token))
            {
                // Should never get here
            }
        });
    }

    [Fact]
    public async Task GenerateAsync_ReturnsConcatenatedStreamingOutput()
    {
        var model = new StubLanguageModel("stub");

        var streamingChunks = new List<string>();
        await foreach (var chunk in model.GenerateStreamingAsync("prompt", 100, CancellationToken.None))
        {
            streamingChunks.Add(chunk);
        }

        var streamingText = string.Concat(streamingChunks);
        var asyncText = await model.GenerateAsync("prompt", 100, CancellationToken.None);

        Assert.Equal(streamingText, asyncText);
    }
}

using System;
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
}

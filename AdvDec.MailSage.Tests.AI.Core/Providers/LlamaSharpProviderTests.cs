using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Providers;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Providers;

public class LlamaSharpProviderTests
{
    [Fact]
    public void Constructor_NullModelId_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new LlamaSharpProvider(null!, "path"));
    }

    [Fact]
    public void Constructor_NullModelPath_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new LlamaSharpProvider("id", null!));
    }

    [Fact]
    public void Constructor_InvalidContextSize_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LlamaSharpProvider("id", "path", 0));
    }

    [Fact]
    public void Capabilities_HasExpectedDefaults()
    {
        var provider = new LlamaSharpProvider("id", "path");
        Assert.Equal(4096, provider.Capabilities.MaxContextLength);
        Assert.True(provider.Capabilities.SupportsSystemPrompt);
        Assert.False(provider.Capabilities.SupportsJsonMode);
    }

    [Fact]
    public void Capabilities_ReflectsCustomContextSize()
    {
        var provider = new LlamaSharpProvider("id", "path", 8192);
        Assert.Equal(8192, provider.Capabilities.MaxContextLength);
    }

    [Fact]
    public async Task GenerateAsync_WhenModelMissing_ThrowsFileNotFoundException()
    {
        var provider = new LlamaSharpProvider("id", "path");
        var ex = await Assert.ThrowsAsync<FileNotFoundException>(
            () => provider.GenerateAsync("prompt", 100, CancellationToken.None));
        Assert.Contains("path", ex.FileName);
    }

    [Fact]
    public async Task GenerateStreamingAsync_WhenModelMissing_ThrowsFileNotFoundException()
    {
        var provider = new LlamaSharpProvider("id", "path");
        var ex = await Assert.ThrowsAsync<FileNotFoundException>(async () =>
        {
            await foreach (var _ in provider.GenerateStreamingAsync("prompt", 100, CancellationToken.None))
            {
            }
        });
        Assert.Contains("path", ex.FileName);
    }

    [Fact]
    public void Dispose_DoesNotThrow()
    {
        var provider = new LlamaSharpProvider("id", "path");
        provider.Dispose();
        provider.Dispose(); // idempotent
    }

    [Fact]
    public async Task GenerateAsync_AfterDispose_ThrowsObjectDisposedException()
    {
        var provider = new LlamaSharpProvider("id", "path");
        provider.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => provider.GenerateAsync("prompt", 100, CancellationToken.None));
    }
}

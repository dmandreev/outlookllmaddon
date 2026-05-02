using System;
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
    public void Capabilities_HasExpectedDefaults()
    {
        var provider = new LlamaSharpProvider("id", "path");
        Assert.Equal(4096, provider.Capabilities.MaxContextLength);
    }

    [Fact]
    public async Task GenerateAsync_ThrowsNotImplementedException()
    {
        var provider = new LlamaSharpProvider("id", "path");
        await Assert.ThrowsAsync<NotImplementedException>(
            () => provider.GenerateAsync("prompt", 100, CancellationToken.None));
    }
}

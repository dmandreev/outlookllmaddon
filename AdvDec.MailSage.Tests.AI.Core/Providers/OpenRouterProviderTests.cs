using System;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Providers;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Providers;

public class OpenRouterProviderTests
{
    [Fact]
    public void Constructor_NullModelId_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new OpenRouterProvider(null!, "key"));
    }

    [Fact]
    public void Capabilities_HasExpectedDefaults()
    {
        var provider = new OpenRouterProvider("id", "key");
        Assert.Equal(128000, provider.Capabilities.MaxContextLength);
        Assert.True(provider.Capabilities.SupportsJsonMode);
    }

    [Fact]
    public async Task GenerateAsync_ThrowsNotImplementedException()
    {
        var provider = new OpenRouterProvider("id", "key");
        await Assert.ThrowsAsync<NotImplementedException>(
            () => provider.GenerateAsync("prompt", 100, CancellationToken.None));
    }
}

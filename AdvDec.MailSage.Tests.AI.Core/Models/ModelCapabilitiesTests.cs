using AdvDec.MailSage.AI.Core.Models;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Models;

public class ModelCapabilitiesTests
{
    [Fact]
    public void DefaultValues_AreCorrect()
    {
        var caps = new ModelCapabilities();
        Assert.Equal(0, caps.MaxContextLength);
        Assert.True(caps.SupportsSystemPrompt);
        Assert.False(caps.SupportsJsonMode);
    }
}

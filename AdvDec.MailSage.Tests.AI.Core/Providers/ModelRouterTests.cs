using System;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;
using AdvDec.MailSage.AI.Core.Providers;
using Moq;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Providers;

public class ModelRouterTests
{
    [Fact]
    public void Constructor_WithDuplicateModelId_Throws()
    {
        var model = new Mock<ILanguageModel>();
        model.SetupGet(m => m.ModelId).Returns("dup");

        Assert.Throws<ArgumentException>(() => new ModelRouter(new[] { model.Object, model.Object }, "dup"));
    }

    [Fact]
    public void GetAvailableModelIds_ReturnsRegisteredIds()
    {
        var a = CreateMockModel("a");
        var b = CreateMockModel("b");
        var router = new ModelRouter(new[] { a, b }, "a");

        var ids = router.GetAvailableModelIds();

        Assert.Contains("a", ids);
        Assert.Contains("b", ids);
    }

    [Fact]
    public async Task GenerateAsync_WithUnknownModel_Throws()
    {
        var router = new ModelRouter(new[] { CreateMockModel("known") }, "known");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => router.GenerateAsync("prompt", 100, "unknown", CancellationToken.None));
    }

    private static ILanguageModel CreateMockModel(string id)
    {
        var mock = new Mock<ILanguageModel>();
        mock.SetupGet(m => m.ModelId).Returns(id);
        mock.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        return mock.Object;
    }
}

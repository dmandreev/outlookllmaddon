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

    [Fact]
    public async Task GenerateAsync_RoutesToSpecificModel()
    {
        var mockA = new Mock<ILanguageModel>();
        mockA.SetupGet(m => m.ModelId).Returns("a");
        mockA.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mockA.Setup(m => m.GenerateAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync("from-a");

        var mockB = new Mock<ILanguageModel>();
        mockB.SetupGet(m => m.ModelId).Returns("b");
        mockB.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mockB.Setup(m => m.GenerateAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .ReturnsAsync("from-b");

        var router = new ModelRouter(new[] { mockA.Object, mockB.Object }, "a");

        var result = await router.GenerateAsync("prompt", 100, "b", CancellationToken.None);

        Assert.Equal("from-b", result);
        mockA.Verify(m => m.GenerateAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GenerateAsync_NoModelId_UsesDefault()
    {
        var mock = new Mock<ILanguageModel>();
        mock.SetupGet(m => m.ModelId).Returns("default");
        mock.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mock.Setup(m => m.GenerateAsync("prompt", 100, CancellationToken.None)).ReturnsAsync("default-result");

        var router = new ModelRouter(new[] { mock.Object }, "default");

        var result = await router.GenerateAsync("prompt", 100, CancellationToken.None);

        Assert.Equal("default-result", result);
    }

    [Fact]
    public void Capabilities_ReturnsDefaultModelCapabilities()
    {
        var capA = new ModelCapabilities { MaxContextLength = 1024 };
        var capB = new ModelCapabilities { MaxContextLength = 2048 };
        var mockA = new Mock<ILanguageModel>();
        mockA.SetupGet(m => m.ModelId).Returns("a");
        mockA.SetupGet(m => m.Capabilities).Returns(capA);
        var mockB = new Mock<ILanguageModel>();
        mockB.SetupGet(m => m.ModelId).Returns("b");
        mockB.SetupGet(m => m.Capabilities).Returns(capB);

        var router = new ModelRouter(new[] { mockA.Object, mockB.Object }, "b");

        Assert.Same(capB, router.Capabilities);
    }

    [Fact]
    public void GetAllModels_ReturnsAllRegisteredModels()
    {
        var a = CreateMockModel("a");
        var b = CreateMockModel("b");
        var router = new ModelRouter(new[] { a, b }, "a");

        var all = router.GetAllModels();

        Assert.Equal(2, all.Count);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AdvDec.MailSage.AI.Core.Abstractions;
using AdvDec.MailSage.AI.Core.Models;
using AdvDec.MailSage.AI.Core.Providers;
using AdvDec.MailSage.AI.Host;
using AdvDec.MailSage.Contracts.Dto;
using AdvDec.MailSage.Contracts.Enums;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace AdvDec.MailSage.Tests.AI.Core.Host;

public class AiEngineRpcImplTests
{
    [Fact]
    public async Task AnalyzeAsync_Success_ReturnsResultWithOutput()
    {
        var mockModel = new Mock<ILanguageModel>();
        mockModel.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                 .Returns(ToAsyncEnumerable("analysis output"));
        var modelInfos = new List<ModelInfo> { new() { Id = "model", Name = "Model" } };
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary
        };

        var result = await impl.AnalyzeAsync(request, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("analysis output", result.OutputText);
        Assert.Equal(0, result.TokensUsed);
        Assert.True(result.Duration >= TimeSpan.Zero);
    }

    [Fact]
    public async Task AnalyzeAsync_WithPreferredModel_RoutesToRouter()
    {
        var mockA = new Mock<ILanguageModel>();
        mockA.SetupGet(m => m.ModelId).Returns("a");
        mockA.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mockA.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .Returns(ToAsyncEnumerable("from-a"));

        var mockB = new Mock<ILanguageModel>();
        mockB.SetupGet(m => m.ModelId).Returns("b");
        mockB.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mockB.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .Returns(ToAsyncEnumerable("from-b"));

        var router = new ModelRouter(new[] { mockA.Object, mockB.Object }, "a");
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(router, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary,
            PreferredModel = "b"
        };

        var result = await impl.AnalyzeAsync(request, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal("from-b", result.OutputText);
    }

    [Fact]
    public async Task AnalyzeAsync_ModelThrows_ReturnsFailureResult()
    {
        var mockModel = new Mock<ILanguageModel>();
        mockModel.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                 .Throws(new InvalidOperationException("model error"));
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary
        };

        var result = await impl.AnalyzeAsync(request, CancellationToken.None);

        Assert.False(result.Success);
        Assert.Equal("model error", result.ErrorMessage);
        Assert.True(result.Duration >= TimeSpan.Zero);
    }

    [Fact]
    public async Task AnalyzeAsync_Cancellation_PropagatesOperationCanceled()
    {
        var mockModel = new Mock<ILanguageModel>();
        mockModel.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                 .Throws(new OperationCanceledException());
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary
        };

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => impl.AnalyzeAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task AnalyzeStreamingAsync_YieldsChunksThenComplete()
    {
        var mockModel = new Mock<ILanguageModel>();
        mockModel.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                 .Returns(ToAsyncEnumerable("Hello ", "world"));
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary
        };

        var chunks = new List<AnalysisChunk>();
        await foreach (var chunk in impl.AnalyzeStreamingAsync(request, CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        Assert.Equal(3, chunks.Count);
        Assert.Equal("Hello ", chunks[0].Text);
        Assert.False(chunks[0].IsComplete);
        Assert.Equal("world", chunks[1].Text);
        Assert.False(chunks[1].IsComplete);
        Assert.True(chunks[2].IsComplete);
    }

    [Fact]
    public async Task AnalyzeStreamingAsync_WithPreferredModel_RoutesToRouter()
    {
        var mockA = new Mock<ILanguageModel>();
        mockA.SetupGet(m => m.ModelId).Returns("a");
        mockA.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mockA.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .Returns(ToAsyncEnumerable("from-a"));

        var mockB = new Mock<ILanguageModel>();
        mockB.SetupGet(m => m.ModelId).Returns("b");
        mockB.SetupGet(m => m.Capabilities).Returns(new ModelCapabilities());
        mockB.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
             .Returns(ToAsyncEnumerable("from-b"));

        var router = new ModelRouter(new[] { mockA.Object, mockB.Object }, "a");
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(router, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary,
            PreferredModel = "b"
        };

        var chunks = new List<AnalysisChunk>();
        await foreach (var chunk in impl.AnalyzeStreamingAsync(request, CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        Assert.True(chunks.Last().IsComplete);
        var text = string.Concat(chunks.Where(c => !c.IsComplete).Select(c => c.Text));
        Assert.Equal("from-b", text);
    }

    [Fact]
    public async Task AnalyzeStreamingAsync_ModelThrows_ReturnsErrorChunk()
    {
        var mockModel = new Mock<ILanguageModel>();
        mockModel.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                 .Throws(new InvalidOperationException("streaming model error"));
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary
        };

        var chunks = new List<AnalysisChunk>();
        await foreach (var chunk in impl.AnalyzeStreamingAsync(request, CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        var lastChunk = chunks.Last();
        Assert.True(lastChunk.IsComplete);
        Assert.Equal("streaming model error", lastChunk.ErrorMessage);
    }

    [Fact]
    public async Task AnalyzeStreamingAsync_Cancellation_PropagatesOperationCanceled()
    {
        var mockModel = new Mock<ILanguageModel>();
        mockModel.Setup(m => m.GenerateStreamingAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                 .Throws(new OperationCanceledException());
        var modelInfos = new List<ModelInfo>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var request = new AnalysisRequest
        {
            Email = new EmailMessageDto { Subject = "Test", PlainTextBody = "Body" },
            Type = AnalysisType.Summary
        };

        await Assert.ThrowsAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in impl.AnalyzeStreamingAsync(request, CancellationToken.None))
            {
            }
        });
    }

    [Fact]
    public async Task GetAvailableModelsAsync_ReturnsModelInfos()
    {
        var mockModel = new Mock<ILanguageModel>();
        var modelInfos = new List<ModelInfo>
        {
            new() { Id = "m1", Name = "Model 1" },
            new() { Id = "m2", Name = "Model 2" }
        };
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, modelInfos, logger);

        var result = await impl.GetAvailableModelsAsync(CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal("m1", result[0].Id);
        Assert.Equal("m2", result[1].Id);
    }

    [Fact]
    public async Task HealthCheckAsync_ReturnsTrue()
    {
        var mockModel = new Mock<ILanguageModel>();
        var logger = new Mock<ILogger<AiEngineRpcImpl>>().Object;
        var impl = new AiEngineRpcImpl(mockModel.Object, new List<ModelInfo>(), logger);

        var result = await impl.HealthCheckAsync(CancellationToken.None);

        Assert.True(result);
    }

    [Fact]
    public void Constructor_NullModel_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new AiEngineRpcImpl(null!, new List<ModelInfo>(), new Mock<ILogger<AiEngineRpcImpl>>().Object));
    }

    [Fact]
    public void Constructor_NullModelInfos_ThrowsArgumentNullException()
    {
        var mockModel = new Mock<ILanguageModel>();
        Assert.Throws<ArgumentNullException>(() => new AiEngineRpcImpl(mockModel.Object, null!, new Mock<ILogger<AiEngineRpcImpl>>().Object));
    }

    [Fact]
    public void Constructor_NullLogger_ThrowsArgumentNullException()
    {
        var mockModel = new Mock<ILanguageModel>();
        Assert.Throws<ArgumentNullException>(() => new AiEngineRpcImpl(mockModel.Object, new List<ModelInfo>(), null!));
    }

    private static async IAsyncEnumerable<T> ToAsyncEnumerable<T>(params T[] items)
    {
        await Task.Yield();
        foreach (var item in items)
            yield return item;
    }
}

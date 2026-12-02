using Corely.IAM.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Security.Processors;

public class IssuerKeyProcessorTelemetryDecoratorTests
{
    private readonly Mock<IIssuerKeyProcessor> _inner = new();
    private readonly Mock<ILogger<IssuerKeyProcessorTelemetryDecorator>> _logger = new();
    private readonly IssuerKeyProcessorTelemetryDecorator _decorator;

    public IssuerKeyProcessorTelemetryDecoratorTests()
    {
        _logger.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        _decorator = new(_inner.Object, _logger.Object);
    }

    [Fact]
    public async Task GetSigningKey_NeverLogsTheKey()
    {
        _inner
            .Setup(p => p.GetSigningKeyAsync())
            .ReturnsAsync(
                new IssuerAsymmetricKeyEntity
                {
                    ProviderName = "p",
                    PublicKey = "pub",
                    EncryptedPrivateKey = "the-private-key",
                }
            );

        await _decorator.GetSigningKeyAsync();

        _logger.Verify(
            l =>
                l.Log(
                    It.IsAny<LogLevel>(),
                    It.IsAny<EventId>(),
                    It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("the-private-key")),
                    It.IsAny<Exception>(),
                    It.IsAny<Func<It.IsAnyType, Exception?, string>>()
                ),
            Times.Never
        );
    }

    [Fact]
    public async Task TheOtherMethods_Delegate()
    {
        _inner.Setup(p => p.GetJsonWebKeySetAsync()).ReturnsAsync(new AccountJsonWebKeySet([]));
        _inner
            .Setup(p => p.RotateAsync())
            .ReturnsAsync(new ModifyResult(ModifyResultCode.Success, ""));
        _inner
            .Setup(p => p.MarkCompromisedAsync(2))
            .ReturnsAsync(
                new CompromiseAccountKeyResult(CompromiseAccountKeyResultCode.Success, "")
            );

        await _decorator.GetJsonWebKeySetAsync();
        await _decorator.RotateAsync();
        await _decorator.MarkCompromisedAsync(2);

        _inner.Verify(p => p.GetJsonWebKeySetAsync(), Times.Once);
        _inner.Verify(p => p.RotateAsync(), Times.Once);
        _inner.Verify(p => p.MarkCompromisedAsync(2), Times.Once);
    }
}

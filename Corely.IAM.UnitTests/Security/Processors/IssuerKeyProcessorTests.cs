using Corely.DataAccess.Interfaces.Repos;
using Corely.IAM.Models;
using Corely.IAM.Security.Entities;
using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Processors;
using Corely.IAM.Security.Providers;
using Corely.Security.Signature;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.UnitTests.Security.Processors;

public class IssuerKeyProcessorTests
{
    private readonly ServiceFactory _serviceFactory = new();
    private readonly IssuerKeyProcessor _processor;

    public IssuerKeyProcessorTests()
    {
        _processor = new(
            _serviceFactory.GetRequiredService<IRepo<IssuerAsymmetricKeyEntity>>(),
            _serviceFactory.GetRequiredService<ISecurityProvider>(),
            _serviceFactory.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            _serviceFactory.GetRequiredService<ILogger<IssuerKeyProcessor>>()
        );
    }

    [Fact]
    public async Task GetSigningKey_CreatesVersionOne_OnFirstUse()
    {
        var key = await _processor.GetSigningKeyAsync();

        Assert.Equal(1, key.Version);
        Assert.Equal(KeyUsedFor.Signature, key.KeyUsedFor);
        Assert.Equal(AsymmetricSignatureConstants.RSA_SHA256_CODE, key.ProviderName);
    }

    [Fact]
    public async Task GetSigningKey_ReturnsTheCurrentVersion_OnceThereIsOne()
    {
        await _processor.RotateAsync();
        await _processor.RotateAsync();

        Assert.Equal(2, (await _processor.GetSigningKeyAsync()).Version);
        Assert.Equal(2, (await _processor.GetSigningKeyAsync()).Version);
    }

    [Fact]
    public async Task Rotate_AddsTheNextVersion_AsRs256()
    {
        await _processor.RotateAsync();
        var result = await _processor.RotateAsync();

        Assert.Equal(ModifyResultCode.Success, result.ResultCode);
        var keys = await _serviceFactory
            .GetRequiredService<IRepo<IssuerAsymmetricKeyEntity>>()
            .ListAsync(_ => true);
        Assert.Equal([1, 2], keys.Select(k => k.Version).Order());
        Assert.All(
            keys,
            k => Assert.Equal(AsymmetricSignatureConstants.RSA_SHA256_CODE, k.ProviderName)
        );
    }

    [Fact]
    public async Task JsonWebKeySet_ListsEveryTrustedVersion_NewestFirst()
    {
        await _processor.RotateAsync();
        await _processor.RotateAsync();

        var set = await _processor.GetJsonWebKeySetAsync();

        Assert.Equal(
            [AccountJsonWebKey.IssuerKeyIdFor(2), AccountJsonWebKey.IssuerKeyIdFor(1)],
            set.Keys.Select(k => k.KeyId)
        );
        Assert.All(set.Keys, k => Assert.Equal(AccountJsonWebKey.ALGORITHM_RS256, k.Algorithm));
        Assert.All(set.Keys, k => Assert.Equal(AccountJsonWebKey.USE_SIGNATURE, k.Use));
    }

    [Fact]
    public async Task JsonWebKeySet_CreatesTheFirstKey_WhenThereIsNone()
    {
        var set = await _processor.GetJsonWebKeySetAsync();

        Assert.Equal(AccountJsonWebKey.IssuerKeyIdFor(1), Assert.Single(set.Keys).KeyId);
    }

    [Fact]
    public async Task MarkCompromised_TakesTheVersionOutOfTheKeySet()
    {
        await _processor.RotateAsync();
        await _processor.RotateAsync();

        var result = await _processor.MarkCompromisedAsync(1);
        var set = await _processor.GetJsonWebKeySetAsync();

        Assert.Equal(CompromiseAccountKeyResultCode.Success, result.ResultCode);
        Assert.Equal(AccountJsonWebKey.IssuerKeyIdFor(2), Assert.Single(set.Keys).KeyId);
    }

    [Fact]
    public async Task MarkCompromised_RefusesTheCurrentVersion()
    {
        await _processor.RotateAsync();

        var result = await _processor.MarkCompromisedAsync(1);

        Assert.Equal(CompromiseAccountKeyResultCode.CurrentVersionError, result.ResultCode);
    }

    [Fact]
    public async Task MarkCompromised_RefusesAMissingVersion()
    {
        await _processor.RotateAsync();

        var result = await _processor.MarkCompromisedAsync(7);

        Assert.Equal(CompromiseAccountKeyResultCode.NotFoundError, result.ResultCode);
    }

    [Fact]
    public async Task MarkCompromised_RefusesAVersionAlreadyMarked()
    {
        await _processor.RotateAsync();
        await _processor.RotateAsync();
        await _processor.MarkCompromisedAsync(1);

        var result = await _processor.MarkCompromisedAsync(1);

        Assert.Equal(CompromiseAccountKeyResultCode.AlreadyCompromisedError, result.ResultCode);
    }
}

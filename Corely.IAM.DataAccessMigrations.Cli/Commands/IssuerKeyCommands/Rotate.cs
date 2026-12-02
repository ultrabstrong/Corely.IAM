using Corely.IAM.Models;
using Corely.IAM.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Corely.IAM.DataAccessMigrations.Cli.Commands.IssuerKeyCommands;

internal class Rotate()
    : IamCommandBase(
        "rotate",
        "Add a new version of the ID token signing key. Earlier versions stay in the key set, so tokens already issued still verify"
    )
{
    protected override async Task ExecuteAsync()
    {
        if (!TryResolveSystemKey(out var systemKey))
            return;
        if (!TryResolveConnection(out var provider, out var connectionString))
            return;

        await using var services = BuildIamServices(
            provider,
            connectionString,
            systemKey,
            new ConfigurationBuilder().Build()
        );
        await using var scope = services.CreateAsyncScope();
        scope
            .ServiceProvider.GetRequiredService<IAuthenticationService>()
            .AuthenticateAsSystem(nameof(Rotate));
        var result = await scope
            .ServiceProvider.GetRequiredService<IOpenIdProviderService>()
            .RotateIssuerKeyAsync();

        if (result.ResultCode != ModifyResultCode.Success)
        {
            Error($"Rotation failed ({result.ResultCode}): {result.Message}");
            return;
        }

        Success("Rotated the ID token signing key. New ID tokens are signed with the new version.");
    }
}

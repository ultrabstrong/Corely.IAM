using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Services;

namespace Corely.IAM.DevTools.Commands.Retrieval;

internal partial class Retrieval : CommandBase
{
    internal class GetPermission(
        IRetrievalService retrievalService,
        IAuthenticationService authenticationService
    ) : CommandBase("get-permission", "Get a permission by ID")
    {
        private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

        [Argument("The permission ID (GUID)", true)]
        private string Id { get; init; } = null!;

        [Option("-h", "--hydrate", Description = "Hydrate related entities")]
        private bool Hydrate { get; init; } = false;

        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var result = await retrievalService.GetPermissionAsync(Guid.Parse(Id), Hydrate);
            Console.WriteLine(JsonSerializer.Serialize(result, _jsonOptions));
        }
    }
}

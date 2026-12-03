using System.Text.Json;
using Corely.IAM.DevTools.Attributes;
using Corely.IAM.Models;
using Corely.IAM.Services;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.DevTools.Commands.Authentication;

internal partial class Authentication : CommandBase
{
    internal class SignOut(
        IAuthenticationService authenticationService,
        IUserContextProvider userContextProvider
    ) : CommandBase("signout", "Sign out a user by revoking a specific auth token")
    {
        [Argument("Token ID to revoke")]
        private string TokenId { get; init; } = null!;

        protected override async Task ExecuteAsync()
        {
            var request = new SignOutRequest(TokenId);
            var result = await authenticationService.SignOutAsync(request);

            var context = userContextProvider.GetUserContext();
            var output = new
            {
                context?.User,
                TokenId,
                context?.DeviceId,
                context?.CurrentAccount,
                Success = result,
            };
            Console.WriteLine(JsonSerializer.Serialize(output));

            if (result)
            {
                Success($"User {context?.User} signed out successfully");
                ClearAuthTokenFile();
            }
            else
            {
                Warn($"Failed to sign out with token {TokenId}");
            }
        }
    }
}

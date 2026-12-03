using System.Text.Json;
using Corely.IAM.Services;
using Corely.IAM.Users.Providers;

namespace Corely.IAM.DevTools.Commands.Authentication;

internal partial class Authentication : CommandBase
{
    internal class SignOutAll(
        IAuthenticationService authenticationService,
        IUserContextProvider userContextProvider
    ) : CommandBase("signout-all", "Sign out a user from all sessions by revoking all auth tokens")
    {
        protected override async Task ExecuteAsync()
        {
            if (!await SetUserContextFromAuthTokenFileAsync(authenticationService))
                return;

            var currentContext = userContextProvider.GetUserContext();
            var userId =
                currentContext?.User?.Id
                ?? throw new InvalidOperationException(
                    "A non-system user context is required to sign out all sessions."
                );

            await authenticationService.SignOutAllAsync();

            var output = new { Success = true };
            Console.WriteLine(JsonSerializer.Serialize(output));
            Success($"All sessions for user {userId} signed out successfully");

            ClearAuthTokenFile();
        }
    }
}

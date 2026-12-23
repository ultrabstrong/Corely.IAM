using System.IdentityModel.Tokens.Jwt;
using System.Text.Json;
using Corely.Common.Providers.Redaction;
using Corely.IAM.Accounts.Models;
using Corely.IAM.ConsoleApp.SerilogCustomization;
using Corely.IAM.Groups.Models;
using Corely.IAM.Invitations.Models;
using Corely.IAM.Models;
using Corely.IAM.Permissions.Models;
using Corely.IAM.RecoveryCodes.Models;
using Corely.IAM.Roles.Models;
using Corely.IAM.Security.Models;
using Corely.IAM.Services;
using Corely.IAM.TotpAuths.Models;
using Corely.IAM.TotpAuths.Providers;
using Corely.IAM.Users.Models;
using Corely.IAM.Users.Providers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;

namespace Corely.IAM.ConsoleApp;

internal class Program
{
    private const string TEST_DEVICE_ID = "console-test-device";

#pragma warning disable IDE0052
    private static readonly string desktop = Environment.GetFolderPath(
        Environment.SpecialFolder.Desktop
    );
    private static readonly string downloads =
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Downloads";
#pragma warning restore IDE0052

    static async Task Main()
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Fatal)
            .MinimumLevel.Override("System", LogEventLevel.Fatal)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", $"Corely.IAM.{nameof(ConsoleApp)}")
            .Enrich.WithProperty("CorrelationId", Guid.CreateVersion7())
            .Enrich.With(new SerilogRedactionEnricher([new PasswordRedactionProvider()]))
            .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Information)
            .WriteTo.Seq("http://localhost:5341")
            .CreateLogger();

        try
        {
            using var host = new HostBuilder()
                .ConfigureAppConfiguration(
                    (hostingContext, config) =>
                    {
                        config.SetBasePath(Directory.GetCurrentDirectory());
                        config.AddJsonFile(
                            "appsettings.json",
                            optional: false,
                            reloadOnChange: true
                        );
                    }
                )
                .ConfigureServices(
                    (hostContext, services) =>
                    {
                        ServiceFactory.RegisterServices(services, hostContext.Configuration);
                    }
                )
                .Build();

            var userContextProvider = host.Services.GetRequiredService<IUserContextProvider>();
            var registrationService = host.Services.GetRequiredService<IRegistrationService>();
            var deregistrationService = host.Services.GetRequiredService<IDeregistrationService>();
            var authenticationService = host.Services.GetRequiredService<IAuthenticationService>();
            var retrievalService = host.Services.GetRequiredService<IRetrievalService>();
            var modificationService = host.Services.GetRequiredService<IModificationService>();
            var mfaService = host.Services.GetRequiredService<IMfaService>();
            var federatedIdentityService =
                host.Services.GetRequiredService<IFederatedIdentityService>();
            var invitationService = host.Services.GetRequiredService<IInvitationService>();

            var registerUserResult = await registrationService.RegisterUserAsync(
                new RegisterUserRequest("user1", "email@x.y", "admin")
            );

            var signInResult = await authenticationService.SignInAsync(
                new SignInRequest("user1", "admin", TEST_DEVICE_ID)
            );
            if (signInResult.ResultCode != SignInResultCode.Success)
            {
                throw new Exception($"Failed to sign in: {signInResult.ResultCode}");
            }

            var registerAccountResult = await registrationService.RegisterAccountAsync(
                new RegisterAccountRequest("acct1", registerUserResult.CreatedUserId)
            );

            var switchAccountResult = await authenticationService.SwitchAccountAsync(
                new SwitchAccountRequest(registerAccountResult.CreatedAccountId)
            );
            if (switchAccountResult.ResultCode != SignInResultCode.Success)
            {
                throw new Exception(
                    $"Failed to switch to account: {switchAccountResult.ResultCode}"
                );
            }

            var registerUser2Result = await registrationService.RegisterUserAsync(
                new RegisterUserRequest("user2", "email2@x.y", "Test1234")
            );

            authenticationService.AuthenticateAsSystem(TEST_DEVICE_ID);
            var registerUserWithAccountResult =
                await registrationService.RegisterUserWithAccountAsync(
                    new RegisterUserWithAccountRequest(
                        registerUser2Result.CreatedUserId,
                        registerAccountResult.CreatedAccountId
                    )
                );
            await authenticationService.AuthenticateWithTokenAsync(switchAccountResult.AuthToken!);

            var registerGroupResult = await registrationService.RegisterGroupAsync(
                new RegisterGroupRequest("grp1", registerAccountResult.CreatedAccountId)
            );

            var registerPermissionResult = await registrationService.RegisterPermissionAsync(
                new RegisterPermissionRequest(
                    registerAccountResult.CreatedAccountId,
                    "group",
                    registerGroupResult.CreatedGroupId,
                    Read: true
                )
            );

            var registerUsersWithGroupResult =
                await registrationService.RegisterUsersWithGroupAsync(
                    new RegisterUsersWithGroupRequest(
                        [
                            registerUserResult.CreatedUserId,
                            Guid.CreateVersion7(),
                            Guid.CreateVersion7(),
                        ],
                        registerGroupResult.CreatedGroupId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            var registerRoleResult = await registrationService.RegisterRoleAsync(
                new RegisterRoleRequest("role1", registerAccountResult.CreatedAccountId)
            );

            var registerPermissionsWithRoleResult =
                await registrationService.RegisterPermissionsWithRoleAsync(
                    new RegisterPermissionsWithRoleRequest(
                        [
                            registerPermissionResult.CreatedPermissionId,
                            Guid.CreateVersion7(),
                            Guid.CreateVersion7(),
                        ],
                        registerRoleResult.CreatedRoleId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            var registerRolesWithUserResult = await registrationService.RegisterRolesWithUserAsync(
                new RegisterRolesWithUserRequest(
                    [registerRoleResult.CreatedRoleId],
                    registerUser2Result.CreatedUserId,
                    registerAccountResult.CreatedAccountId
                )
            );

            var registerRolesWithGroupResult =
                await registrationService.RegisterRolesWithGroupAsync(
                    new RegisterRolesWithGroupRequest(
                        [registerRoleResult.CreatedRoleId],
                        registerGroupResult.CreatedGroupId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            signInResult = await authenticationService.SignInAsync(
                new SignInRequest("user1", "admin", TEST_DEVICE_ID)
            );

            switchAccountResult = await authenticationService.SwitchAccountAsync(
                new SwitchAccountRequest(registerAccountResult.CreatedAccountId)
            );

            var token = new JwtSecurityTokenHandler().ReadJwtToken(switchAccountResult.AuthToken!);

            var listGroupsResult = await retrievalService.ListGroupsAsync(
                new ListGroupsRequest(registerAccountResult.CreatedAccountId)
            );
            Console.WriteLine($"List Groups: {JsonSerializer.Serialize(listGroupsResult)}");

            var listRolesResult = await retrievalService.ListRolesAsync(
                new ListRolesRequest(registerAccountResult.CreatedAccountId)
            );
            Console.WriteLine($"List Roles: {JsonSerializer.Serialize(listRolesResult)}");

            var listPermissionsResult = await retrievalService.ListPermissionsAsync(
                new ListPermissionsRequest(registerAccountResult.CreatedAccountId)
            );
            Console.WriteLine(
                $"List Permissions: {JsonSerializer.Serialize(listPermissionsResult)}"
            );

            var listUsersResult = await retrievalService.ListUsersAsync(
                new ListUsersRequest(registerAccountResult.CreatedAccountId)
            );
            Console.WriteLine($"List Users: {JsonSerializer.Serialize(listUsersResult)}");

            var listAccountsResult = await retrievalService.ListAccountsAsync(
                new ListAccountsRequest()
            );
            Console.WriteLine($"List Accounts: {JsonSerializer.Serialize(listAccountsResult)}");

            var getGroupResult = await retrievalService.GetGroupAsync(
                registerGroupResult.CreatedGroupId,
                hydrate: true
            );
            Console.WriteLine($"Get Group (hydrated): {JsonSerializer.Serialize(getGroupResult)}");

            var getRoleResult = await retrievalService.GetRoleAsync(
                registerRoleResult.CreatedRoleId,
                hydrate: true
            );
            Console.WriteLine($"Get Role (hydrated): {JsonSerializer.Serialize(getRoleResult)}");

            var getUserResult = await retrievalService.GetUserAsync(
                registerUserResult.CreatedUserId,
                hydrate: true
            );
            Console.WriteLine($"Get User (hydrated): {JsonSerializer.Serialize(getUserResult)}");

            var getAccountResult = await retrievalService.GetAccountAsync(
                registerAccountResult.CreatedAccountId,
                hydrate: true
            );
            Console.WriteLine(
                $"Get Account (hydrated): {JsonSerializer.Serialize(getAccountResult)}"
            );

            var symProviderResult =
                await retrievalService.GetAccountSymmetricEncryptionProviderAsync(
                    registerAccountResult.CreatedAccountId
                );
            Console.WriteLine(
                $"Get Symmetric Encryption Provider: ResultCode={symProviderResult.ResultCode}"
            );
            if (symProviderResult.Item != null)
            {
                var plaintext = "Hello from ConsoleTest!";
                var encrypted = symProviderResult.Item.Encrypt(plaintext);
                var decrypted = symProviderResult.Item.Decrypt(encrypted);
                Console.WriteLine($"  Symmetric Encrypt: {plaintext} -> {encrypted}");
                Console.WriteLine($"  Symmetric Decrypt: {encrypted} -> {decrypted}");
                Console.WriteLine($"  Round-trip match: {plaintext == decrypted}");
            }

            var asymEncProviderResult =
                await retrievalService.GetAccountAsymmetricEncryptionProviderAsync(
                    registerAccountResult.CreatedAccountId
                );
            Console.WriteLine(
                $"Get Asymmetric Encryption Provider: ResultCode={asymEncProviderResult.ResultCode}"
            );
            if (asymEncProviderResult.Item != null)
            {
                var plaintext = "Asymmetric encryption test";
                var encrypted = asymEncProviderResult.Item.Encrypt(plaintext);
                var decrypted = asymEncProviderResult.Item.Decrypt(encrypted);
                Console.WriteLine($"  Asymmetric Encrypt: {plaintext} -> {encrypted}");
                Console.WriteLine($"  Asymmetric Decrypt: {encrypted} -> {decrypted}");
                Console.WriteLine($"  Round-trip match: {plaintext == decrypted}");
            }

            var sigProviderResult =
                await retrievalService.GetAccountAsymmetricSignatureProviderAsync(
                    registerAccountResult.CreatedAccountId
                );
            Console.WriteLine(
                $"Get Asymmetric Signature Provider: ResultCode={sigProviderResult.ResultCode}"
            );
            if (sigProviderResult.Item != null)
            {
                var payload = "Sign this payload";
                var signature = sigProviderResult.Item.Sign(payload);
                var isValid = sigProviderResult.Item.Verify(payload, signature);
                var isTampered = sigProviderResult.Item.Verify("tampered", signature);
                Console.WriteLine($"  Sign: {payload} -> {signature}");
                Console.WriteLine($"  Verify original: {isValid}");
                Console.WriteLine($"  Verify tampered: {isTampered}");
            }

            var userSymProviderResult =
                await retrievalService.GetUserSymmetricEncryptionProviderAsync();
            Console.WriteLine(
                $"Get User Symmetric Encryption Provider: ResultCode={userSymProviderResult.ResultCode}"
            );
            if (userSymProviderResult.Item != null)
            {
                var plaintext = "Hello from user key!";
                var encrypted = userSymProviderResult.Item.Encrypt(plaintext);
                var decrypted = userSymProviderResult.Item.Decrypt(encrypted);
                Console.WriteLine($"  User Symmetric Encrypt: {plaintext} -> {encrypted}");
                Console.WriteLine($"  User Symmetric Decrypt: {encrypted} -> {decrypted}");
                Console.WriteLine($"  Round-trip match: {plaintext == decrypted}");
            }

            var userAsymEncProviderResult =
                await retrievalService.GetUserAsymmetricEncryptionProviderAsync();
            Console.WriteLine(
                $"Get User Asymmetric Encryption Provider: ResultCode={userAsymEncProviderResult.ResultCode}"
            );
            if (userAsymEncProviderResult.Item != null)
            {
                var plaintext = "User asymmetric encryption test";
                var encrypted = userAsymEncProviderResult.Item.Encrypt(plaintext);
                var decrypted = userAsymEncProviderResult.Item.Decrypt(encrypted);
                Console.WriteLine($"  User Asymmetric Encrypt: {plaintext} -> {encrypted}");
                Console.WriteLine($"  User Asymmetric Decrypt: {encrypted} -> {decrypted}");
                Console.WriteLine($"  Round-trip match: {plaintext == decrypted}");
            }

            var userSigProviderResult =
                await retrievalService.GetUserAsymmetricSignatureProviderAsync();
            Console.WriteLine(
                $"Get User Asymmetric Signature Provider: ResultCode={userSigProviderResult.ResultCode}"
            );
            if (userSigProviderResult.Item != null)
            {
                var payload = "Sign this user payload";
                var signature = userSigProviderResult.Item.Sign(payload);
                var isValid = userSigProviderResult.Item.Verify(payload, signature);
                var isTampered = userSigProviderResult.Item.Verify("tampered", signature);
                Console.WriteLine($"  Sign: {payload} -> {signature}");
                Console.WriteLine($"  Verify original: {isValid}");
                Console.WriteLine($"  Verify tampered: {isTampered}");
            }

            var modifyAccountResult = await modificationService.ModifyAccountAsync(
                new UpdateAccountRequest(registerAccountResult.CreatedAccountId, "acct1-updated")
            );
            Console.WriteLine($"Modify Account: {JsonSerializer.Serialize(modifyAccountResult)}");

            var modifyUserResult = await modificationService.ModifyUserAsync(
                new UpdateUserRequest(
                    registerUserResult.CreatedUserId,
                    "user1-updated",
                    "updated-email@x.y"
                )
                {
                    Proof = new AccountKeyProof("admin", null),
                }
            );
            Console.WriteLine($"Modify User: {JsonSerializer.Serialize(modifyUserResult)}");

            var modifyGroupResult = await modificationService.ModifyGroupAsync(
                new UpdateGroupRequest(
                    registerGroupResult.CreatedGroupId,
                    registerAccountResult.CreatedAccountId,
                    "grp1-updated",
                    "Updated group description"
                )
            );
            Console.WriteLine($"Modify Group: {JsonSerializer.Serialize(modifyGroupResult)}");

            var modifyRoleResult = await modificationService.ModifyRoleAsync(
                new UpdateRoleRequest(
                    registerRoleResult.CreatedRoleId,
                    registerAccountResult.CreatedAccountId,
                    "role1-updated",
                    "Updated role description"
                )
            );
            Console.WriteLine($"Modify Role: {JsonSerializer.Serialize(modifyRoleResult)}");

            var createInvitationResult = await invitationService.CreateInvitationAsync(
                new CreateInvitationRequest(
                    registerAccountResult.CreatedAccountId,
                    "test@example.com",
                    "Test invitation",
                    CreateInvitationRequest.DEFAULT_EXPIRY_SECONDS
                )
            );
            Console.WriteLine(
                $"Create Invitation: {JsonSerializer.Serialize(createInvitationResult)}"
            );
            Console.WriteLine(
                $"  Token: {createInvitationResult.Token}, InvitationId: {createInvitationResult.InvitationId}"
            );

            var acceptInvitationResult = await invitationService.AcceptInvitationAsync(
                new AcceptInvitationRequest(createInvitationResult.Token!)
            );
            Console.WriteLine(
                $"Accept Invitation: {JsonSerializer.Serialize(acceptInvitationResult)}"
            );

            var listInvitationsResult = await invitationService.ListInvitationsAsync(
                new ListInvitationsRequest(registerAccountResult.CreatedAccountId)
            );
            Console.WriteLine(
                $"List Invitations (after accept): {JsonSerializer.Serialize(listInvitationsResult)}"
            );

            var createInvitation2Result = await invitationService.CreateInvitationAsync(
                new CreateInvitationRequest(
                    registerAccountResult.CreatedAccountId,
                    "test2@example.com",
                    "Will be revoked",
                    CreateInvitationRequest.DEFAULT_EXPIRY_SECONDS
                )
            );
            Console.WriteLine(
                $"Create Invitation 2: {JsonSerializer.Serialize(createInvitation2Result)}"
            );

            var revokeInvitationResult = await invitationService.RevokeInvitationAsync(
                new RevokeInvitationRequest(
                    registerAccountResult.CreatedAccountId,
                    createInvitation2Result.InvitationId!.Value
                )
            );
            Console.WriteLine(
                $"Revoke Invitation: {JsonSerializer.Serialize(revokeInvitationResult)}"
            );

            listInvitationsResult = await invitationService.ListInvitationsAsync(
                new ListInvitationsRequest(registerAccountResult.CreatedAccountId)
            );
            Console.WriteLine(
                $"List Invitations (final): {JsonSerializer.Serialize(listInvitationsResult)}"
            );

            var enableTotpResult = await mfaService.EnableTotpAsync(new EnableTotpRequest());
            Console.WriteLine(
                $"Enable TOTP: ResultCode={enableTotpResult.ResultCode}, Secret={enableTotpResult.Secret}"
            );
            Console.WriteLine($"  Setup URI: {enableTotpResult.SetupUri}");
            if (enableTotpResult.RecoveryCodes != null)
            {
                Console.WriteLine(
                    $"  Recovery codes: {string.Join(", ", enableTotpResult.RecoveryCodes)}"
                );
            }

            var totpProvider = host.Services.GetRequiredService<ITotpProvider>();
            var totpCode = totpProvider.GenerateCode(enableTotpResult.Secret!);
            var confirmTotpResult = await mfaService.ConfirmTotpAsync(
                new ConfirmTotpRequest(totpCode)
            );
            Console.WriteLine($"Confirm TOTP: {confirmTotpResult.ResultCode}");

            var totpStatus = await mfaService.GetSecondFactorStatusAsync();
            Console.WriteLine(
                $"Second factor status: Totp={totpStatus.TotpEnabled}, Passkeys={totpStatus.PasskeyCount}, RemainingCodes={totpStatus.RemainingRecoveryCodes}"
            );

            var mfaSignInResult = await authenticationService.SignInAsync(
                new SignInRequest("user1", "admin", TEST_DEVICE_ID)
            );
            Console.WriteLine(
                $"Sign in with MFA: ResultCode={mfaSignInResult.ResultCode}, HasChallenge={mfaSignInResult.MfaChallengeToken != null}"
            );

            var mfaCode = totpProvider.GenerateCode(enableTotpResult.Secret!);
            var verifyMfaResult = await authenticationService.VerifyMfaAsync(
                new VerifyMfaRequest(mfaSignInResult.MfaChallengeToken!, mfaCode)
            );
            Console.WriteLine(
                $"Verify MFA: ResultCode={verifyMfaResult.ResultCode}, HasToken={verifyMfaResult.AuthToken != null}"
            );

            switchAccountResult = await authenticationService.SwitchAccountAsync(
                new SwitchAccountRequest(registerAccountResult.CreatedAccountId)
            );

            var regenResult = await mfaService.RegenerateRecoveryCodesAsync(
                new RegenerateRecoveryCodesRequest(
                    totpProvider.GenerateCode(enableTotpResult.Secret!)
                )
            );
            Console.WriteLine($"Regenerate codes: {regenResult.ResultCode}");
            if (regenResult.RecoveryCodes != null)
            {
                Console.WriteLine($"  New codes: {string.Join(", ", regenResult.RecoveryCodes)}");
            }

            var disableCode = totpProvider.GenerateCode(enableTotpResult.Secret!);
            var disableTotpResult = await mfaService.DisableTotpAsync(
                new DisableTotpRequest(disableCode)
            );
            Console.WriteLine($"Disable TOTP: {disableTotpResult.ResultCode}");

            var authMethods = await federatedIdentityService.GetAuthMethodsAsync();
            Console.WriteLine(
                $"Auth methods: HasBasicAuth={authMethods.HasBasicAuth}, LinkedIdentities={authMethods.LinkedIdentities.Count}"
            );

            var deregisterBasicAuthResult = await deregistrationService.DeregisterBasicAuthAsync(
                new DeregisterBasicAuthRequest("admin")
            );
            Console.WriteLine(
                $"Deregister basic auth (last method): {deregisterBasicAuthResult.ResultCode}"
            );

            var deregisterRolesFromGroupResult =
                await deregistrationService.DeregisterRolesFromGroupAsync(
                    new DeregisterRolesFromGroupRequest(
                        [registerRoleResult.CreatedRoleId],
                        registerGroupResult.CreatedGroupId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            var deregisterRolesFromUserResult =
                await deregistrationService.DeregisterRolesFromUserAsync(
                    new DeregisterRolesFromUserRequest(
                        [registerRoleResult.CreatedRoleId],
                        registerUser2Result.CreatedUserId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            var deregisterPermissionsFromRoleResult =
                await deregistrationService.DeregisterPermissionsFromRoleAsync(
                    new DeregisterPermissionsFromRoleRequest(
                        [registerPermissionResult.CreatedPermissionId],
                        registerRoleResult.CreatedRoleId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            var deregisterUserResult = await deregistrationService.DeregisterUserAsync();

            var deregisterUserFromAccountResult =
                await deregistrationService.DeregisterUserFromAccountAsync(
                    new DeregisterUserFromAccountRequest(
                        registerUserResult.CreatedUserId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            deregisterUserFromAccountResult =
                await deregistrationService.DeregisterUserFromAccountAsync(
                    new DeregisterUserFromAccountRequest(
                        registerUser2Result.CreatedUserId,
                        registerAccountResult.CreatedAccountId
                    )
                );

            var deregisterPermissionResult = await deregistrationService.DeregisterPermissionAsync(
                new DeregisterPermissionRequest(
                    registerPermissionResult.CreatedPermissionId,
                    registerAccountResult.CreatedAccountId
                )
            );

            var deregisterRoleResult = await deregistrationService.DeregisterRoleAsync(
                new DeregisterRoleRequest(
                    registerRoleResult.CreatedRoleId,
                    registerAccountResult.CreatedAccountId
                )
            );

            var deregisterGroupResult = await deregistrationService.DeregisterGroupAsync(
                new DeregisterGroupRequest(
                    registerGroupResult.CreatedGroupId,
                    registerAccountResult.CreatedAccountId
                )
            );

            var deregisterAccountResult = await deregistrationService.DeregisterAccountAsync(
                new DeregisterAccountRequest(registerAccountResult.CreatedAccountId)
            );

            deregisterUserResult = await deregistrationService.DeregisterUserAsync();

            signInResult = await authenticationService.SignInAsync(
                new SignInRequest("user2", "Test1234", TEST_DEVICE_ID)
            );
            await deregistrationService.DeregisterUserAsync();
        }
        catch (Exception ex)
        {
            Log.Logger.Error(ex, "An error occurred");
        }
        Log.CloseAndFlush();
        Log.Logger.Information("Program finished.");
    }
}

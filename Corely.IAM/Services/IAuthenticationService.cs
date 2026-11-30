using Corely.IAM.Models;
using Corely.IAM.Users.Models;

namespace Corely.IAM.Services;

public interface IAuthenticationService
{
    Task<SignInResult> SignInAsync(SignInRequest request);
    Task<StartPasskeyVerificationResult> StartPasskeyMfaAsync(StartPasskeyMfaRequest request);
    Task<SignInResult> VerifyMfaAsync(VerifyMfaRequest request);
    Task<SignInResult> CompleteEmailVerificationAsync(CompleteEmailVerificationRequest request);
    Task<SignInResult> SignInWithApiKeyAsync(SignInWithApiKeyRequest request);
    Task<RenewAuthTokenResult> RenewAuthTokenAsync(RenewAuthTokenRequest request);
    Task<SignInResult> SwitchAccountAsync(SwitchAccountRequest request);
    Task<RetrieveListResult<UserSession>> ListSessionsAsync();
    Task<ModifyResult> RevokeSessionAsync(RevokeSessionRequest request);
    Task<ModifyResult> RevokeOtherSessionsAsync();
    Task<bool> SignOutAsync(SignOutRequest request);
    Task SignOutAllAsync();
    Task<DeleteExpiredAuthTokensResult> DeleteExpiredAuthTokensAsync();
    Task<UserAuthTokenValidationResultCode> AuthenticateWithTokenAsync(string authToken);
    void AuthenticateAsSystem(string deviceId);
}

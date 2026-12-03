using Corely.IAM.Platform.Providers;

namespace Corely.IAM.EmailVerifications.Providers;

internal sealed class EmailVerificationRequirement(
    ISecurityPolicyProvider securityPolicyProvider,
    IEmailVerificationSender? sender = null
)
{
    public IEmailVerificationSender? Sender { get; } = sender;

    public async Task<bool> AppliesAsync() =>
        Sender != null && (await securityPolicyProvider.GetPolicyAsync()).RequireVerifiedEmail;
}

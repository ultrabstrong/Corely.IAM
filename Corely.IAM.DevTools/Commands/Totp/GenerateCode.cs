using Corely.IAM.DevTools.Attributes;
using Corely.IAM.TotpAuths.Providers;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class GenerateCode(ITotpProvider totpProvider)
        : CommandBase("generate-code", "Generate a TOTP code from a secret")
    {
        [Argument("The TOTP secret (base32)", true)]
        private string Secret { get; init; } = null!;

        protected override void Execute()
        {
            var code = totpProvider.GenerateCode(Secret);
            Success($"TOTP code: {code}");
        }
    }
}

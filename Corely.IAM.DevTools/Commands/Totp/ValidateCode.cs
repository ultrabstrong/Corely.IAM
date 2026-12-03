using Corely.IAM.DevTools.Attributes;
using Corely.IAM.TotpAuths.Providers;

namespace Corely.IAM.DevTools.Commands.Totp;

internal partial class Totp : CommandBase
{
    internal class ValidateCode(ITotpProvider totpProvider)
        : CommandBase("validate-code", "Validate a TOTP code against a secret")
    {
        [Argument("The TOTP secret (base32)", true)]
        private string Secret { get; init; } = null!;

        [Argument("The TOTP code to validate", true)]
        private string Code { get; init; } = null!;

        protected override void Execute()
        {
            var isValid = totpProvider.ValidateCode(Secret, Code);

            if (isValid)
            {
                Success("TOTP code is valid.");
            }
            else
            {
                Error("TOTP code is invalid.");
            }
        }
    }
}

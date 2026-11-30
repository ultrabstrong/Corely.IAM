using Corely.IAM.Models;
using Corely.IAM.Passkeys.Models;
using FluentValidation;

namespace Corely.IAM.Passkeys.Validators;

internal class RegisterPasskeyRequestValidator : AbstractValidator<RegisterPasskeyRequest>
{
    public RegisterPasskeyRequestValidator()
    {
        RuleFor(x => x.Name).MaximumLength(Passkey.NAME_MAX_LENGTH);
        RuleFor(x => x.Attestation).NotNull();
    }
}

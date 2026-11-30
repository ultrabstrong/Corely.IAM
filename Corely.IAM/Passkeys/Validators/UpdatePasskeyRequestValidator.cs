using Corely.IAM.Passkeys.Models;
using FluentValidation;

namespace Corely.IAM.Passkeys.Validators;

internal class UpdatePasskeyRequestValidator : AbstractValidator<UpdatePasskeyRequest>
{
    public UpdatePasskeyRequestValidator()
    {
        RuleFor(x => x.PasskeyId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Passkey.NAME_MAX_LENGTH);
    }
}

using Corely.IAM.OAuthAuthorizationCodes.Models;
using FluentValidation;

namespace Corely.IAM.OAuthAuthorizationCodes.Validators;

internal class RedeemOAuthAuthorizationCodeRequestValidator
    : AbstractValidator<RedeemOAuthAuthorizationCodeRequest>
{
    public RedeemOAuthAuthorizationCodeRequestValidator()
    {
        RuleFor(r => r.DeviceId)
            .NotEmpty()
            .MaximumLength(RedeemOAuthAuthorizationCodeRequest.DEVICE_ID_MAX_LENGTH)
            .Must(d =>
                d!.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '.' or '_' or '~')
            )
            .WithMessage("The device id may hold only letters, digits, '-', '.', '_' and '~'")
            .When(r => r.DeviceId is not null);
    }
}

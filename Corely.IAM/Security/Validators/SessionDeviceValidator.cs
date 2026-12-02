using Corely.IAM.Security.Models;
using FluentValidation;

namespace Corely.IAM.Security.Validators;

internal class SessionDeviceValidator : AbstractValidator<SessionDevice>
{
    public SessionDeviceValidator()
    {
        RuleFor(d => d.Browser).MaximumLength(SessionDevice.FIELD_MAX_LENGTH);
        RuleFor(d => d.OperatingSystem).MaximumLength(SessionDevice.FIELD_MAX_LENGTH);
        RuleFor(d => d.Type).IsInEnum();
        RuleFor(d => d.ToStoredValue()).MaximumLength(SessionDevice.STORED_MAX_LENGTH);
    }
}

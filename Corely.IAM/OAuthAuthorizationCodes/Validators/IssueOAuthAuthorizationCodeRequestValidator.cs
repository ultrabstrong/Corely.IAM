using Corely.IAM.OAuthAuthorizationCodes.Models;
using FluentValidation;

namespace Corely.IAM.OAuthAuthorizationCodes.Validators;

internal class IssueOAuthAuthorizationCodeRequestValidator
    : AbstractValidator<IssueOAuthAuthorizationCodeRequest>
{
    public IssueOAuthAuthorizationCodeRequestValidator()
    {
        RuleFor(r => r.OAuthClientId)
            .NotEmpty()
            .MaximumLength(IssueOAuthAuthorizationCodeRequest.CLIENT_ID_MAX_LENGTH);
        RuleFor(r => r.RedirectUri)
            .NotEmpty()
            .MaximumLength(IssueOAuthAuthorizationCodeRequest.REDIRECT_URI_MAX_LENGTH);
        RuleFor(r => r.CodeChallenge)
            .NotEmpty()
            .Length(IssueOAuthAuthorizationCodeRequest.CODE_CHALLENGE_LENGTH)
            .Must(c => c.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_'))
            .WithMessage("The code challenge must be a base64url SHA-256 hash");
        RuleFor(r => r.Scopes).NotNull();
        RuleForEach(r => r.Scopes)
            .Must(s => IssueOAuthAuthorizationCodeRequest.SupportedScopes.Contains(s))
            .WithMessage("The scope {PropertyValue} is not supported");
        RuleFor(r => r.ScopeValue)
            .MaximumLength(IssueOAuthAuthorizationCodeRequest.SCOPE_MAX_LENGTH);
        RuleFor(r => r.Nonce).MaximumLength(IssueOAuthAuthorizationCodeRequest.NONCE_MAX_LENGTH);
    }
}

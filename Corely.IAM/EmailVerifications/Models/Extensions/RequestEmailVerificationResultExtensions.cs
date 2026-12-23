using Corely.IAM.Models;

namespace Corely.IAM.EmailVerifications.Models.Extensions;

internal static class RequestEmailVerificationResultExtensions
{
    extension(RequestEmailVerificationResult result)
    {
        public ModifyResult ToModifyResult() =>
            (result.ResultCode, result.Delivery) switch
            {
                (
                    RequestEmailVerificationResultCode.Success,
                    EmailVerificationDeliveryStatus.Sent
                ) => new(
                    ModifyResultCode.EmailConfirmationPending,
                    "A link is on its way to the new email. The current one stays in use until the link is confirmed"
                ),
                (RequestEmailVerificationResultCode.Success, _) => new(
                    ModifyResultCode.EmailNotSentError,
                    "The link to the new email could not be sent, so nothing was changed. Try again in a moment"
                ),
                (RequestEmailVerificationResultCode.ResendCooldownError, _) => new(
                    ModifyResultCode.ResendCooldownError,
                    result.Message
                ),
                (RequestEmailVerificationResultCode.UserNotFoundError, _) => new(
                    ModifyResultCode.NotFoundError,
                    result.Message
                ),
                _ => throw new ArgumentOutOfRangeException(
                    nameof(result),
                    result.ResultCode,
                    $"Unmapped {nameof(RequestEmailVerificationResultCode)}: {result.ResultCode}"
                ),
            };
    }
}

namespace Corely.IAM.Extensions;

internal static class DateTimeExtensions
{
    extension(DateTime utc)
    {
        public string UnixSecondsText() =>
            new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc))
                .ToUnixTimeSeconds()
                .ToString();
    }
}

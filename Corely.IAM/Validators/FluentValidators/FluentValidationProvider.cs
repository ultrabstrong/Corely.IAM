using Corely.IAM.Validators.Mappers;
using Microsoft.Extensions.Logging;

namespace Corely.IAM.Validators.FluentValidators;

internal sealed class FluentValidationProvider(
    IFluentValidatorFactory fluentValidatorFactory,
    ILogger<FluentValidationProvider> logger
) : IValidationProvider
{
    public ValidationResult Validate<T>(T model)
    {
        ValidationResult corelyResult;
        if (model == null)
        {
            corelyResult = new()
            {
                Errors = [new() { Message = "Model is null", PropertyName = typeof(T).Name }],
            };
        }
        else
        {
            var validator = fluentValidatorFactory.GetValidator<T>();
            var fluentResult = validator.Validate(model);
            corelyResult = fluentResult.ToValidationResult();
        }

        corelyResult.Message = corelyResult.IsValid
            ? $"Validation for {typeof(T).Name} succeeded"
            : string.Join(" ", corelyResult.Errors!.Select(e => e.Message));

        return corelyResult;
    }

    public ValidationResult ValidateAndLog<T>(T model)
    {
        var result = Validate(model);
        if (!result.IsValid)
        {
            var state = new Dictionary<string, object?> { { "@ValidationResult", result } };
            using var scope = logger.BeginScope(state);
            logger.LogWarning(
                "Validation failed for {ModelType}: {Message}",
                typeof(T).Name,
                result.Message
            );
        }
        return result;
    }
}

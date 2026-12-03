using FluentValidation;

namespace Corely.IAM.Validators.FluentValidators;

internal sealed class FluentValidatorFactory(IServiceProvider serviceProvider)
    : IFluentValidatorFactory
{
    public IValidator<T> GetValidator<T>()
    {
        if (serviceProvider.GetService(typeof(IValidator<T>)) is not IValidator<T> validator)
        {
            throw new InvalidOperationException($"No validator found for type {typeof(T).Name}");
        }

        return validator;
    }
}

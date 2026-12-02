using Corely.IAM.Security.Enums;
using Corely.IAM.Security.Models;
using Corely.IAM.Security.Validators;

namespace Corely.IAM.UnitTests.Security.Validators;

public class SessionDeviceValidatorTests
{
    private readonly SessionDeviceValidator _validator = new();

    [Fact]
    public void AcceptsFieldsAtTheirLimit() =>
        Assert.True(
            _validator
                .Validate(
                    new SessionDevice
                    {
                        Browser = new string('b', SessionDevice.FIELD_MAX_LENGTH),
                        OperatingSystem = new string('o', SessionDevice.FIELD_MAX_LENGTH),
                        Type = SessionDeviceType.Tablet,
                    }
                )
                .IsValid
        );

    [Fact]
    public void RefusesABrowserOverTheLimit() =>
        Assert.False(
            _validator
                .Validate(
                    new SessionDevice
                    {
                        Browser = new string('b', SessionDevice.FIELD_MAX_LENGTH + 1),
                    }
                )
                .IsValid
        );

    [Fact]
    public void RefusesAnOperatingSystemOverTheLimit() =>
        Assert.False(
            _validator
                .Validate(
                    new SessionDevice
                    {
                        OperatingSystem = new string('o', SessionDevice.FIELD_MAX_LENGTH + 1),
                    }
                )
                .IsValid
        );

    [Fact]
    public void RefusesAnUndefinedType() =>
        Assert.False(
            _validator.Validate(new SessionDevice { Type = (SessionDeviceType)99 }).IsValid
        );

    [Fact]
    public void TheLargestValidDevice_FitsTheColumn() =>
        Assert.True(
            new SessionDevice
            {
                Browser = new string('b', SessionDevice.FIELD_MAX_LENGTH),
                OperatingSystem = new string('o', SessionDevice.FIELD_MAX_LENGTH),
                Type = SessionDeviceType.Desktop,
            }
                .ToStoredValue()
                .Length <= SessionDevice.STORED_MAX_LENGTH
        );
}

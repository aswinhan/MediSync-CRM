using FluentAssertions;
using Modules.Common.Domain.Primitives;
using Xunit;

namespace MediSync.UnitTests;

public sealed class ResultPrimitivesTests
{
    [Fact]
    public void Success_Result_Should_Expose_Value_And_No_Error()
    {
        var result = Result.Success("medisync-active");

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Value.Should().Be("medisync-active");
        result.Error.Should().Be(Error.None);
    }

    [Fact]
    public void Success_Nullable_Result_Should_Expose_Null_Value()
    {
        var result = Result.Success<DateOnly?>(null);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().NotHaveValue();
        result.Error.Should().Be(Error.None);
    }

    [Fact]
    public void Failure_Result_Should_Expose_Typed_Error_And_Throw_On_Value_Access()
    {
        var validationError = Error.Validation("Practitioner.InvalidNpi", "NPI must contain 10 digits.");
        var result = Result.Failure<string>(validationError);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(validationError);
        var valueAction = () => _ = result.Value;
        valueAction.Should().Throw<InvalidOperationException>();
    }
}

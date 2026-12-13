using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Domain.Tests.Common;

public sealed class ResultTests
{
    private static readonly Error SomeError = Error.Conflict("test.conflict", "Conflict.");

    [Fact]
    public void Success_carries_its_value()
    {
        Result<int> result = 42;

        result.IsSuccess.ShouldBeTrue();
        result.Error.ShouldBeNull();
        result.Value.ShouldBe(42);
    }

    [Fact]
    public void Failure_carries_its_error_and_has_no_value()
    {
        Result<int> result = SomeError;

        result.IsFailure.ShouldBeTrue();
        result.Error.ShouldBe(SomeError);
        result.Error.Kind.ShouldBe(ErrorKind.Conflict);
        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Non_generic_result_converts_from_an_error()
    {
        Result result = SomeError;

        result.IsFailure.ShouldBeTrue();
        Result.Success().IsSuccess.ShouldBeTrue();
    }
}

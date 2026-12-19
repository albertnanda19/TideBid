using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Results;

namespace TideBid.UnitTests.BuildingBlocks;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "BuildingBlocks")]
public sealed class ResultTests
{
    [Fact]
    public void Success_WithValue_ReturnsValue()
    {
        var result = Result<string>.Success("saved");

        result.IsSuccess.ShouldBeTrue();
        result.IsFailure.ShouldBeFalse();
        result.Value.ShouldBe("saved");
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void Failure_WithError_ReturnsError()
    {
        var error = Error.Validation("Widget.NameRequired", "Name is required.");
        var result = Result<string>.Failure(error);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Count.ShouldBe(1);
        result.Errors[0].ShouldBe(error);
    }

    [Fact]
    public void Failure_OnFailedResult_WhenAccessingValue_ThrowsInvalidOperationException()
    {
        var result = Result<string>.Failure(Error.Failure("Widget.SaveFailed", "Widget could not be saved."));

        Should.Throw<InvalidOperationException>(() =>
        {
            _ = result.Value;
        });
    }

    [Fact]
    public void Failure_WithErrors_ReturnsAllErrors()
    {
        var first = Error.Validation("Widget.NameRequired", "Name is required.");
        var second = Error.Validation("Widget.CodeRequired", "Code is required.");
        var result = Result<string>.Failure([first, second]);

        result.Errors.Count.ShouldBe(2);
        result.Errors[0].ShouldBe(first);
        result.Errors[1].ShouldBe(second);
    }

    [Fact]
    public void Failure_WhenErrorIsNull_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => Result<string>.Failure((Error)null!));
    }

    [Fact]
    public void Failure_WhenErrorsIsEmpty_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => Result<string>.Failure([]));
    }

    [Fact]
    public void SuccessWithoutValue_ReturnsSuccessResult()
    {
        var result = Result.Success();

        result.IsSuccess.ShouldBeTrue();
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public void FailureWithoutValue_WithError_ReturnsFailureResult()
    {
        var error = Error.NotFound("Widget.NotFound", "Widget was not found.");
        var result = Result.Failure(error);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].ShouldBe(error);
    }
}

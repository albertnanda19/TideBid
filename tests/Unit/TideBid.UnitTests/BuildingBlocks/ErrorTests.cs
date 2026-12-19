using System.Diagnostics.CodeAnalysis;
using Shouldly;
using TideBid.BuildingBlocks.Results;

namespace TideBid.UnitTests.BuildingBlocks;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "BuildingBlocks")]
public sealed class ErrorTests
{
    [Fact]
    public void Validation_WithCodeAndMessage_CreatesValidationError()
    {
        var error = Error.Validation("Widget.NameRequired", "Name is required.");

        error.Code.ShouldBe("Widget.NameRequired");
        error.Message.ShouldBe("Name is required.");
        error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void NotFound_WithCodeAndMessage_CreatesNotFoundError()
    {
        var error = Error.NotFound("Widget.NotFound", "Widget was not found.");

        error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public void Conflict_WithCodeAndMessage_CreatesConflictError()
    {
        var error = Error.Conflict("Widget.AlreadyExists", "Widget already exists.");

        error.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void Failure_WithCodeAndMessage_CreatesFailureError()
    {
        var error = Error.Failure("Widget.SaveFailed", "Widget could not be saved.");

        error.Type.ShouldBe(ErrorType.Failure);
    }

    [Fact]
    public void Validation_WhenCodeIsBlank_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => Error.Validation(" ", "Name is required."));
    }

    [Fact]
    public void Validation_WhenMessageIsNull_ThrowsArgumentNullException()
    {
        Should.Throw<ArgumentNullException>(() => Error.Validation("Widget.NameRequired", null!));
    }

    [Fact]
    public void Validation_WhenMessageIsBlank_ThrowsArgumentException()
    {
        Should.Throw<ArgumentException>(() => Error.Validation("Widget.NameRequired", " "));
    }
}

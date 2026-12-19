using System.Diagnostics.CodeAnalysis;

namespace TideBid.BuildingBlocks.Results;

[SuppressMessage("Design", "CA1000:Do not declare static members on generic types", Justification = "Static factories are the construction API of a generic result type and cannot live on a non-generic host without losing the value type.")]
public sealed class Result<TValue>
{
    private readonly TValue? _value;

    private Result(TValue? value, IReadOnlyList<Error> errors)
    {
        _value = value;
        Errors = errors;
    }

    public bool IsSuccess => Errors.Count == 0;

    public bool IsFailure => !IsSuccess;

    public TValue Value => IsSuccess ? _value! : throw new InvalidOperationException("Cannot access the value of a failed result.");

    public IReadOnlyList<Error> Errors { get; }

    public static Result<TValue> Success(TValue value) => new(value, []);

    public static Result<TValue> Failure(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<TValue>(default, [error]);
    }

    public static Result<TValue> Failure(IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        if (errors.Count == 0)
        {
            throw new ArgumentException("A failed result requires at least one error.", nameof(errors));
        }

        return new Result<TValue>(default, errors);
    }
}

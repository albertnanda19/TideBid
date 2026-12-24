using System.Collections.ObjectModel;
using TideBid.BuildingBlocks.Results;

namespace TideBid.Landing.Domain.Lots;

public readonly record struct LotGrade
{
    private static readonly ReadOnlyCollection<LotGrade> _all =
    [
        new('A'),
        new('B'),
        new('C'),
    ];

    private LotGrade(char value)
    {
        Value = value;
    }

    public char Value { get; }

    public static IReadOnlyList<LotGrade> All => _all;

    public static LotGrade GradeA => _all[0];

    public static LotGrade GradeB => _all[1];

    public static LotGrade GradeC => _all[2];

    public static Result<LotGrade> TryCreate(string? grade)
    {
        if (string.IsNullOrWhiteSpace(grade))
        {
            return Result<LotGrade>.Failure(Error.Validation(
                LotErrorCodes.GradeRequired,
                "Grade is required."));
        }

        string normalized = grade.Trim().ToUpperInvariant();
        if (normalized.Length == 1)
        {
            foreach (var candidate in _all)
            {
                if (candidate.Value == normalized[0])
                {
                    return Result<LotGrade>.Success(candidate);
                }
            }
        }

        return Result<LotGrade>.Failure(Error.Validation(
            LotErrorCodes.GradeUnsupported,
            "Grade must be A, B, or C."));
    }

    internal static LotGrade FromValidated(string grade)
    {
        var result = TryCreate(grade);
        if (result.IsFailure)
        {
            throw new InvalidOperationException("Stored lot grade is not a supported grade.");
        }

        return result.Value;
    }

    public override string ToString() => Value.ToString();
}

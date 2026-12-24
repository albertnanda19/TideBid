namespace TideBid.Landing.Contracts.Lots;

public sealed record CreateLotCommand(
    Guid LandingId,
    string? SpeciesCode,
    string? Grade,
    decimal WeightKg,
    long ReservePricePerKgRupiah,
    string? CreatedBy);

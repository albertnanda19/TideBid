namespace TideBid.Api.Endpoints.Landing;

internal sealed record LotRequest(
    string? SpeciesCode,
    string? Grade,
    decimal WeightKg,
    long ReservePricePerKg);

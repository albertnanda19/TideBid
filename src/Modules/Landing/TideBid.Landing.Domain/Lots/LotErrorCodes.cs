namespace TideBid.Landing.Domain.Lots;

public static class LotErrorCodes
{
    public const string ValidationFailed = "Lot.ValidationFailed";

    public const string IdRequired = "Lot.IdRequired";

    public const string LandingIdRequired = "Lot.LandingIdRequired";

    public const string SpeciesRequired = "Lot.SpeciesRequired";

    public const string SpeciesUnsupported = "Lot.SpeciesUnsupported";

    public const string GradeRequired = "Lot.GradeRequired";

    public const string GradeUnsupported = "Lot.GradeUnsupported";

    public const string WeightNotPositive = "Lot.WeightNotPositive";

    public const string WeightTooLarge = "Lot.WeightTooLarge";

    public const string WeightInvalidScale = "Lot.WeightInvalidScale";

    public const string ReservePriceNotPositive = "Lot.ReservePriceNotPositive";

    public const string ReservePriceTooLarge = "Lot.ReservePriceTooLarge";

    public const string CreatedByRequired = "Lot.CreatedByRequired";

    public const string NotFound = "Lot.NotFound";

    public const string LandingNotFound = "Lot.LandingNotFound";

    public const string AlreadyGraded = "Lot.AlreadyGraded";

    public const string AuctionSessionIdRequired = "Lot.AuctionSessionIdRequired";

    public const string AlreadyScheduled = "Lot.AlreadyScheduled";

    public const string NotScheduled = "Lot.NotScheduled";

    public const string VersionConflict = "Lot.VersionConflict";

    public const string PageInvalid = "Lot.PageInvalid";

    public const string PageSizeInvalid = "Lot.PageSizeInvalid";

    public const string SortInvalid = "Lot.SortInvalid";

    public const string StatusInvalid = "Lot.StatusInvalid";
}

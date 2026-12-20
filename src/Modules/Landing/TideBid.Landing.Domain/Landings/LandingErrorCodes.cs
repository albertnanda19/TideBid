namespace TideBid.Landing.Domain.Landings;

public static class LandingErrorCodes
{
    public const string IdRequired = "Landing.IdRequired";

    public const string ValidationFailed = "Landing.ValidationFailed";

    public const string VesselNameRequired = "Landing.VesselNameRequired";

    public const string VesselNameTooLong = "Landing.VesselNameTooLong";

    public const string VesselNameInvalidCharacters = "Landing.VesselNameInvalidCharacters";

    public const string VesselRegistrationNumberRequired = "Landing.VesselRegistrationNumberRequired";

    public const string VesselRegistrationNumberTooLong = "Landing.VesselRegistrationNumberTooLong";

    public const string VesselRegistrationNumberInvalidCharacters = "Landing.VesselRegistrationNumberInvalidCharacters";

    public const string SkipperNameRequired = "Landing.SkipperNameRequired";

    public const string SkipperNameTooLong = "Landing.SkipperNameTooLong";

    public const string SkipperNameInvalidCharacters = "Landing.SkipperNameInvalidCharacters";

    public const string CatchZoneUnsupported = "Landing.CatchZoneUnsupported";

    public const string LandedAtRequired = "Landing.LandedAtRequired";

    public const string LandedAtInvalidFormat = "Landing.LandedAtInvalidFormat";

    public const string LandedAtMissingOffset = "Landing.LandedAtMissingOffset";

    public const string LandedAtInFuture = "Landing.LandedAtInFuture";

    public const string RecordedByRequired = "Landing.RecordedByRequired";

    public const string CorrectedByRequired = "Landing.CorrectedByRequired";

    public const string SealedByRequired = "Landing.SealedByRequired";

    public const string NotFound = "Landing.NotFound";

    public const string Sealed = "Landing.Sealed";

    public const string VersionConflict = "Landing.VersionConflict";
}

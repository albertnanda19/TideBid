using System.Diagnostics.CodeAnalysis;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using TideBid.BuildingBlocks.Domain;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.PropertyTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingPropertyTests
{
    private static readonly LandingId _id = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Property(MaxTest = 500, Arbitrary = new Type[] { typeof(LandingDeclarationArbitrary) })]
    public bool Replay_ValidOperationSequence_StateEqualsRestoredState(
        LandingDeclaration initial,
        LandingDeclaration[] declarations,
        int[] operations)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(operations);
        var (landing, events, _, _) = Fold(initial, declarations, operations);
        var restored = LandingAggregate.Restore(_id, events);
        return restored.Declaration == landing.Declaration
            && restored.Version == landing.Version
            && restored.IsSealed == landing.IsSealed
            && restored.RecordedBy == landing.RecordedBy
            && restored.RecordedAtUtc == landing.RecordedAtUtc
            && restored.SealedAtUtc == landing.SealedAtUtc;
    }

    [Property(MaxTest = 500, Arbitrary = new Type[] { typeof(LandingDeclarationArbitrary) })]
    public bool SealedLanding_AnyFurtherOperationSequence_DeclarationNeverChangesAfterSeal(
        LandingDeclaration initial,
        LandingDeclaration[] declarations,
        int[] operations)
    {
        ArgumentNullException.ThrowIfNull(declarations);
        ArgumentNullException.ThrowIfNull(operations);
        var (landing, events, sealedDeclaration, _) = Fold(initial, declarations, operations);
        bool noCorrectedAfterSeal = true;
        bool afterSeal = false;
        foreach (var streamEvent in events)
        {
            if (streamEvent is LandingSealed)
            {
                afterSeal = true;
            } else if (afterSeal && streamEvent is LandingCorrected)
            {
                noCorrectedAfterSeal = false;
            }
        }

        return noCorrectedAfterSeal
            && (sealedDeclaration is null || landing.Declaration == sealedDeclaration.Value);
    }

    [Property(MaxTest = 500)]
    public bool NonIsoText_AnyString_ReturnsInvalidFormatOrRequired(string raw)
    {
        var result = LandedAt.TryCreate(raw, _now);
        if (result.IsSuccess)
        {
            return false;
        }

        string code = result.Errors[0].Code;
        if (code == LandingErrorCodes.LandedAtMissingOffset)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(raw)
            ? code == LandingErrorCodes.LandedAtRequired
            : code == LandingErrorCodes.LandedAtInvalidFormat || code == LandingErrorCodes.LandedAtRequired;
    }

    [Property(MaxTest = 500, Arbitrary = new Type[] { typeof(LandingDeclarationArbitrary) })]
    public bool OffsetIsoText_InThePast_IsAccepted(DateTimeOffset value) =>
        value.ToUniversalTime() > _now
            || LandedAt.TryCreate(value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFFK", System.Globalization.CultureInfo.InvariantCulture), _now).IsSuccess;

    private static (LandingAggregate Landing, List<IDomainEvent> Events, LandingDeclaration? SealedDeclaration, long? SealedVersion) Fold(
        LandingDeclaration initial,
        LandingDeclaration[] declarations,
        int[] operations)
    {
        var landing = LandingAggregate.Record(_id, initial, "officer-1", _now).Value;
        var events = landing.DomainEvents.ToList();
        landing.ClearDomainEvents();
        LandingDeclaration? sealedDeclaration = null;
        long? sealedVersion = null;
        void DrainEvents()
        {
            events.AddRange(landing.DomainEvents);
            landing.ClearDomainEvents();
        }

        for (int index = 0; index < operations.Length; index++)
        {
            var declaration = declarations.Length > 0 ? declarations[index % declarations.Length] : initial;
            var at = _now.AddMinutes(index + 1);
            switch (operations[index])
            {
                case 0:
                    var corrected = landing.Correct(declaration, "officer-2", at, landing.Version);
                    if (corrected.IsSuccess)
                    {
                        DrainEvents();
                    } else if (!landing.IsSealed)
                    {
                        throw new InvalidOperationException("Correction failed on an unsealed landing.");
                    }

                    break;
                case 1:
                    var sealedResult = landing.Seal("auctioneer-1", at);
                    if (sealedResult.IsFailure)
                    {
                        throw new InvalidOperationException("Seal failed on a recorded landing.");
                    }

                    DrainEvents();
                    sealedDeclaration ??= landing.Declaration;
                    sealedVersion ??= landing.Version;
                    break;
                default:
                    var identical = landing.Correct(landing.Declaration, "officer-2", at, landing.Version);
                    if (identical.IsSuccess)
                    {
                        DrainEvents();
                    } else if (!landing.IsSealed)
                    {
                        throw new InvalidOperationException("Identical correction failed on an unsealed landing.");
                    }

                    break;
            }

            if (sealedDeclaration is not null && landing.Declaration != sealedDeclaration.Value)
            {
                throw new InvalidOperationException("Sealed landing declaration changed.");
            }
        }

        return (landing, events, sealedDeclaration, sealedVersion);
    }
}

[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "FsCheck arbitrary registration requires a discoverable public type in the test assembly.")]
public static class LandingDeclarationArbitrary
{
    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static Gen<string> VesselNameGen => Gen.Elements("KM Sinar", "KM Baru", " Nusantara Jaya ", "KM Melati");

    private static Gen<string> VesselRegistrationGen => Gen.Elements("REG-001", "REG-002", " 77-ABC ", "REG-77");

    private static Gen<string> SkipperNameGen => Gen.Elements("Budi", "Andi", "Sari", " Dewi ");

    private static Gen<string> CatchZoneGen => Gen.Elements("571", "572", "573", "711", "712", "713", "714", "715", "716", "717", "718");

    private static Gen<string> LandedAtGen => Gen.Elements(
        "2026-01-02T03:00:00Z",
        "2026-01-02T10:00:00+07:00",
        "2026-01-01T23:30:00-02:00",
        "2026-01-02T04:00:00Z");

    private static Gen<LandingDeclaration> DeclarationGen =>
        from vesselName in VesselNameGen
        from vesselRegistration in VesselRegistrationGen
        from skipperName in SkipperNameGen
        from catchZone in CatchZoneGen
        from landedAt in LandedAtGen
        select LandingDeclaration.TryCreate(vesselName, vesselRegistration, skipperName, catchZone, landedAt, _now).Value;

    public static Arbitrary<LandingDeclaration> Declaration() => Arb.From(DeclarationGen);

    public static Arbitrary<int> Operation() => Arb.From(Gen.Choose(0, 2));

    public static Arbitrary<DateTimeOffset> PastDateTimeOffset()
    {
        var gen =
            from minutes in Gen.Choose(-3_000_000, -1500)
            from offsetMinutes in Gen.Choose(-840, 840)
            select new DateTimeOffset(_now.AddMinutes(minutes).DateTime, TimeSpan.FromMinutes(offsetMinutes));
        return Arb.From(gen);
    }
}

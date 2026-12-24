using System.Diagnostics.CodeAnalysis;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.GetLotLabel;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class GetLotLabelHandlerTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _now = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 2, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_WithExistingLot_ReturnsPdfLabel()
    {
        LotLabel? captured = null;
        var lotRepository = Substitute.For<ILotRepository>();
        lotRepository.LoadAsync(_lotId, Arg.Any<CancellationToken>()).Returns(CreateLot());
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns(CreateRecordedLanding());
        var renderer = Substitute.For<ILotLabelRenderer>();
        renderer.RenderAsync(Arg.Do<LotLabel>(label => captured = label), Arg.Any<CancellationToken>())
            .Returns(Result<byte[]>.Success(new byte[] { 1, 2, 3 }));
        var handler = new GetLotLabelHandler(lotRepository, landingRepository, renderer);

        var result = await handler.HandleAsync(new GetLotLabelQuery(_lotId.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Content.ShouldBe(new byte[] { 1, 2, 3 });
        result.Value.ContentType.ShouldBe("application/pdf");
        result.Value.FileName.ShouldBe($"lot-{_lotId.Value}-label.pdf");
        captured.ShouldNotBeNull();
        captured.LotId.ShouldBe(_lotId.Value);
        captured.SpeciesCode.ShouldBe("SKJ");
        captured.SpeciesEnglishName.ShouldBe("Skipjack Tuna");
        captured.SpeciesScientificName.ShouldBe("Katsuwonus pelamis");
        captured.Grade.ShouldBe("C");
        captured.WeightKg.ShouldBe(12.50m);
        captured.LandedAtUtc.ShouldBe(_landedAtUtc);
        captured.VesselName.ShouldBe("KM Sinar Bahari");
        captured.VesselRegistrationNumber.ShouldBe("GT-571-001");
    }

    [Fact]
    public async Task HandleAsync_WhenLotMissing_ReturnsNotFoundWithoutRendering()
    {
        var lotRepository = Substitute.For<ILotRepository>();
        lotRepository.LoadAsync(_lotId, Arg.Any<CancellationToken>()).Returns((Lot?)null);
        var landingRepository = Substitute.For<ILandingRepository>();
        var renderer = Substitute.For<ILotLabelRenderer>();
        var handler = new GetLotLabelHandler(lotRepository, landingRepository, renderer);

        var result = await handler.HandleAsync(new GetLotLabelQuery(_lotId.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.NotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
        await renderer.DidNotReceive().RenderAsync(Arg.Any<LotLabel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenLandingMissing_ReturnsLandingNotFoundWithoutRendering()
    {
        var lotRepository = Substitute.For<ILotRepository>();
        lotRepository.LoadAsync(_lotId, Arg.Any<CancellationToken>()).Returns(CreateLot());
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns((LandingAggregate?)null);
        var renderer = Substitute.For<ILotLabelRenderer>();
        var handler = new GetLotLabelHandler(lotRepository, landingRepository, renderer);

        var result = await handler.HandleAsync(new GetLotLabelQuery(_lotId.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.LandingNotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
        await renderer.DidNotReceive().RenderAsync(Arg.Any<LotLabel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WithEmptyId_ReturnsIdRequiredWithoutLoading()
    {
        var lotRepository = Substitute.For<ILotRepository>();
        var landingRepository = Substitute.For<ILandingRepository>();
        var renderer = Substitute.For<ILotLabelRenderer>();
        var handler = new GetLotLabelHandler(lotRepository, landingRepository, renderer);

        var result = await handler.HandleAsync(new GetLotLabelQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.IdRequired);
        await lotRepository.DidNotReceive().LoadAsync(Arg.Any<LotId>(), Arg.Any<CancellationToken>());
        await landingRepository.DidNotReceive().LoadAsync(Arg.Any<LandingId>(), Arg.Any<CancellationToken>());
        await renderer.DidNotReceive().RenderAsync(Arg.Any<LotLabel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenRendererFails_PropagatesRendererError()
    {
        var lotRepository = Substitute.For<ILotRepository>();
        lotRepository.LoadAsync(_lotId, Arg.Any<CancellationToken>()).Returns(CreateLot());
        var landingRepository = Substitute.For<ILandingRepository>();
        landingRepository.LoadAsync(_landingId, Arg.Any<CancellationToken>()).Returns(CreateRecordedLanding());
        var renderer = Substitute.For<ILotLabelRenderer>();
        var failure = Result<byte[]>.Failure(Error.Failure(
            LotLabelErrorCodes.BaseUrlInvalid,
            "PublicWeb:BaseUrl is not configured."));
        renderer.RenderAsync(Arg.Any<LotLabel>(), Arg.Any<CancellationToken>()).Returns(failure);
        var handler = new GetLotLabelHandler(lotRepository, landingRepository, renderer);

        var result = await handler.HandleAsync(new GetLotLabelQuery(_lotId.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotLabelErrorCodes.BaseUrlInvalid);
        result.Errors[0].Type.ShouldBe(ErrorType.Failure);
    }

    private static Lot CreateLot()
    {
        var declaration = LotDeclaration.TryCreate("SKJ", "C", 12.50m, 30000L).Value;
        var lot = Lot.Register(_lotId, _landingId, declaration.Species, declaration.Weight, declaration.ReservePricePerKg, "officer-1", _now).Value;
        lot.AssignGrade(declaration.Grade, "officer-1", _now).ShouldBeOfType<Result>();
        return lot;
    }

    private static LandingAggregate CreateRecordedLanding()
    {
        var declaration = LandingDeclaration.TryCreate("KM Sinar Bahari", "GT-571-001", "Budi Santoso", "571", "2026-01-02T03:00:00Z", _now).Value;
        var landing = LandingAggregate.Record(_landingId, declaration, "officer-1", _now).Value;
        landing.ClearDomainEvents();
        return landing;
    }
}

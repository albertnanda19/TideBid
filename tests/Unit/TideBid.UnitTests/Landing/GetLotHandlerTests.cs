using System.Diagnostics.CodeAnalysis;
using NSubstitute;
using Shouldly;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.GetLot;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Landings;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class GetLotHandlerTests
{
    private static readonly LotId _lotId = LotId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));

    private static readonly LandingId _landingId = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"));

    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_WithExistingLot_ReturnsLotResponse()
    {
        var repository = Substitute.For<ILotRepository>();
        repository.LoadAsync(_lotId, Arg.Any<CancellationToken>()).Returns(CreateLot());
        var handler = new GetLotHandler(repository);

        var result = await handler.HandleAsync(new GetLotQuery(_lotId.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.LotId.ShouldBe(_lotId.Value);
        result.Value.LandingId.ShouldBe(_landingId.Value);
        result.Value.SpeciesCode.ShouldBe("SKJ");
        result.Value.Grade.ShouldBe("C");
        result.Value.WeightKg.ShouldBe(12.50m);
        result.Value.ReservePricePerKgRupiah.ShouldBe(30000L);
        result.Value.Version.ShouldBe(2);
        result.Value.CreatedAtUtc.ShouldBe(_createdAtUtc);
    }

    [Fact]
    public async Task HandleAsync_WhenLotMissing_ReturnsNotFound()
    {
        var repository = Substitute.For<ILotRepository>();
        repository.LoadAsync(_lotId, Arg.Any<CancellationToken>()).Returns((Lot?)null);
        var handler = new GetLotHandler(repository);

        var result = await handler.HandleAsync(new GetLotQuery(_lotId.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.NotFound);
        result.Errors[0].Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task HandleAsync_WithEmptyId_ReturnsIdRequiredWithoutLoading()
    {
        var repository = Substitute.For<ILotRepository>();
        var handler = new GetLotHandler(repository);

        var result = await handler.HandleAsync(new GetLotQuery(Guid.Empty), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.IdRequired);
        await repository.DidNotReceive().LoadAsync(Arg.Any<LotId>(), Arg.Any<CancellationToken>());
    }

    private static Lot CreateLot()
    {
        var declaration = LotDeclaration.TryCreate("SKJ", "C", 12.50m, 30000L).Value;
        var lot = Lot.Register(_lotId, _landingId, declaration.Species, declaration.Weight, declaration.ReservePricePerKg, "officer-1", _createdAtUtc).Value;
        lot.AssignGrade(declaration.Grade, "officer-1", _createdAtUtc).ShouldBeOfType<Result>();
        return lot;
    }
}

using System.Diagnostics.CodeAnalysis;
using NSubstitute;
using Shouldly;
using TideBid.Landing.Application.ListLots;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Domain.Lots;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-03")]
public sealed class ListLotsHandlerTests
{
    private static readonly DateTimeOffset _createdAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 2, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task HandleAsync_WithValidQuery_ReturnsMappedPage()
    {
        var repository = Substitute.For<ILotListRepository>();
        repository.ListAsync(2, 10, true, LotListStatus.Available, Arg.Any<CancellationToken>())
            .Returns(new LotListPage([CreateRow()], 21));
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(2, 10, "-createdAtUtc", "available"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Page.ShouldBe(2);
        result.Value.PageSize.ShouldBe(10);
        result.Value.TotalCount.ShouldBe(21);
        var item = result.Value.Items.Single();
        item.SpeciesCode.ShouldBe("SKJ");
        item.SpeciesEnglishName.ShouldBe("Skipjack Tuna");
        item.SpeciesScientificName.ShouldBe("Katsuwonus pelamis");
        item.Grade.ShouldBe("A");
        item.Status.ShouldBe(LotListStatus.Available);
        item.VesselName.ShouldBe("KM Sinar");
        item.CatchZoneCode.ShouldBe("571");
        item.LandedAtUtc.ShouldBe(_landedAtUtc);
    }

    [Theory]
    [InlineData("createdAtUtc", false)]
    [InlineData("-createdAtUtc", true)]
    [InlineData(null, true)]
    public async Task HandleAsync_WithSort_PassesDescendingFlag(string? sort, bool expectedDescending)
    {
        var repository = Substitute.For<ILotListRepository>();
        repository.ListAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new LotListPage([], 0));
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(1, 20, sort, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        await repository.Received(1).ListAsync(1, 20, expectedDescending, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPageBelowOne_ReturnsPageInvalidWithoutLoading()
    {
        var repository = Substitute.For<ILotListRepository>();
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(0, 20, null, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.PageInvalid);
        await repository.DidNotReceive().ListAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public async Task HandleAsync_WhenPageSizeOutOfRange_ReturnsPageSizeInvalid(int pageSize)
    {
        var repository = Substitute.For<ILotListRepository>();
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(1, pageSize, null, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.PageSizeInvalid);
    }

    [Fact]
    public async Task HandleAsync_WhenSortUnsupported_ReturnsSortInvalid()
    {
        var repository = Substitute.For<ILotListRepository>();
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(1, 20, "vesselName", null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.SortInvalid);
    }

    [Fact]
    public async Task HandleAsync_WhenStatusUnsupported_ReturnsStatusInvalid()
    {
        var repository = Substitute.For<ILotListRepository>();
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(1, 20, null, "Sold"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors[0].Code.ShouldBe(LotErrorCodes.StatusInvalid);
    }

    [Fact]
    public async Task HandleAsync_WithAllInvalidValues_AggregatesEveryError()
    {
        var repository = Substitute.For<ILotListRepository>();
        var handler = new ListLotsHandler(repository);

        var result = await handler.HandleAsync(new GetLotsQuery(0, 101, "name", "Sold"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Errors.Select(error => error.Code).ShouldBe(
            [LotErrorCodes.PageInvalid, LotErrorCodes.PageSizeInvalid, LotErrorCodes.SortInvalid, LotErrorCodes.StatusInvalid]);
    }

    private static LotListRow CreateRow() => new(
        Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"),
        Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ac"),
        "SKJ",
        "A",
        12.50m,
        30000L,
        2L,
        _createdAtUtc,
        LotListStatus.Available,
        "KM Sinar",
        "571",
        _landedAtUtc);
}

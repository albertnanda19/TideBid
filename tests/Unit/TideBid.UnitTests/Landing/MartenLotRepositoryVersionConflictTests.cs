using System.Diagnostics.CodeAnalysis;
using JasperFx;
using JasperFx.Events;
using Marten.Exceptions;
using Npgsql;
using Shouldly;
using TideBid.Landing.Domain.Lots;
using TideBid.Landing.Infrastructure;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-02")]
public sealed class MartenLotRepositoryVersionConflictTests
{
    private const string UniqueViolationSqlState = "23505";

    [Fact]
    public void IsVersionConflict_WithConcurrencyException_ReturnsTrue()
    {
        MartenLotRepository.IsVersionConflict(new ConcurrencyException("The lot or landing was changed.")).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithWrappedUniqueViolationPostgresException_ReturnsTrue()
    {
        using var command = new NpgsqlCommand();
        var exception = new MartenCommandException(
            command,
            new PostgresException("duplicate key value", "ERROR", "ERROR", UniqueViolationSqlState));

        MartenLotRepository.IsVersionConflict(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithExistingStreamIdCollisionException_ReturnsTrue()
    {
        MartenLotRepository.IsVersionConflict(
            new ExistingStreamIdCollisionException(Guid.NewGuid())).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithConnectionFailure_ReturnsFalse()
    {
        MartenLotRepository.IsVersionConflict(new NpgsqlException("Connection refused.")).ShouldBeFalse();
    }

    [Fact]
    public void IsVersionConflict_WithEventStreamUnexpectedMaxEventIdException_ReturnsTrue()
    {
        MartenLotRepository.IsVersionConflict(
            new EventStreamUnexpectedMaxEventIdException(Guid.NewGuid(), typeof(Lot), 1, 2)).ShouldBeTrue();
    }
}

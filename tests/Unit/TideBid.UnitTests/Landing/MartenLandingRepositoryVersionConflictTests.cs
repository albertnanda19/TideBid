using System.Diagnostics.CodeAnalysis;
using JasperFx;
using JasperFx.Events;
using Marten.Exceptions;
using Npgsql;
using Shouldly;
using TideBid.Landing.Infrastructure;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class MartenLandingRepositoryVersionConflictTests
{
    private const string UniqueViolationSqlState = "23505";

    [Fact]
    public void IsVersionConflict_WithConcurrencyException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(new ConcurrencyException("The landing was changed.")).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithEventStreamUnexpectedMaxEventIdException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(
            new EventStreamUnexpectedMaxEventIdException(Guid.NewGuid(), typeof(LandingAggregate), 1, 2)).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithStreamLockedException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(
            new StreamLockedException(Guid.NewGuid(), new InvalidOperationException("The stream is locked."))).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithExistingStreamIdCollisionException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(
            new ExistingStreamIdCollisionException(Guid.NewGuid())).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithUniqueViolationPostgresException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(
            new PostgresException("duplicate key value", "ERROR", "ERROR", UniqueViolationSqlState)).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithWrappedConcurrencyException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(
            new InvalidOperationException("Save failed.", new ConcurrencyException("The landing was changed."))).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithMartenCommandExceptionWrappingStreamConflict_ReturnsTrue()
    {
        using var command = new NpgsqlCommand();
        var exception = new MartenCommandException(
            command,
            new EventStreamUnexpectedMaxEventIdException(Guid.NewGuid(), typeof(LandingAggregate), 1, 2));

        MartenLandingRepository.IsVersionConflict(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithAggregateExceptionContainingConcurrencyException_ReturnsTrue()
    {
        MartenLandingRepository.IsVersionConflict(
            new AggregateException(new ConcurrencyException("The landing was changed."))).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithWrappedUniqueViolationPostgresException_ReturnsTrue()
    {
        using var command = new NpgsqlCommand();
        var exception = new MartenCommandException(
            command,
            new PostgresException("duplicate key value", "ERROR", "ERROR", UniqueViolationSqlState));

        MartenLandingRepository.IsVersionConflict(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsVersionConflict_WithConnectionFailure_ReturnsFalse()
    {
        MartenLandingRepository.IsVersionConflict(new NpgsqlException("Connection refused.")).ShouldBeFalse();
    }

    [Fact]
    public void IsVersionConflict_WithNonUniqueViolationPostgresException_ReturnsFalse()
    {
        MartenLandingRepository.IsVersionConflict(
            new PostgresException("invalid password", "FATAL", "FATAL", "28000")).ShouldBeFalse();
    }

    [Fact]
    public void IsVersionConflict_WithUnrelatedException_ReturnsFalse()
    {
        MartenLandingRepository.IsVersionConflict(new InvalidOperationException("Unexpected state.")).ShouldBeFalse();
    }

    [Fact]
    public void IsVersionConflict_WithDocumentAlreadyExistsException_ReturnsFalse()
    {
        MartenLandingRepository.IsVersionConflict(
            new DocumentAlreadyExistsException(typeof(LandingAggregate), Guid.NewGuid())).ShouldBeFalse();
    }
}

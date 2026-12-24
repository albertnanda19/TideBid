using System.Diagnostics.CodeAnalysis;
using JasperFx;
using Npgsql;
using Shouldly;
using TideBid.Api.Idempotency;

namespace TideBid.IntegrationTests.Idempotency;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Idempotency")]
[Trait("Requirement", "NFR-06")]
public sealed class IdempotencyClaimCollisionTests
{
    [Fact]
    public void IsClaimCollision_DocumentAlreadyExists_ReturnsTrue()
    {
        var exception = new DocumentAlreadyExistsException(typeof(IdempotencyRecord), "scope-key");

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsClaimCollision_WrappedDocumentAlreadyExists_ReturnsTrue()
    {
        var exception = new InvalidOperationException(
            "Save failed.",
            new DocumentAlreadyExistsException(typeof(IdempotencyRecord), "scope-key"));

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsClaimCollision_UniqueViolationPostgresException_ReturnsTrue()
    {
        var exception = new PostgresException("duplicate key value violates unique constraint", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation);

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsClaimCollision_WrappedUniqueViolation_ReturnsTrue()
    {
        var inner = new PostgresException("duplicate key value violates unique constraint", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation);
        var exception = new NpgsqlException("Failed to write parameters.", inner);

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeTrue();
    }

    [Fact]
    public void IsClaimCollision_CheckViolationPostgresException_ReturnsFalse()
    {
        var exception = new PostgresException("violates check constraint", "ERROR", "ERROR", PostgresErrorCodes.CheckViolation);

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeFalse();
    }

    [Fact]
    public void IsClaimCollision_ConnectionFailure_ReturnsFalse()
    {
        var exception = new NpgsqlException("Connection reset by peer.");

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeFalse();
    }

    [Fact]
    public void IsClaimCollision_UnrelatedException_ReturnsFalse()
    {
        var exception = new InvalidOperationException("Something else failed.");

        MartenIdempotencyStore.IsClaimCollision(exception).ShouldBeFalse();
    }
}

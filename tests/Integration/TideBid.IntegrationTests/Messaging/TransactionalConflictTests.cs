using System.Diagnostics.CodeAnalysis;
using JasperFx;
using JasperFx.Events;
using Marten;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Shouldly;
using TideBid.Api.Errors;
using TideBid.BuildingBlocks.Results;
using Wolverine;

namespace TideBid.IntegrationTests.Messaging;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The tests intentionally capture transactional exceptions to assert conflict mapping.")]
[Trait("Category", "Messaging")]
[Trait("Requirement", "FR-03")]
public sealed class TransactionalConflictTests
{
    private const string UniqueViolationSqlState = "23505";

    [Fact]
    public void TryMap_WithConcurrencyException_ReturnsConflict()
    {
        TransactionalConflictErrorMapper.TryMap(new ConcurrencyException("The stream was changed."), out var error)
            .ShouldBeTrue();
        error.ShouldNotBeNull();
        error.Type.ShouldBe(ErrorType.Conflict);
        error.Code.ShouldBe(TransactionalConflictErrorMapper.ConflictCode);
    }

    [Fact]
    public void TryMap_WithStreamVersionConflict_ReturnsConflict()
    {
        var exception = new EventStreamUnexpectedMaxEventIdException(
            Guid.NewGuid(), typeof(OutboxStreamProbeRecorded), 1, 5);

        TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeTrue();
        error!.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void TryMap_WithUniqueViolation_ReturnsConflict()
    {
        var exception = new PostgresException("duplicate key value", "ERROR", "ERROR", UniqueViolationSqlState);

        TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeTrue();
        error!.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void TryMap_WithWrappedConflict_ReturnsConflict()
    {
        var exception = new InvalidOperationException(
            "The transactional handler failed.",
            new ConcurrencyException("The stream was changed."));

        TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeTrue();
        error!.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void TryMap_WithAggregateConflict_ReturnsConflict()
    {
        var exception = new AggregateException(new ConcurrencyException("The stream was changed."));

        TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeTrue();
        error!.Type.ShouldBe(ErrorType.Conflict);
    }

    [Fact]
    public void TryMap_WithUnrelatedException_ReturnsFalse()
    {
        TransactionalConflictErrorMapper.TryMap(new InvalidOperationException("Unexpected state."), out var error)
            .ShouldBeFalse();
        error.ShouldBeNull();
    }

    [Fact]
    public void TryMap_WithNonUniquePostgresException_ReturnsFalse()
    {
        var exception = new PostgresException("invalid password", "FATAL", "FATAL", "28000");

        TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeFalse();
        error.ShouldBeNull();
    }

    [Fact]
    public void TryMap_WithConnectionFailure_ReturnsFalse()
    {
        TransactionalConflictErrorMapper.TryMap(new NpgsqlException("Connection refused."), out var error)
            .ShouldBeFalse();
        error.ShouldBeNull();
    }

    [Fact]
    public async Task GlobalHandler_WithTransactionalConflict_Returns409Problem()
    {
        var (status, body) = await ExecuteGlobalHandlerAsync(new ConcurrencyException("The stream was changed."));

        status.ShouldBe(StatusCodes.Status409Conflict);
        body.ShouldContain(TransactionalConflictErrorMapper.ConflictCode);
    }

    [Fact]
    public async Task GlobalHandler_WithUnrelatedException_Returns500Problem()
    {
        var (status, body) = await ExecuteGlobalHandlerAsync(new InvalidOperationException("Unexpected state."));

        status.ShouldBe(StatusCodes.Status500InternalServerError);
        body.ShouldContain("Server.UnhandledException");
    }

    [Fact]
    public async Task ResultPath_WithMappedConflict_Returns409Problem()
    {
        TransactionalConflictErrorMapper.TryMap(new ConcurrencyException("The stream was changed."), out var error)
            .ShouldBeTrue();
        var result = Result.Failure(error!);

        using var body = new MemoryStream();
        var httpContext = CreateHttpContext(body);
        await result.ToProblemResult(httpContext).ExecuteAsync(httpContext);

        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        body.Position = 0;
        using var reader = new StreamReader(body, leaveOpen: true);
        (await reader.ReadToEndAsync(TestContext.Current.CancellationToken)).ShouldContain(TransactionalConflictErrorMapper.ConflictCode);
    }

    [Fact]
    public async Task AppendStaleVersion_RealPostgresConflictMapsTo409()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var streamId = Guid.NewGuid();

        using var host = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, _ => { });
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using (var seed = store.LightweightSession())
            {
                seed.Events.Append(streamId, 1, new OutboxStreamProbeRecorded(streamId));
                await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            var exception = await Should.ThrowAsync<Exception>(async () =>
                await bus.InvokeAsync(new AppendOutboxStreamProbe(streamId, 5), TestContext.Current.CancellationToken).ConfigureAwait(false));

            TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeTrue();
            error!.Type.ShouldBe(ErrorType.Conflict);

            var (status, body) = await ExecuteGlobalHandlerAsync(exception);
            status.ShouldBe(StatusCodes.Status409Conflict);
            body.ShouldContain(TransactionalConflictErrorMapper.ConflictCode);

            using var verify = store.LightweightSession();
            var stream = await verify.Events.FetchStreamAsync(streamId, token: TestContext.Current.CancellationToken);
            stream.Count.ShouldBe(1);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
        }
    }

    [Fact]
    public async Task StoreDuplicateCode_RealPostgresUniqueViolationMapsTo409()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        string code = $"CODE-{suffix}";

        using var host = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, _ => { });
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.InvokeAsync(new StoreOutboxProbeDocument(firstId, code), TestContext.Current.CancellationToken);

            var exception = await Should.ThrowAsync<Exception>(async () =>
                await bus.InvokeAsync(new StoreOutboxProbeDocument(secondId, code), TestContext.Current.CancellationToken).ConfigureAwait(false));

            TransactionalConflictErrorMapper.TryMap(exception, out var error).ShouldBeTrue();
            error!.Type.ShouldBe(ErrorType.Conflict);

            var (status, body) = await ExecuteGlobalHandlerAsync(exception);
            status.ShouldBe(StatusCodes.Status409Conflict);
            body.ShouldContain(TransactionalConflictErrorMapper.ConflictCode);

            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            (await session.LoadAsync<OutboxProbeDocument>(firstId, TestContext.Current.CancellationToken)).ShouldNotBeNull();
            (await session.LoadAsync<OutboxProbeDocument>(secondId, TestContext.Current.CancellationToken)).ShouldBeNull();
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
        }
    }

    private static DefaultHttpContext CreateHttpContext(MemoryStream body)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = "/api/v1/outbox-test";
        httpContext.Response.Body = body;
        httpContext.RequestServices = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        return httpContext;
    }

    private static async Task<(int StatusCode, string Body)> ExecuteGlobalHandlerAsync(Exception exception)
    {
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance);
        using var body = new MemoryStream();
        var httpContext = CreateHttpContext(body);
        await handler.TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken).ConfigureAwait(false);
        body.Position = 0;
        using var reader = new StreamReader(body, leaveOpen: true);

        return (httpContext.Response.StatusCode, await reader.ReadToEndAsync().ConfigureAwait(false));
    }
}

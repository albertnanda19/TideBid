using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Wolverine;
using Wolverine.RabbitMQ;

namespace TideBid.IntegrationTests.Messaging;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The test intentionally captures any escaped exception to assert the transactional rollback shape.")]
[Trait("Category", "Messaging")]
[Trait("Requirement", "FR-03")]
public sealed class OutboxAtomicityTests
{
    [Fact]
    public async Task RecordProbe_StoreAndPublishCommitTogetherAndDeliver()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var runId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        string code = $"CODE-{suffix}";

        using var host = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, options =>
        {
            options.PublishMessage<OutboxProbeEvent>().ToRabbitQueue(queueName);
            options.ListenToRabbitQueue(queueName);
        });
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.InvokeAsync(new RecordOutboxProbe(documentId, runId, code), TestContext.Current.CancellationToken);

            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            var saved = await session.LoadAsync<OutboxProbeDocument>(documentId, TestContext.Current.CancellationToken);
            saved.ShouldNotBeNull();
            saved.Code.ShouldBe(code);

            await OutboxTestHost.WaitUntilAsync(() => OutboxProbeRecorder.EffectCount(runId) == 1, "probe event delivery after transactional commit");
            OutboxProbeRecorder.AttemptCount(runId).ShouldBe(1);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
        }
    }

    [Fact]
    public async Task RecordRollbackProbe_UniqueViolationRollsBackDocumentAndMessage()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var runId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        var existingId = Guid.NewGuid();
        string takenCode = $"TAKEN-{suffix}";
        string newCode = $"NEW-{suffix}";

        using var host = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, options =>
        {
            options.PublishMessage<OutboxProbeEvent>().ToRabbitQueue(queueName);
            options.ListenToRabbitQueue(queueName);
        });
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using (var seed = store.LightweightSession())
            {
                seed.Store(new OutboxProbeDocument { Id = existingId, Code = takenCode });
                await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            var exception = await Should.ThrowAsync<Exception>(async () =>
                await bus.InvokeAsync(new RecordOutboxRollbackProbe(documentId, runId, newCode, takenCode), TestContext.Current.CancellationToken).ConfigureAwait(false));
            exception.ShouldNotBeNull();

            using var verify = store.LightweightSession();
            (await verify.LoadAsync<OutboxProbeDocument>(documentId, TestContext.Current.CancellationToken)).ShouldBeNull();
            (await OutboxTestHost.QueueMessageCountAsync(rabbitMq, queueName)).ShouldBe(0);
            OutboxProbeRecorder.AttemptCount(runId).ShouldBe(0);
            OutboxProbeRecorder.EffectCount(runId).ShouldBe(0);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
        }
    }
}

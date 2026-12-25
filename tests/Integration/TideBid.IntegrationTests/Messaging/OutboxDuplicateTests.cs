using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Wolverine;
using Wolverine.RabbitMQ;

namespace TideBid.IntegrationTests.Messaging;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Messaging")]
[Trait("Requirement", "FR-03")]
public sealed class OutboxDuplicateTests
{
    [Fact]
    public async Task DuplicateEvent_SameBusinessId_AppliesEffectOnce()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var runId = Guid.NewGuid();
        var eventId = Guid.NewGuid();
        var message = new DuplicateOutboxProbeEvent(eventId, runId);

        using var host = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, options =>
        {
            options.PublishMessage<DuplicateOutboxProbeEvent>().ToRabbitQueue(queueName);
            options.ListenToRabbitQueue(queueName);
        });
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

            await bus.PublishAsync(message);
            await OutboxTestHost.WaitUntilAsync(() => OutboxProbeRecorder.EffectCount(runId) == 1, "first duplicate probe delivery");

            await bus.PublishAsync(message);
            await OutboxTestHost.WaitUntilAsync(() => OutboxProbeRecorder.AttemptCount(runId) >= 2, "second duplicate probe delivery");

            OutboxProbeRecorder.EffectCount(runId).ShouldBe(1);

            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            (await session.LoadAsync<OutboxProcessedDocument>(eventId, TestContext.Current.CancellationToken)).ShouldNotBeNull();
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
        }
    }
}

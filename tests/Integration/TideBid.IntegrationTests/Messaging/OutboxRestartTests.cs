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
public sealed class OutboxRestartTests
{
    [Fact]
    public async Task RecordProbe_PublishedBeforeRestart_DeliversAfterRestartWithoutDuplication()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var runId = Guid.NewGuid();
        var documentId = Guid.NewGuid();
        string code = $"CODE-{suffix}";

        void Configure(Wolverine.WolverineOptions options)
        {
            options.PublishMessage<OutboxProbeEvent>().ToRabbitQueue(queueName);
            options.ListenToRabbitQueue(queueName);
        }

        using (var firstHost = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, Configure))
        {
            await firstHost.StartAsync(TestContext.Current.CancellationToken);
            using var scope = firstHost.Services.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.InvokeAsync(new RecordOutboxProbe(documentId, runId, code), TestContext.Current.CancellationToken);

            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            var saved = await session.LoadAsync<OutboxProbeDocument>(documentId, TestContext.Current.CancellationToken);
            saved.ShouldNotBeNull();
            saved.Code.ShouldBe(code);
            await firstHost.StopAsync(TestContext.Current.CancellationToken);
        }

        int brokerCount = await OutboxTestHost.QueueMessageCountAsync(rabbitMq, queueName);
        (brokerCount is 0 or 1).ShouldBeTrue($"Broker must hold at most the single probe message after restart, held {brokerCount}.");

        using var secondHost = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, Configure);
        await secondHost.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            await OutboxTestHost.WaitUntilAsync(() => OutboxProbeRecorder.EffectCount(runId) == 1, "probe event delivery after publisher restart");
            OutboxProbeRecorder.AttemptCount(runId).ShouldBe(1);

            using var scope = secondHost.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            using var session = store.LightweightSession();
            var saved = await session.LoadAsync<OutboxProbeDocument>(documentId, TestContext.Current.CancellationToken);
            saved.ShouldNotBeNull();
            saved.Code.ShouldBe(code);
        } finally
        {
            await secondHost.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
        }
    }
}

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Wolverine;
using Wolverine.RabbitMQ;

namespace TideBid.IntegrationTests.Messaging;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Messaging")]
[Trait("Requirement", "FR-03")]
public sealed class OutboxDeadLetterTests
{
    [Fact]
    public async Task FailingConsumer_RetriesThenMovesMessageToDeadLetterQueue()
    {
        var (postgres, rabbitMq) = OutboxTestHost.RequireConnections();
        string suffix = OutboxTestHost.NewSuffix();
        string queueName = $"outbox_test_{suffix}";
        string deadLetterQueueName = $"outbox_test_{suffix}_dlq";
        string eventsSchema = $"outbox_test_{suffix}";
        string wolverineSchema = $"outbox_test_{suffix}_wlvn";
        var runId = Guid.NewGuid();
        var documentId = Guid.NewGuid();

        using var host = OutboxTestHost.CreateHost(postgres, rabbitMq, eventsSchema, wolverineSchema, options =>
        {
            options.PublishMessage<OutboxFailingEvent>().ToRabbitQueue(queueName);
            options.ListenToRabbitQueue(queueName)
                .DeadLetterQueueing(new DeadLetterQueue(deadLetterQueueName));
        });
        await host.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            using var scope = host.Services.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            await bus.InvokeAsync(new RecordOutboxFailingProbe(documentId, runId, $"CODE-{suffix}"), TestContext.Current.CancellationToken);

            await OutboxTestHost.WaitUntilAsync(() => OutboxProbeRecorder.AttemptCount(runId) >= 2, "consumer retry attempts", timeoutSeconds: 60);
            await OutboxTestHost.WaitUntilAsync(
                async () => await OutboxTestHost.QueueMessageCountAsync(rabbitMq, deadLetterQueueName).ConfigureAwait(false) >= 1,
                "dead letter arrival",
                timeoutSeconds: 60);

            string? body = await OutboxTestHost.BasicGetBodyAsync(rabbitMq, deadLetterQueueName);
            body.ShouldNotBeNull();
            body.ShouldContain(runId.ToString());
            OutboxProbeRecorder.AttemptCount(runId).ShouldBeGreaterThanOrEqualTo(2);
        } finally
        {
            await host.StopAsync(TestContext.Current.CancellationToken);
            await OutboxTestHost.DropSchemasAsync(postgres, eventsSchema, wolverineSchema);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, queueName);
            await OutboxTestHost.DeleteQueueIfExistsAsync(rabbitMq, deadLetterQueueName);
        }
    }
}

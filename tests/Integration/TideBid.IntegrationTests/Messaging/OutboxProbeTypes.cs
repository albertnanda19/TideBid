using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Marten;
using Wolverine;

[assembly: SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Wolverine discovers only public handler and message types in this test assembly.")]

namespace TideBid.IntegrationTests.Messaging;

public sealed record RecordOutboxProbe(Guid Id, Guid RunId, string Code);

public sealed record RecordOutboxRollbackProbe(Guid Id, Guid RunId, string NewCode, string ExistingCode);

public sealed record RecordOutboxFailingProbe(Guid Id, Guid RunId, string Code);

public sealed record StoreOutboxProbeDocument(Guid Id, string Code);

public sealed record AppendOutboxStreamProbe(Guid StreamId, long ExpectedAfter);

public sealed record OutboxProbeEvent(Guid EventId, Guid RunId, Guid DocumentId);

public sealed record DuplicateOutboxProbeEvent(Guid EventId, Guid RunId);

public sealed record OutboxFailingEvent(Guid RunId);

public sealed record OutboxStreamProbeRecorded(Guid StreamId);

public sealed class OutboxProbeDocument
{
    public Guid Id { get; set; }

    public string Code { get; set; } = string.Empty;
}

public sealed class OutboxProcessedDocument
{
    public Guid Id { get; set; }
}

public static class OutboxProbeRecorder
{
    private static readonly ConcurrentDictionary<Guid, int> _attempts = [];

    private static readonly ConcurrentDictionary<Guid, int> _effects = [];

    public static void RecordAttempt(Guid runId) =>
        _attempts.AddOrUpdate(runId, 1, (key, count) => count + 1);

    public static void RecordEffect(Guid runId) =>
        _effects.AddOrUpdate(runId, 1, (key, count) => count + 1);

    public static int AttemptCount(Guid runId) =>
        _attempts.TryGetValue(runId, out int count) ? count : 0;

    public static int EffectCount(Guid runId) =>
        _effects.TryGetValue(runId, out int count) ? count : 0;
}

public static class RecordOutboxProbeHandler
{
    public static async Task Handle(RecordOutboxProbe command, IDocumentSession session, IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(bus);
        session.Store(new OutboxProbeDocument { Id = command.Id, Code = command.Code });
        await bus.PublishAsync(new OutboxProbeEvent(command.Id, command.RunId, command.Id)).ConfigureAwait(false);
    }
}

public static class RecordOutboxRollbackProbeHandler
{
    public static async Task Handle(RecordOutboxRollbackProbe command, IDocumentSession session, IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(bus);
        session.Store(new OutboxProbeDocument { Id = command.Id, Code = command.NewCode });
        await bus.PublishAsync(new OutboxProbeEvent(command.Id, command.RunId, command.Id)).ConfigureAwait(false);
        session.Store(new OutboxProbeDocument { Id = Guid.NewGuid(), Code = command.ExistingCode });
    }
}

public static class RecordOutboxFailingProbeHandler
{
    public static async Task Handle(RecordOutboxFailingProbe command, IDocumentSession session, IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(bus);
        session.Store(new OutboxProbeDocument { Id = command.Id, Code = command.Code });
        await bus.PublishAsync(new OutboxFailingEvent(command.RunId)).ConfigureAwait(false);
    }
}

public static class StoreOutboxProbeDocumentHandler
{
    public static Task Handle(StoreOutboxProbeDocument command, IDocumentSession session)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Store(new OutboxProbeDocument { Id = command.Id, Code = command.Code });
        return Task.CompletedTask;
    }
}

public static class AppendOutboxStreamProbeHandler
{
    public static Task Handle(AppendOutboxStreamProbe command, IDocumentSession session)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(session);
        session.Events.Append(command.StreamId, command.ExpectedAfter, new OutboxStreamProbeRecorded(command.StreamId));
        return Task.CompletedTask;
    }
}

public static class ProbeEventConsumer
{
    public static Task Handle(OutboxProbeEvent message)
    {
        ArgumentNullException.ThrowIfNull(message);
        OutboxProbeRecorder.RecordAttempt(message.RunId);
        OutboxProbeRecorder.RecordEffect(message.RunId);
        return Task.CompletedTask;
    }
}

public static class DuplicateProbeConsumer
{
    public static async Task Handle(DuplicateOutboxProbeEvent message, IDocumentSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(session);
        OutboxProbeRecorder.RecordAttempt(message.RunId);
        var processed = await session.LoadAsync<OutboxProcessedDocument>(message.EventId, cancellationToken).ConfigureAwait(false);
        if (processed is not null)
        {
            return;
        }

        session.Store(new OutboxProcessedDocument { Id = message.EventId });
        OutboxProbeRecorder.RecordEffect(message.RunId);
    }
}

public static class FailingEventConsumer
{
    public static Task Handle(OutboxFailingEvent message)
    {
        ArgumentNullException.ThrowIfNull(message);
        OutboxProbeRecorder.RecordAttempt(message.RunId);
        throw new InvalidOperationException("Outbox test consumer failure.");
    }
}

using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Domain.Landings;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.IntegrationTests.Landing;

internal sealed class InMemoryLandingRepository : ILandingRepository
{
    private static readonly DateTimeOffset _landedAtUtc = new(2026, 1, 2, 3, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset _recordedAtUtc = new(2026, 1, 2, 4, 0, 0, TimeSpan.Zero);

    private readonly object _gate = new();

    private readonly Dictionary<Guid, List<IDomainEvent>> _streams = [];

    public int LandingCount
    {
        get
        {
            lock (_gate)
            {
                return _streams.Count;
            }
        }
    }

    public IReadOnlyList<LandingAggregate> LoadAll()
    {
        lock (_gate)
        {
            return _streams.Select(stream => LandingAggregate.Restore(LandingId.FromGuid(stream.Key), stream.Value.ToArray())).ToList();
        }
    }

    public LandingId SeedSealedLanding()
    {
        var id = LandingId.FromGuid(Guid.Parse("01890f3a-7c2d-7e1a-9b3c-1234567890ab"));
        var events = new List<IDomainEvent>
        {
            new LandingRecorded(id, "KM Sinar", "REG-001", "Budi", "571", _landedAtUtc, _recordedAtUtc, "officer-seed"),
            new LandingSealed(id, _recordedAtUtc, "officer-seed")
        };
        lock (_gate)
        {
            _streams[id.Value] = events;
        }

        return id;
    }

    public Task<LandingAggregate?> LoadAsync(LandingId id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_streams.TryGetValue(id.Value, out var events) || events.Count == 0)
            {
                return Task.FromResult<LandingAggregate?>(null);
            }

            return Task.FromResult<LandingAggregate?>(LandingAggregate.Restore(id, events.ToArray()));
        }
    }

    public Task<Result<long>> AppendAsync(LandingId id, long expectedVersion, IReadOnlyList<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);
        lock (_gate)
        {
            long currentVersion = _streams.TryGetValue(id.Value, out var existing) ? existing.Count : 0;
            if (currentVersion != expectedVersion)
            {
                return Task.FromResult(Result<long>.Failure(Error.Conflict(
                    LandingErrorCodes.VersionConflict,
                    "The landing was changed after the expected version.")));
            }

            if (!_streams.TryGetValue(id.Value, out var stream))
            {
                stream = [];
                _streams[id.Value] = stream;
            }

            stream.AddRange(events);
            return Task.FromResult(Result<long>.Success(expectedVersion + events.Count));
        }
    }
}

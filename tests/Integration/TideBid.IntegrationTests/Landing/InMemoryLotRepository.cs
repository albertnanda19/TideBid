using TideBid.BuildingBlocks.Domain;
using TideBid.BuildingBlocks.Results;
using TideBid.Landing.Application.Lots;
using TideBid.Landing.Domain.Lots;
using LandingAggregate = TideBid.Landing.Domain.Landings.Landing;

namespace TideBid.IntegrationTests.Landing;

internal sealed class InMemoryLotRepository(InMemoryLandingRepository landingRepository) : ILotRepository
{
    private readonly object _gate = new();

    private readonly Dictionary<Guid, List<IDomainEvent>> _streams = [];

    public Func<Task>? BeforeAppendAsync { get; set; }

    public int LotCount
    {
        get
        {
            lock (_gate)
            {
                return _streams.Count;
            }
        }
    }

    public IReadOnlyList<Lot> LoadAll()
    {
        lock (_gate)
        {
            return _streams.Select(stream => Lot.Restore(LotId.FromGuid(stream.Key), stream.Value.ToArray())).ToList();
        }
    }

    public Task<Lot?> LoadAsync(LotId id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (!_streams.TryGetValue(id.Value, out var events) || events.Count == 0)
            {
                return Task.FromResult<Lot?>(null);
            }

            return Task.FromResult<Lot?>(Lot.Restore(id, events.ToArray()));
        }
    }

    public async Task<Result<long>> AppendNewLotAsync(
        Lot lot,
        LandingAggregate? landingToSeal,
        long expectedLandingVersion,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lot);
        if (BeforeAppendAsync is not null)
        {
            await BeforeAppendAsync().ConfigureAwait(false);
        }

        var lotEvents = lot.DomainEvents;
        if (lotEvents.Count == 0)
        {
            return Result<long>.Success(lot.Version);
        }

        lock (_gate)
        {
            if (_streams.ContainsKey(lot.Id.Value))
            {
                return ConflictResult();
            }
        }

        if (landingToSeal is not null && landingToSeal.DomainEvents.Count > 0)
        {
            var current = await landingRepository.LoadAsync(landingToSeal.Id, cancellationToken).ConfigureAwait(false);
            if (current is null || current.Version != expectedLandingVersion)
            {
                return ConflictResult();
            }

            var sealedAppend = await landingRepository.AppendAsync(landingToSeal.Id, expectedLandingVersion, landingToSeal.DomainEvents, cancellationToken).ConfigureAwait(false);
            if (sealedAppend.IsFailure)
            {
                return ConflictResult();
            }
        }

        lock (_gate)
        {
            if (_streams.ContainsKey(lot.Id.Value))
            {
                return ConflictResult();
            }

            _streams[lot.Id.Value] = [.. lotEvents];
            return Result<long>.Success(lotEvents.Count);
        }
    }

    private static Result<long> ConflictResult() =>
        Result<long>.Failure(Error.Conflict(
            LotErrorCodes.VersionConflict,
            "The lot or landing was changed after the expected version."));
}

using System.Diagnostics.CodeAnalysis;
using Marten;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using TideBid.Api.Idempotency;
using TideBid.Auction.Application.Sessions;
using TideBid.IntegrationTests.Api;
using TideBid.IntegrationTests.Idempotency;
using TideBid.IntegrationTests.Landing;
using TideBid.Landing.Application.Landings;
using TideBid.Landing.Application.Lots;
using Wolverine;

namespace TideBid.IntegrationTests.Auction;

[SuppressMessage("Performance", "CA2012:ValueTask instances returned from method calls should always be used", Justification = "NSubstitute setup expressions discard the ValueTask returned by the substitute invocation.")]
internal sealed class AuctionTestApiFactory : TideBidApiFactory
{
    public AuctionTestApiFactory()
    {
        LotRepository = new InMemoryLotRepository(LandingRepository);
    }

    public InMemoryLandingRepository LandingRepository { get; } = new();

    public InMemoryLotRepository LotRepository { get; }

    public Dictionary<Guid, AuctionSessionDocument> Sessions { get; } = [];

    public Dictionary<Guid, AuctionLotLockDocument> Locks { get; } = [];

    public InMemoryIdempotencyStore IdempotencyStore { get; } = new();

    public MutableTimeProvider TimeProvider { get; } = new(LandingTestApiFactory.InitialNow);

    public IDocumentSession DocumentSession { get; } = Substitute.For<IDocumentSession>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.ConfigureWebHost(builder);
        ConfigureFakeSession();
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ILandingRepository>();
            services.AddSingleton<ILandingRepository>(LandingRepository);
            services.RemoveAll<ILotRepository>();
            services.AddSingleton<ILotRepository>(LotRepository);
            services.RemoveAll<ILotListRepository>();
            services.AddSingleton<ILotListRepository>(new InMemoryLotListRepository(LotRepository, LandingRepository));
            services.RemoveAll<IIdempotencyStore>();
            services.AddSingleton<IIdempotencyStore>(IdempotencyStore);
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(TimeProvider);
            services.RemoveAll<IDocumentSession>();
            services.AddSingleton<IDocumentSession>(DocumentSession);
            services.RemoveAll<IDocumentOperations>();
            services.AddSingleton<IDocumentOperations>(DocumentSession);
            services.AddAuthentication(LandingTestAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, LandingTestAuthenticationHandler>(LandingTestAuthenticationHandler.SchemeName, _ => { });
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = LandingTestAuthenticationHandler.SchemeName;
                options.DefaultAuthenticateScheme = LandingTestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = LandingTestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = LandingTestAuthenticationHandler.SchemeName;
            });
            services.AddWolverine(options =>
            {
                options.Discovery.IncludeAssembly(typeof(AuctionSessionDocument).Assembly);
                options.Discovery.IncludeAssembly(typeof(ILotRepository).Assembly);
                options.Discovery.IncludeAssembly(typeof(AuctionSessionEventRecorder).Assembly);
            });
        });
    }

    private void ConfigureFakeSession()
    {
        DocumentSession.LoadAsync<AuctionLotLockDocument>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<AuctionLotLockDocument?>(
                Locks.TryGetValue(call.Arg<Guid>(), out var existingLock) ? existingLock : null));
        DocumentSession.LoadAsync<AuctionSessionDocument>(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<AuctionSessionDocument?>(
                Sessions.TryGetValue(call.Arg<Guid>(), out var existingSession) ? existingSession : null));
        DocumentSession.When(session => session.Store(Arg.Any<AuctionSessionDocument>()))
            .Do(call => Sessions[call.Arg<AuctionSessionDocument[]>()[0].Id] = call.Arg<AuctionSessionDocument[]>()[0]);
        DocumentSession.When(session => session.Store(Arg.Any<AuctionLotLockDocument>()))
            .Do(call => Locks[call.Arg<AuctionLotLockDocument[]>()[0].Id] = call.Arg<AuctionLotLockDocument[]>()[0]);
        DocumentSession.When(session => session.Insert(Arg.Any<AuctionSessionDocument>()))
            .Do(call => Sessions[call.Arg<AuctionSessionDocument[]>()[0].Id] = call.Arg<AuctionSessionDocument[]>()[0]);
        DocumentSession.When(session => session.Insert(Arg.Any<AuctionLotLockDocument>()))
            .Do(call => Locks[call.Arg<AuctionLotLockDocument[]>()[0].Id] = call.Arg<AuctionLotLockDocument[]>()[0]);
        DocumentSession.When(session => session.Delete<AuctionLotLockDocument>(Arg.Any<Guid>()))
            .Do(call => Locks.Remove(call.Arg<Guid>()));
    }
}

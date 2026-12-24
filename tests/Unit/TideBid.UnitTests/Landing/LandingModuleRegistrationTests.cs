using System.Diagnostics.CodeAnalysis;
using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Shouldly;
using TideBid.Landing.Application.CorrectLanding;
using TideBid.Landing.Application.CreateLot;
using TideBid.Landing.Application.RecordLanding;
using TideBid.Landing.Contracts.Landings;
using TideBid.Landing.Contracts.Lots;
using TideBid.Landing.Infrastructure;

namespace TideBid.UnitTests.Landing;

[SuppressMessage("Naming", "CA1707:Identifiers should not contain underscores", Justification = "Test names follow the Method_State_Expected convention required by the project testing rules.")]
[Trait("Category", "Landing")]
[Trait("Requirement", "FR-01")]
public sealed class LandingModuleRegistrationTests
{
    [Fact]
    public void AddLandingModule_WithoutMartenStore_StillRegistersValidatorsAndTimeProvider()
    {
        var services = new ServiceCollection();

        services.AddLandingModule(new StubConfig());

        using var provider = services.BuildServiceProvider();
        provider.GetService<TimeProvider>().ShouldBeSameAs(TimeProvider.System);
        provider.GetService<IValidator<RecordLandingCommand>>().ShouldBeOfType<RecordLandingValidator>();
        provider.GetService<IValidator<CorrectLandingCommand>>().ShouldBeOfType<CorrectLandingValidator>();
        provider.GetService<IValidator<CreateLotCommand>>().ShouldBeOfType<CreateLotValidator>();
    }

    [Fact]
    public void AddLandingModule_WithNullServices_ThrowsArgumentNullException()
    {
        IServiceCollection services = null!;

        Should.Throw<ArgumentNullException>(() => services.AddLandingModule(new StubConfig()));
    }

    [Fact]
    public void AddLandingModule_WithNullConfiguration_ThrowsArgumentNullException()
    {
        var services = new ServiceCollection();

        Should.Throw<ArgumentNullException>(() => services.AddLandingModule(null!));
    }

    private sealed class StubConfig : IConfiguration
    {
        public string? this[string key]
        {
            get => null;
            set { }
        }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public IChangeToken GetReloadToken() => new StubToken();

        public IConfigurationSection GetSection(string key) => new StubSection(key);

        private sealed class StubSection(string key) : IConfigurationSection
        {
            public string? this[string key]
            {
                get => null;
                set { }
            }

            public string Key => key;

            public string Path => key;

            public string? Value { get; set; }

            public IEnumerable<IConfigurationSection> GetChildren() => [];

            public IChangeToken GetReloadToken() => new StubToken();

            public IConfigurationSection GetSection(string path) => new StubSection(path);
        }

        private sealed class StubToken : IChangeToken
        {
            public bool HasChanged => false;

            public bool ActiveChangeCallbacks => false;

            public IDisposable RegisterChangeCallback(Action<object?> callback, object? state) => new StubDisposable();

            private sealed class StubDisposable : IDisposable
            {
                public void Dispose()
                {
                }
            }
        }
    }
}

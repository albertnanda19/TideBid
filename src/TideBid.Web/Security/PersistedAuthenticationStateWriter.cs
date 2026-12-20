using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Http;

namespace TideBid.Web.Security;

internal sealed class PersistedAuthenticationStateWriter : AuthenticationStateProvider, IDisposable
{
    private readonly PersistentComponentState _persistentComponentState;

    private readonly IHttpContextAccessor _httpContextAccessor;

    private readonly PersistingComponentStateSubscription _subscription;

    public PersistedAuthenticationStateWriter(PersistentComponentState persistentComponentState, IHttpContextAccessor httpContextAccessor)
    {
        ArgumentNullException.ThrowIfNull(persistentComponentState);
        ArgumentNullException.ThrowIfNull(httpContextAccessor);
        _persistentComponentState = persistentComponentState;
        _httpContextAccessor = httpContextAccessor;
        _subscription = persistentComponentState.RegisterOnPersisting(PersistAuthenticationStateAsync, new InteractiveWebAssemblyRenderMode());
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        var user = _httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
        return Task.FromResult(new AuthenticationState(user));
    }

    private Task PersistAuthenticationStateAsync()
    {
        var user = _httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
        var persistedState = PersistedAuthenticationState.FromPrincipal(user);
        if (persistedState is not null)
        {
            _persistentComponentState.PersistAsJson(PersistedAuthenticationState.StateKey, persistedState);
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _subscription.Dispose();
        GC.SuppressFinalize(this);
    }
}

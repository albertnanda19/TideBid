using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;

namespace TideBid.Web.Client.Security;

internal sealed class PersistedAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly PersistentComponentState _persistentComponentState;

    private Task<AuthenticationState>? _authenticationStateTask;

    internal PersistedAuthenticationStateProvider(PersistentComponentState persistentComponentState)
    {
        ArgumentNullException.ThrowIfNull(persistentComponentState);
        _persistentComponentState = persistentComponentState;
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        return _authenticationStateTask ??= Task.FromResult(ReadAuthenticationState());
    }

    private AuthenticationState ReadAuthenticationState()
    {
        if (_persistentComponentState.TryTakeFromJson(PersistedAuthenticationState.StateKey, out PersistedAuthenticationState? persistedState)
            && persistedState is not null)
        {
            return new AuthenticationState(persistedState.ToPrincipal());
        }

        return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
    }
}

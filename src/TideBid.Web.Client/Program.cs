using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using TideBid.Web.Client.Security;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider>(serviceProvider => new PersistedAuthenticationStateProvider(
    serviceProvider.GetRequiredService<PersistentComponentState>()));

await builder.Build().RunAsync().ConfigureAwait(false);

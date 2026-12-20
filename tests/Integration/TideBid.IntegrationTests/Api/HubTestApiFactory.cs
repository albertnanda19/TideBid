using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.IntegrationTests.Api;

internal sealed class HubTestApiFactory : TideBidApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(HubTestAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, HubTestAuthenticationHandler>(HubTestAuthenticationHandler.SchemeName, _ => { });
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = HubTestAuthenticationHandler.SchemeName;
                options.DefaultAuthenticateScheme = HubTestAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = HubTestAuthenticationHandler.SchemeName;
                options.DefaultForbidScheme = HubTestAuthenticationHandler.SchemeName;
            });
        });
    }
}

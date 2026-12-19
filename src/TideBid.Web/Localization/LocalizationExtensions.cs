using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace TideBid.Web.Localization;

internal static class LocalizationExtensions
{
    private const string DefaultCultureName = "en";

    private const string SupportedCultureIdName = "id";

    public static IServiceCollection AddTideBidLocalization(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddLocalization();

        var supportedCultures = new[]
        {
            new CultureInfo(DefaultCultureName),
            new CultureInfo(SupportedCultureIdName)
        };

        services.Configure<RequestLocalizationOptions>(options =>
        {
            options.DefaultRequestCulture = new RequestCulture(DefaultCultureName);
            options.SupportedCultures = supportedCultures;
            options.SupportedUICultures = supportedCultures;
            options.ApplyCurrentCultureToResponseHeaders = false;
        });

        return services;
    }
}

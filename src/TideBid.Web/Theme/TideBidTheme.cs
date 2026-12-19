using MudBlazor;

namespace TideBid.Web.Theme;

internal static class TideBidTheme
{
    private const string PrimaryLight = "#0E7490";

    private const string PrimaryDark = "#38BDF8";

    public static MudTheme Current { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = PrimaryLight,
            AppbarBackground = PrimaryLight
        },
        PaletteDark = new PaletteDark
        {
            Primary = PrimaryDark,
            AppbarBackground = PrimaryDark
        }
    };
}

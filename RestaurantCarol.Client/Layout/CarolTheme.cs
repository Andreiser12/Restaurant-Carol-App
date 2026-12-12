using MudBlazor;

namespace RestaurantCarol.Client.Layout;

/// <summary>
/// The MudBlazor theme of the site: the restaurant colours (gold on dark brown).
/// The font is a system font: the Content-Security-Policy allows fonts only from the site itself,
/// so the Roboto font from Google Fonts is not loaded.
/// </summary>
public static class CarolTheme
{
    public const string Gold = "#D2AF6D";
    public const string DarkCard = "#373334";
    public const string DarkBackground = "#2b2728";

    private static readonly string[] SystemFont =
        { "Segoe UI", "system-ui", "-apple-system", "Helvetica Neue", "Arial", "sans-serif" };

    public static readonly MudTheme Theme = new()
    {
        PaletteDark = new PaletteDark
        {
            Primary = Gold,
            PrimaryContrastText = DarkCard,
            Secondary = "#633333",
            Tertiary = "#8a7a5a",
            Background = DarkBackground,
            Surface = DarkCard,
            AppbarBackground = DarkCard,
            AppbarText = Gold,
            DrawerBackground = DarkCard,
            TextPrimary = "#f2f2f2",
            TextSecondary = "#cccccc",
            ActionDefault = Gold,
            LinesDefault = "#4a4546",
            TableLines = "#4a4546",
            TableHover = "rgba(210, 175, 109, 0.08)",
            Divider = "#4a4546",
            Success = "#5cb85c",
            Warning = "#e0a030",
            Error = "#e05555",
            Info = "#5ba4cf"
        },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = SystemFont },
            H1 = new H1Typography { FontFamily = SystemFont },
            H2 = new H2Typography { FontFamily = SystemFont },
            H3 = new H3Typography { FontFamily = SystemFont },
            H4 = new H4Typography { FontFamily = SystemFont },
            H5 = new H5Typography { FontFamily = SystemFont },
            H6 = new H6Typography { FontFamily = SystemFont },
            Subtitle1 = new Subtitle1Typography { FontFamily = SystemFont },
            Subtitle2 = new Subtitle2Typography { FontFamily = SystemFont },
            Body1 = new Body1Typography { FontFamily = SystemFont },
            Body2 = new Body2Typography { FontFamily = SystemFont },
            Button = new ButtonTypography { FontFamily = SystemFont },
            Caption = new CaptionTypography { FontFamily = SystemFont },
            Overline = new OverlineTypography { FontFamily = SystemFont }
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "8px" }
    };
}

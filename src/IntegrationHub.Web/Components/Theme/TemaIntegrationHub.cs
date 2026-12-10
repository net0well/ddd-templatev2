using MudBlazor;

namespace IntegrationHub.Web.Components.Theme;

// Verde, claro e escuro, cantos de 2 px e a fonte do sistema (sem baixar fonte de fora).
public static class TemaIntegrationHub
{
    public static MudTheme Tema { get; } = new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#1E7B34",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#37474F",
            Info = "#0B6BCB",
            Success = "#1E7B34",
            Warning = "#A15C00",
            Error = "#C62828",
            AppbarBackground = "#14532D",
            AppbarText = "#FFFFFF",
            Background = "#F2F3F5",
            Surface = "#FFFFFF",
            DrawerBackground = "#FFFFFF",
            DrawerText = "#1F2328",
            DrawerIcon = "#4B5563",
            TextPrimary = "#1F2328",
            TextSecondary = "#5B6470",
            LinesDefault = "#D9DDE3",
            LinesInputs = "#C4C9D0",
            TableLines = "#E3E6EA",
            TableHover = "#F5F7F6",
            Divider = "#D9DDE3",
            ActionDefault = "#4B5563",
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#3FB950",
            PrimaryContrastText = "#0D1117",
            Secondary = "#9AA4AF",
            Info = "#58A6FF",
            Success = "#3FB950",
            Warning = "#D29922",
            Error = "#F85149",
            AppbarBackground = "#0E2716",
            AppbarText = "#E6E8EB",
            Background = "#0F1113",
            Surface = "#171A1D",
            DrawerBackground = "#14171A",
            DrawerText = "#E6E8EB",
            DrawerIcon = "#9AA4AF",
            TextPrimary = "#E6E8EB",
            TextSecondary = "#9AA4AF",
            LinesDefault = "#2A2F35",
            LinesInputs = "#3A4048",
            TableLines = "#2A2F35",
            TableHover = "#1C2024",
            Divider = "#2A2F35",
            ActionDefault = "#9AA4AF",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Segoe UI", "system-ui", "-apple-system", "Roboto", "Helvetica Neue", "Arial", "sans-serif"],
                FontSize = ".875rem"
            },
            Button = new ButtonTypography { TextTransform = "none", FontWeight = "600" }
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "2px", AppbarHeight = "48px", DrawerWidthLeft = "236px" }
    };
}

using System.Windows;
using System.Windows.Media;
using ConsoleOS.Core.Models;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace ConsoleOS.App.Theming;

public static class ThemeManager
{
    public static void Apply(UiPreferences ui)
    {
        var res = System.Windows.Application.Current?.Resources;
        if (res is null) return;

        var (bgPrimary, bgSecondary, bgCard, bgElevated) = ui.Theme switch
        {
            ThemeMode.ObsidianDark => ("#050608", "#0B0E14", "#121722", "#1A2232"),
            ThemeMode.DeepArctic => ("#06101B", "#0C1B2E", "#13263E", "#1B3454"),
            ThemeMode.CrimsonPulse => ("#0D070C", "#160D16", "#211322", "#2E1A2E"),
            _ => ("#060A14", "#0B1324", "#111C33", "#182848") // MidnightNavy
        };

        var accent = TryParseColor(ui.AccentColorHex, Color.FromRgb(47, 128, 255));
        var accentGlow = Color.FromArgb(95, accent.R, accent.G, accent.B);

        res["BgPrimaryBrush"] = CreateBrush(bgPrimary);
        res["BgSecondaryBrush"] = CreateBrush(bgSecondary);
        res["BgCardBrush"] = CreateBrush(bgCard);
        res["BgElevatedBrush"] = CreateBrush(bgElevated);
        res["AccentBrush"] = new SolidColorBrush(accent);
        res["AccentGlowBrush"] = new SolidColorBrush(accentGlow);
        res["AccentColor"] = accent;
    }

    private static SolidColorBrush CreateBrush(string hex)
    {
        var c = TryParseColor(hex, Color.FromRgb(11, 19, 36));
        return new SolidColorBrush(c);
    }

    private static Color TryParseColor(string? hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex) is Color c)
                return c;
        }
        catch { }
        return fallback;
    }
}

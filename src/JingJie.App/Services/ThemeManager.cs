using System.Windows;
using System.Windows.Media;

namespace JingJie.App.Services;

public static class ThemeManager
{
    private static bool _light;

    public static bool IsLight => _light;

    public static void Apply(string theme)
    {
        _light = string.Equals(theme, "Light", StringComparison.OrdinalIgnoreCase);
        var r = System.Windows.Application.Current.Resources;

        SetColor(r, "BgColor", _light ? "#F4F7FB" : "#000000");
        SetColor(r, "SurfaceColor", _light ? "#FFFFFF" : "#0B0B0B");
        SetColor(r, "Surface2Color", _light ? "#EEF3FA" : "#121212");
        SetColor(r, "BorderColor", _light ? "#D8E1EE" : "#2A2A2A");
        SetColor(r, "TextColor", _light ? "#0F172A" : "#F2F2F2");
        SetColor(r, "MutedColor", _light ? "#64748B" : "#A0A0A0");
        SetColor(r, "AccentColor", _light ? "#0F766E" : "#2DD4BF");
        SetColor(r, "Accent2Color", _light ? "#2563EB" : "#3B82F6");
        SetColor(r, "DangerColor", _light ? "#DC2626" : "#FF6B6B");
        SetColor(r, "WarningColor", _light ? "#D97706" : "#FFC857");

        SetBrush(r, "BgBrush", _light ? "#F4F7FB" : "#000000");
        SetBrush(r, "SurfaceBrush", _light ? "#FFFFFF" : "#0B0B0B");
        SetBrush(r, "Surface2Brush", _light ? "#EEF3FA" : "#121212");
        SetBrush(r, "BorderBrush", _light ? "#D8E1EE" : "#2A2A2A");
        SetBrush(r, "TextBrush", _light ? "#0F172A" : "#F2F2F2");
        SetBrush(r, "MutedBrush", _light ? "#64748B" : "#A0A0A0");
        SetBrush(r, "AccentBrush", _light ? "#0F766E" : "#2DD4BF");
        SetBrush(r, "Accent2Brush", _light ? "#2563EB" : "#3B82F6");
        SetBrush(r, "DangerBrush", _light ? "#DC2626" : "#FF6B6B");
        SetBrush(r, "DangerCardBrush", _light ? "#FEF2F2" : "#2A1114");
        SetBrush(r, "DangerBorderBrush", _light ? "#FCA5A5" : "#7F2D36");
        SetBrush(r, "DangerTextBrush", _light ? "#B91C1C" : "#FFD9DC");
        SetBrush(r, "WarningBrush", _light ? "#D97706" : "#FFC857");
        SetBrush(r, "InputBrush", _light ? "#F7FAFE" : "#080808");
        SetBrush(r, "HoverBrush", _light ? "#EAF1FA" : "#1C1C1C");
        SetBrush(r, "SelectedBrush", _light ? "#DDEBFA" : "#181818");
        SetBrush(r, "WindowBarBrush", _light ? "#FFFFFF" : "#000000");
        SetBrush(r, "SidebarTextBrush", _light ? "#0F172A" : "#F2F2F2");
        SetBrush(r, "SidebarMutedBrush", _light ? "#64748B" : "#A0A0A0");
        SetBrush(r, "SidebarBrush", _light ? "#F1F5F9" : "#000000");
        SetBrush(r, "SidebarCardBrush", _light ? "#E2E8F0" : "#0B0B0B");
        SetBrush(r, "IconTileBrush", _light ? "#E2E8F0" : "#181818");
        SetBrush(r, "BadgeBrush", _light ? "#E2E8F0" : "#181818");
        SetBrush(r, "WarningCardBrush", _light ? "#FFF7E6" : "#231A0B");
        SetBrush(r, "WarningBorderBrush", _light ? "#F5D08A" : "#6A4A12");
        SetBrush(r, "WarningTextBrush", _light ? "#8A5A00" : "#F3D39A");
        SetBrush(r, "SwitchKnobBrush", "#F8FAFC");
        SetBrush(r, "ScrollThumbBrush", _light ? "#CBD5E1" : "#3A3A3A");
    }

    private static void SetColor(ResourceDictionary r, string key, string hex) => r[key] = Parse(hex);

    private static void SetBrush(ResourceDictionary r, string key, string hex) =>
        r[key] = new SolidColorBrush(Parse(hex));

    private static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
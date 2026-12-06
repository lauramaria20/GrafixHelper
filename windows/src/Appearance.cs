using System.Windows;
using System.Windows.Media;

namespace GrafixHelper;

internal static class Appearance
{
    public static readonly string[] Themes = ["Deschisă", "Întunecată"];
    public static readonly string[] Accents = ["Verde", "Albastru", "Violet", "Arămiu"];

    public static void Apply(Preferences preferences)
    {
        bool dark = preferences.Theme == Themes[1];
        var resources = Application.Current.Resources;
        void Set(object key, string hex) => resources[key] =
            new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

        Set("Canvas", dark ? "#171E20" : "#F3F7F5");
        Set("Surface", dark ? "#222B2E" : "#FFFFFF");
        Set("SubtleSurface", dark ? "#2A3639" : "#F0F5F2");
        Set("Ink", dark ? "#E9F1F1" : "#173439");
        Set("Muted", dark ? "#B6C7C9" : "#557178");
        Set("Outline", dark ? "#485B60" : "#C8DBD6");
        string accent = preferences.Accent switch
        {
            "Albastru" => "#2863A4",
            "Violet" => "#7745A0",
            "Arămiu" => "#A34F26",
            _ => "#08634F"
        };
        Set("Accent", accent);
        Set("FocusOutline", dark ? "#9DDCC9" : "#235F53");
        Set(SystemColors.HighlightBrushKey, accent);
        Set(SystemColors.InactiveSelectionHighlightBrushKey, dark ? "#485B60" : "#DFE9E7");
        Set(SystemColors.InactiveSelectionHighlightTextBrushKey, dark ? "#FFFFFF" : "#173439");
        Set(SystemColors.WindowBrushKey, dark ? "#222B2E" : "#FFFFFF");
        Set(SystemColors.WindowTextBrushKey, dark ? "#E9F1F1" : "#173439");
        Set(SystemColors.ControlBrushKey, dark ? "#2A3639" : "#F0F5F2");
        Set(SystemColors.ControlTextBrushKey, dark ? "#E9F1F1" : "#173439");
    }
}

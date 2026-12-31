using Windows.UI;

namespace Dinamik;

/// <summary>The colour of the island. Text on it is always white, so every colour is kept dark enough to read on.</summary>
static class Theme
{
    public const string Accent = "accent", Custom = "custom";

    public static readonly (string Id, Color Color)[] Presets =
    [
        ("", Rgb(0x000000)), ("graphite", Rgb(0x1C1C1E)), ("midnight", Rgb(0x0B1530)), ("ocean", Rgb(0x06313B)), ("forest", Rgb(0x0F2A1B)), ("plum", Rgb(0x2A1233)), ("wine", Rgb(0x360F1B)), ("coffee", Rgb(0x2B1D14)),
    ];

    static Color Rgb(int v) => Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v);

    public static Color Background
    {
        get
        {
            var s = Settings.Current;
            var color = s.Theme switch
            {
                Accent => new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.AccentDark3),
                Custom => Rgb(s.ThemeColor),
                _ => Presets.FirstOrDefault(p => p.Id == s.Theme, Presets[0]).Color,
            };
            color = Readable(color);
            color.A = (byte)Math.Round(255 * (1 - s.Transparency / 100.0));
            return color;
        }
    }

    /// <summary>Darkens a colour until white text on it has a contrast of at least 7 to 1.</summary>
    static Color Readable(Color c)
    {
        while (1.05 / (Luminance(c) + 0.05) < 7) c = Color.FromArgb(255, (byte)(c.R * 0.94), (byte)(c.G * 0.94), (byte)(c.B * 0.94));
        return c;
    }

    static double Luminance(Color c) => 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
    static double Linear(byte v) => v / 255.0 is var x && x <= 0.04045 ? x / 12.92 : Math.Pow((v / 255.0 + 0.055) / 1.055, 2.4);
}

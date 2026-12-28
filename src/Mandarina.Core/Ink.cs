using System.Globalization;

namespace Mandarina.Core;

/// <summary>
/// El dueño escoge un color cualquiera y el sitio tiene que seguir siendo legible.
/// Aquí se decide el color de la letra que va encima y el tono que sirve como texto.
/// </summary>
public static class Ink
{
    /// <summary>Negro o blanco, el que más contraste sobre el color.</summary>
    public static string On(string background) =>
        Contrast(background, "#ffffff") >= Contrast(background, "#000000") ? "#ffffff" : "#000000";

    /// <summary>
    /// El mismo color, oscurecido o aclarado lo justo para leerse como texto sobre el papel
    /// (4,5 a 1, el mínimo de WCAG AA).
    /// </summary>
    public static string ForText(string accent, string paper)
    {
        var (r, g, b) = Parse(accent);
        var target = Luminance(paper) > 0.18 ? 0 : 255;

        for (var step = 0; step <= 20; step++)
        {
            var t = step / 20.0;
            var candidate = Format(Mix(r, target, t), Mix(g, target, t), Mix(b, target, t));
            if (Contrast(candidate, paper) >= 4.5) return candidate;
        }

        return target == 0 ? "#000000" : "#ffffff";
    }

    /// <summary>El papel «tinte»: blanco con un poco del color.</summary>
    public static string Tint(string accent)
    {
        var (r, g, b) = Parse(accent);
        return Format(Mix(255, r, 0.09), Mix(255, g, 0.09), Mix(255, b, 0.09));
    }

    public static double Contrast(string a, string b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(string color)
    {
        var (r, g, b) = Parse(color);
        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

        static double Linear(int channel)
        {
            var c = channel / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }
    }

    private static (int R, int G, int B) Parse(string color)
    {
        var value = int.Parse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return (value >> 16, (value >> 8) & 255, value & 255);
    }

    private static int Mix(int from, int to, double t) => (int)Math.Round(from + (to - from) * t);

    private static string Format(int r, int g, int b) => $"#{r:x2}{g:x2}{b:x2}";
}

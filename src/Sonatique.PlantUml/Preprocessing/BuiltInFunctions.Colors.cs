// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Preprocessing;

/// <summary>
///     The functions that work with colors. The way between red, green, blue and hue, saturation, lightness is that of
///     the standard "CSS Color Module Level 3", in numbers of 32 bits: with 64 bits, one color in a hundred gets a
///     channel that differs by 1 from that of PlantUML.
/// </summary>
internal static partial class BuiltInFunctions
{
    /// <summary>
    ///     Reads a color. One with two colors (<c>red/blue</c>) is none here: PlantUML gives no usable text for it.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The color.</returns>
    /// <exception cref="PlantUmlException">Thrown, without a place, when the text is no color.</exception>
    private static Rgba32 ColorOf(PreprocessorValue value)
    {
        var text = value.ToString();
        return text.All(c => char.IsAsciiLetterOrDigit(c) || c == '#') && SkinParams.TryParseColor(text, out var color)
            ? color
            : throw Error($"'{DiagramDetector.Shorten(text)}' is no color", "give one color by its name, such as LightBlue, or as #RRGGBB");
    }

    /// <summary>
    ///     Checks whether a color is dark: whether its gray value is under the half.
    /// </summary>
    /// <param name="color">The color; its opacity does not count.</param>
    /// <returns>True when it is.</returns>
    private static bool IsDark(Rgba32 color) => (299 * color.R) + (587 * color.G) + (114 * color.B) < 128_000;

    /// <summary>
    ///     Writes the color that is as far from white as a color is from black, in each channel.
    /// </summary>
    /// <param name="color">The color; its opacity is lost, as in PlantUML.</param>
    /// <returns>The text of the other color.</returns>
    private static string Reverse(Rgba32 color) => TextOf(new Rgba32((byte)~color.R, (byte)~color.G, (byte)~color.B, 255));

    /// <summary>
    ///     Makes a color lighter or darker.
    /// </summary>
    /// <param name="color">The color; its opacity is lost, as in PlantUML.</param>
    /// <param name="percent">The part of its lightness to add; negative for a darker color.</param>
    /// <returns>The text of the color.</returns>
    private static string Lighten(Rgba32 color, double percent)
    {
        var (r, g, b) = (color.R / 255f, color.G / 255f, color.B / 255f);
        var (least, most) = (Math.Min(r, Math.Min(g, b)), Math.Max(r, Math.Max(g, b)));
        var (range, sum) = (most - least, most + least);
        var hue = range == 0 ? 0
            : most == r ? ((60 * (g - b) / range) + 360) % 360
            : most == g ? (60 * (b - r) / range) + 120
            : (60 * (r - g) / range) + 240;
        var saturation = range == 0 ? 0 : range / (sum <= 1 ? sum : 2 - most - least);
        var lightness = sum / 2 * 100;
        return FromHsl(hue, saturation * 100, (float)(lightness + (lightness * (percent / 100))), 100);
    }

    /// <summary>
    ///     Writes the color of a hue, a saturation, and a lightness.
    /// </summary>
    /// <param name="hue">The hue in degrees; any number.</param>
    /// <param name="saturation">The saturation in percent; less than 0 counts as 0, and more than 100 as 100.</param>
    /// <param name="lightness">The lightness, in the same way.</param>
    /// <param name="alpha">The opacity, in the same way.</param>
    /// <returns>The text of the color.</returns>
    private static string FromHsl(float hue, float saturation, float lightness, float alpha)
    {
        // Below -240 degrees, one turn more is not enough for the blue: PlantUML gives too little of it, and so do we
        hue = hue % 360 / 360;
        var (s, l) = (Math.Clamp(saturation / 100, 0, 1), Math.Clamp(lightness / 100, 0, 1));
        var high = l < 0.5f ? l * (1 + s) : l + s - (s * l);
        var low = (2 * l) - high;
        return TextOf(new Rgba32(Channel(hue + (1 / 3f)), Channel(hue), Channel(hue - (1 / 3f)), ToByte(alpha / 100)));

        byte Channel(float turn)
        {
            turn += turn < 0 ? 1 : turn > 1 ? -1 : 0;
            return ToByte(6 * turn < 1 ? low + ((high - low) * 6 * turn)
                : 2 * turn < 1 ? high
                : 3 * turn < 2 ? low + ((high - low) * 6 * ((2 / 3f) - turn))
                : low);
        }

        static byte ToByte(float part) => (byte)((Math.Clamp(part, 0, 1) * 255) + 0.5f);
    }

    /// <summary>
    ///     Writes a color as PlantUML does: one that is not opaque has its opacity in front, and small letters.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The text.</returns>
    private static string TextOf(Rgba32 color) => color.A switch
    {
        255 => $"#{color.R:X2}{color.G:X2}{color.B:X2}",
        0 => "transparent",
        _ => $"#{color.A:x2}{color.R:x2}{color.G:x2}{color.B:x2}",
    };
}

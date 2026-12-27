// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Collections.Frozen;
using System.Globalization;

namespace Sonatique.PlantUml.Styling;

/// <summary>
///     Reads the names and the hexadecimal digits of CSS colors, and writes colors as CSS.
/// </summary>
/// <remarks>
///     The class is stateless apart from an immutable table that is built once, and is thread-safe.
/// </remarks>
internal static class CssColor
{
    /// <summary>
    ///     The CSS named colors and PlantUML's own names, with <c>0xRRGGBB</c> values.
    ///     The lookup table is case-insensitive.
    /// </summary>
    private static readonly (string Name, int Rgb)[] NamedColors =
    [
        ("AliceBlue", 0xF0F8FF),
        ("AntiqueWhite", 0xFAEBD7),
        ("Aqua", 0x00FFFF),
        ("AquaMarine", 0x7FFFD4),
        ("Azure", 0xF0FFFF),
        ("Beige", 0xF5F5DC),
        ("Bisque", 0xFFE4C4),
        ("Black", 0x000000),
        ("BlanchedAlmond", 0xFFEBCD),
        ("Blue", 0x0000FF),
        ("BlueViolet", 0x8A2BE2),
        ("Brown", 0xA52A2A),
        ("BurlyWood", 0xDEB887),
        ("CadetBlue", 0x5F9EA0),
        ("Chartreuse", 0x7FFF00),
        ("Chocolate", 0xD2691E),
        ("Coral", 0xFF7F50),
        ("CornFlowerBlue", 0x6495ED),
        ("CornSilk", 0xFFF8DC),
        ("Crimson", 0xDC143C),
        ("Cyan", 0x00FFFF),
        ("DarkBlue", 0x00008B),
        ("DarkCyan", 0x008B8B),
        ("DarkGoldenRod", 0xB8860B),
        ("DarkGray", 0xA9A9A9),
        ("DarkGreen", 0x006400),
        ("DarkGrey", 0xA9A9A9),
        ("DarkKhaki", 0xBDB76B),
        ("DarkMagenta", 0x8B008B),
        ("DarkOliveGreen", 0x556B2F),
        ("DarkOrange", 0xFF8C00),
        ("DarkOrchid", 0x9932CC),
        ("DarkRed", 0x8B0000),
        ("DarkSalmon", 0xE9967A),
        ("DarkSeaGreen", 0x8FBC8F),
        ("DarkSlateBlue", 0x483D8B),
        ("DarkSlateGray", 0x2F4F4F),
        ("DarkSlateGrey", 0x2F4F4F),
        ("DarkTurquoise", 0x00CED1),
        ("DarkViolet", 0x9400D3),
        ("DeepPink", 0xFF1493),
        ("DeepSkyBlue", 0x00BFFF),
        ("DimGray", 0x696969),
        ("DimGrey", 0x696969),
        ("DodgerBlue", 0x1E90FF),
        ("FireBrick", 0xB22222),
        ("FloralWhite", 0xFFFAF0),
        ("ForestGreen", 0x228B22),
        ("Fuchsia", 0xFF00FF),
        ("Gainsboro", 0xDCDCDC),
        ("GhostWhite", 0xF8F8FF),
        ("Gold", 0xFFD700),
        ("GoldenRod", 0xDAA520),
        ("Gray", 0x808080),
        ("Green", 0x008000),
        ("GreenYellow", 0xADFF2F),
        ("Grey", 0x808080),
        ("HoneyDew", 0xF0FFF0),
        ("HotPink", 0xFF69B4),
        ("IndianRed", 0xCD5C5C),
        ("Indigo", 0x4B0082),
        ("Ivory", 0xFFFFF0),
        ("Khaki", 0xF0E68C),
        ("Lavender", 0xE6E6FA),
        ("LavenderBlush", 0xFFF0F5),
        ("LawnGreen", 0x7CFC00),
        ("LemonChiffon", 0xFFFACD),
        ("LightBlue", 0xADD8E6),
        ("LightCoral", 0xF08080),
        ("LightCyan", 0xE0FFFF),
        ("LightGoldenRodYellow", 0xFAFAD2),
        ("LightGray", 0xD3D3D3),
        ("LightGreen", 0x90EE90),
        ("LightGrey", 0xD3D3D3),
        ("LightPink", 0xFFB6C1),
        ("LightSalmon", 0xFFA07A),
        ("LightSeaGreen", 0x20B2AA),
        ("LightSkyBlue", 0x87CEFA),
        ("LightSlateGray", 0x778899),
        ("LightSlateGrey", 0x778899),
        ("LightSteelBlue", 0xB0C4DE),
        ("LightYellow", 0xFFFFE0),
        ("Lime", 0x00FF00),
        ("LimeGreen", 0x32CD32),
        ("Linen", 0xFAF0E6),
        ("Magenta", 0xFF00FF),
        ("Maroon", 0x800000),
        ("MediumAquaMarine", 0x66CDAA),
        ("MediumBlue", 0x0000CD),
        ("MediumOrchid", 0xBA55D3),
        ("MediumPurple", 0x9370D8),
        ("MediumSeaGreen", 0x3CB371),
        ("MediumSlateBlue", 0x7B68EE),
        ("MediumSpringGreen", 0x00FA9A),
        ("MediumTurquoise", 0x48D1CC),
        ("MediumVioletRed", 0xC71585),
        ("MidnightBlue", 0x191970),
        ("MintCream", 0xF5FFFA),
        ("MistyRose", 0xFFE4E1),
        ("Moccasin", 0xFFE4B5),
        ("NavajoWhite", 0xFFDEAD),
        ("Navy", 0x000080),
        ("OldLace", 0xFDF5E6),
        ("Olive", 0x808000),
        ("OliveDrab", 0x6B8E23),
        ("Orange", 0xFFA500),
        ("OrangeRed", 0xFF4500),
        ("Orchid", 0xDA70D6),
        ("PaleGoldenRod", 0xEEE8AA),
        ("PaleGreen", 0x98FB98),
        ("PaleTurquoise", 0xAFEEEE),
        ("PaleVioletRed", 0xD87093),
        ("PapayaWhip", 0xFFEFD5),
        ("PeachPuff", 0xFFDAB9),
        ("Peru", 0xCD853F),
        ("Pink", 0xFFC0CB),
        ("Plum", 0xDDA0DD),
        ("PowderBlue", 0xB0E0E6),
        ("Purple", 0x800080),
        ("RebeccaPurple", 0x663399),
        ("Red", 0xFF0000),
        ("RosyBrown", 0xBC8F8F),
        ("RoyalBlue", 0x4169E1),
        ("SaddleBrown", 0x8B4513),
        ("Salmon", 0xFA8072),
        ("SandyBrown", 0xF4A460),
        ("SeaGreen", 0x2E8B57),
        ("SeaShell", 0xFFF5EE),
        ("Sienna", 0xA0522D),
        ("Silver", 0xC0C0C0),
        ("SkyBlue", 0x87CEEB),
        ("SlateBlue", 0x6A5ACD),
        ("SlateGray", 0x708090),
        ("SlateGrey", 0x708090),
        ("Snow", 0xFFFAFA),
        ("SpringGreen", 0x00FF7F),
        ("SteelBlue", 0x4682B4),
        ("Tan", 0xD2B48C),
        ("Teal", 0x008080),
        ("Thistle", 0xD8BFD8),
        ("Tomato", 0xFF6347),
        ("Turquoise", 0x40E0D0),
        ("Violet", 0xEE82EE),
        ("Wheat", 0xF5DEB3),
        ("White", 0xFFFFFF),
        ("WhiteSmoke", 0xF5F5F5),
        ("Yellow", 0xFFFF00),
        ("YellowGreen", 0x9ACD32),

        // PlantUML's names for the layers of an ArchiMate diagram
        ("BUSINESS", 0xFFFFCC),
        ("APPLICATION", 0xC2F0FF),
        ("MOTIVATION", 0xCCCCFF),
        ("STRATEGY", 0xF8E7C0),
        ("TECHNOLOGY", 0xC9FFC9),
        ("PHYSICAL", 0x97FF97),
        ("IMPLEMENTATION", 0xFFE0E0),
    ];

    /// <summary>The named colors by case-insensitive name, <c>transparent</c> and <c>background</c> included; built once and never changed.</summary>
    private static readonly FrozenDictionary<string, Rgba32> Named = BuildNamedColors();

    /// <summary>
    ///     Parses the digits of a hexadecimal color, the text after the <c>#</c>.
    /// </summary>
    /// <param name="digits">The digits: 3, 4, 6 or 8 of them, in any letter case, in CSS order (the alpha pair, when present, comes last).</param>
    /// <param name="color">The color when the digits are valid (alpha 255 when the form has none); otherwise the default value.</param>
    /// <returns><see langword="true"/> when the digits are valid.</returns>
    public static bool TryParseHex(ReadOnlySpan<char> digits, out Rgba32 color)
    {
        color = default;
        if (digits.Length is not (3 or 4 or 6 or 8))
        {
            return false;
        }

        Span<int> values = stackalloc int[4];
        values[3] = 255;
        var isShort = digits.Length <= 4;
        var channels = digits.Length / (isShort ? 1 : 2);
        for (var i = 0; i < channels; i++)
        {
            if (isShort)
            {
                if (!char.IsAsciiHexDigit(digits[i]))
                {
                    return false;
                }

                var digit = HexValue(digits[i]);
                values[i] = (digit * 16) + digit;
            }
            else
            {
                if (!char.IsAsciiHexDigit(digits[2 * i]) || !char.IsAsciiHexDigit(digits[(2 * i) + 1]))
                {
                    return false;
                }

                values[i] = (HexValue(digits[2 * i]) * 16) + HexValue(digits[(2 * i) + 1]);
            }
        }

        color = new Rgba32((byte)values[0], (byte)values[1], (byte)values[2], (byte)values[3]);
        return true;
    }

    /// <summary>
    ///     Looks up a CSS named color or a layer color of ArchiMate.
    /// </summary>
    /// <param name="name">The name, in any letter case, without surrounding white space.</param>
    /// <param name="color">The color when the name is known; otherwise the default value.</param>
    /// <returns><see langword="true"/> for one of the 148 CSS color names, a layer name of PlantUML, <c>transparent</c>, or <c>background</c>; otherwise <see langword="false"/>.</returns>
    public static bool TryGetNamedColor(string? name, out Rgba32 color)
    {
        if (name is not null && Named.TryGetValue(name, out color))
        {
            return true;
        }

        color = default;
        return false;
    }

    /// <summary>
    ///     Formats a color as a lower-case hexadecimal CSS color: <c>#rrggbb</c>, or <c>#rrggbbaa</c> when it is not opaque.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The CSS text.</returns>
    public static string ToCss(Rgba32 color) =>
        color.A == 255
            ? string.Create(CultureInfo.InvariantCulture, $"#{color.R:x2}{color.G:x2}{color.B:x2}")
            : string.Create(CultureInfo.InvariantCulture, $"#{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}");

    /// <summary>
    ///     Gets the value of one hexadecimal digit.
    /// </summary>
    /// <param name="digit">The digit, already checked with <see cref="char.IsAsciiHexDigit"/>.</param>
    /// <returns>The value, 0 to 15.</returns>
    private static int HexValue(char digit) => digit <= '9' ? digit - '0' : (digit | 0x20) - 'a' + 10;

    /// <summary>
    ///     Builds the table of named colors.
    /// </summary>
    /// <returns>The table, with <c>transparent</c> and PlantUML's other name for it, <c>background</c>, added.</returns>
    private static FrozenDictionary<string, Rgba32> BuildNamedColors()
    {
        var table = new Dictionary<string, Rgba32>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in NamedColors)
        {
            table[name] = new Rgba32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
        }

        table["transparent"] = table["background"] = new Rgba32(0, 0, 0, 0);
        return table.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}

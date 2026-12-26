using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>The fonts that text can be measured with.</summary>
internal enum FontKind
{
    Sans,
    Serif,
    Mono
}

/// <summary>
///     Widths of text without font files.
/// </summary>
/// <remarks>
///     The numbers are those of the Liberation 2.1.5 fonts (see NOTICES.md). <c>widths.bin</c> is made from them by
///     <c>tools/make_widths.py</c>, which also says what the file holds.
/// </remarks>
internal static class FontWidths
{
    private const int UnitsPerEm = 2048;
    private const int Missing = 0xFFFF;

    private static readonly Lazy<(ushort[] Characters, ushort[][] Faces)> Table = new(Load);

    /// <summary>Gets the width of a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="kind">The font.</param>
    /// <param name="bold">Whether the text is bold.</param>
    /// <param name="italic">Whether the text is italic.</param>
    /// <param name="size">The font size.</param>
    /// <returns>The width, in the unit of the size.</returns>
    public static double Of(string text, FontKind kind, bool bold, bool italic, double size)
    {
        if (!(size > 0))
        {
            return 0;
        }

        var (characters, faces) = Table.Value;
        var face = faces[((int)kind * 4) + (italic ? 2 : 0) + (bold ? 1 : 0)];

        // Summed one character at a time in this order, so that the result is the same double as CanvasNet's
        var scale = size / UnitsPerEm;
        double width = 0;
        var joined = false;
        var openFlag = false;
        foreach (var rune in text.EnumerateRunes())
        {
            var flag = rune.Value is >= 0x1F1E6 and <= 0x1F1FF;

            // A joined symbol and the second letter of a flag are drawn into the one before. A joined letter stays
            // visible: there the joiner only changes its shape, as in Indic and Arabic writing
            var units = (joined && !Rune.IsLetter(rune)) || (flag && openFlag) ? 0 : Units(rune, characters, face);
            width += units * scale;
            joined = rune.Value == 0x200D;
            openFlag = flag && !openFlag;
        }

        return width;
    }

    /// <summary>Gets the vertical measures of a font, in ems.</summary>
    /// <param name="kind">The font.</param>
    /// <returns>The ascent, the descent and the line gap.</returns>
    public static (double Ascent, double Descent, double Gap) Metrics(FontKind kind)
    {
        var (ascent, descent, gap) = kind switch
        {
            FontKind.Serif => (1825, 443, 87),
            FontKind.Mono => (1705, 615, 0),
            _ => (1854, 434, 67)
        };
        return (ascent / (double)UnitsPerEm, descent / (double)UnitsPerEm, gap / (double)UnitsPerEm);
    }

    // A face holds one width for each character, then its average width and the width of its empty box
    private static int Units(Rune rune, ushort[] characters, ushort[] face)
    {
        var index = rune.IsBmp ? Array.BinarySearch(characters, (ushort)rune.Value) : -1;
        if (index >= 0 && face[index] != Missing)
        {
            return face[index];
        }

        if (Rune.IsWhiteSpace(rune) || Rune.IsControl(rune))
        {
            return face[^1];
        }

        // Marks, joiners, variation selectors and skin tones change the character before them
        if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark
                or UnicodeCategory.Format
            || rune.Value is >= 0x1F3FB and <= 0x1F3FF)
        {
            return 0;
        }

        return IsWide(rune.Value) ? UnitsPerEm : face[^2];
    }

    // East Asian characters and emoji
    private static bool IsWide(int c) => c
        is (>= 0x1100 and <= 0x115F)
        or (>= 0x231A and <= 0x231B)
        or (>= 0x23E9 and <= 0x23FA)
        or (>= 0x25FD and <= 0x25FE)
        or (>= 0x2600 and <= 0x27BF)
        or (>= 0x2B05 and <= 0x2B07)
        or 0x2B1B or 0x2B1C or 0x2B50 or 0x2B55
        or (>= 0x2E80 and <= 0xA4CF)
        or (>= 0xAC00 and <= 0xD7A3)
        or (>= 0xF900 and <= 0xFAFF)
        or (>= 0xFE30 and <= 0xFE6F)
        or (>= 0xFF00 and <= 0xFF60)
        or (>= 0xFFE0 and <= 0xFFE6)
        or (>= 0x1F000 and <= 0x1FAFF)
        or (>= 0x20000 and <= 0x3FFFD);

    private static (ushort[] Characters, ushort[][] Faces) Load()
    {
        using var resource = typeof(FontWidths).Assembly.GetManifestResourceStream("widths.bin")!;
        using var reader = new BinaryReader(new DeflateStream(resource, CompressionMode.Decompress));
        var count = reader.ReadUInt16();
        var characters = Read(count);
        var faces = new ushort[12][];
        for (var i = 0; i < faces.Length; i++)
        {
            faces[i] = Read(count + 2);
        }

        return (characters, faces);

        ushort[] Read(int length)
        {
            var values = new ushort[length];
            for (var i = 0; i < length; i++)
            {
                values[i] = reader.ReadUInt16();
            }

            return values;
        }
    }
}

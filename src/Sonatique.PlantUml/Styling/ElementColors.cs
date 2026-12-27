// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Styling;

/// <summary>
///     The line style written with a color (<c>line.dashed</c>, <c>##[bold]</c>), in the order PlantUML prefers them when
///     several are written.
/// </summary>
internal enum LinePattern
{
    /// <summary>A plain line.</summary>
    Solid,

    /// <summary>Dashes of 7 with spaces of 7.</summary>
    Dashed,

    /// <summary>Dots of 1 with spaces of 3.</summary>
    Dotted,

    /// <summary>A line 2 wide.</summary>
    Bold,
}

/// <summary>
///     The colors written at an element, a frame, a link or a note (PlantUML's <c>Colors</c>); a part that is not
///     written is null.
/// </summary>
/// <param name="Back">The background: a color without a name (<c>#red</c>), or <c>back:red</c>.</param>
/// <param name="Line">The outline: <c>line:red</c>, <c>line.dashed:red</c>, or <c>##red</c>.</param>
/// <param name="Text">The text: <c>text:red</c>, or <see cref="ElementStyle.AutomaticText"/> for <c>text:automatic</c>.</param>
/// <param name="Header">The background of the header of a class or a map: <c>header:red</c>.</param>
/// <param name="Pattern">The line style: <c>line.dashed</c>, <c>##[dashed]</c>, and their kin.</param>
internal sealed record ElementColors(Rgba32? Back, Rgba32? Line, Rgba32? Text, Rgba32? Header, LinePattern? Pattern)
{
    /// <summary>
    ///     Reads colors at an index: <c>#red</c>, <c>#back:red;line:blue;text:green;header:pink;line.dashed</c>, the older
    ///     <c>##[dashed]green</c>, or one of the first two with the older one after it. As in PlantUML, <c>shadowing:</c>
    ///     and a value that is no color are passed over.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the hash; advanced past the colors and the white space after them.</param>
    /// <param name="location">The location for the error.</param>
    /// <param name="isLink">Whether the colors belong to a link, whose color without a name is that of its line.</param>
    /// <returns>The colors, or null when there is no hash at the index.</returns>
    /// <exception cref="PlantUmlException">Thrown when a part is no color and no line style.</exception>
    public static ElementColors? Read(string text, ref int index, PlantUmlLocation location, bool isLink = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (index >= text.Length || text[index] != '#')
        {
            return null;
        }

        var colors = new ElementColors(null, null, null, null, null);
        if (!IsOlderForm(text, index))
        {
            var end = DiagramDetector.EndOfColor(text, index);
            if (end == index + 1)
            {
                throw NoColor("#", location);
            }

            var first = index + 1;
            for (var start = first; start < end;)
            {
                var semicolon = text.IndexOf(';', start, end - start);
                var stop = semicolon < 0 ? end : semicolon;
                if (stop > start)
                {
                    colors = ReadPart(colors, text, start, stop, location, isLink ? "line" : "back");
                    if (start > first && !text.AsSpan(start, stop - start).ContainsAny(':', '.'))
                    {
                        throw SvekSyntax.Error($"'{DiagramDetector.Shorten(text[start..stop])}' does not say what it colors", location, "name every part after the first, for example #red;line:blue;text:green");
                    }
                }

                start = stop + 1;
            }

            index = end;
            SvekSyntax.SkipSpaces(text, ref index);
        }

        if (IsOlderForm(text, index))
        {
            colors = colors.With(ReadOlderForm(text, ref index, location));
            SvekSyntax.SkipSpaces(text, ref index);
        }

        return colors;
    }

    /// <summary>
    ///     Adds colors that go before these.
    /// </summary>
    /// <param name="other">The other colors, or null.</param>
    /// <returns>The parts of the other colors, and these where the others have none.</returns>
    public ElementColors With(ElementColors? other) => other is null
        ? this
        : new(other.Back ?? Back, other.Line ?? Line, other.Text ?? Text, other.Header ?? Header, other.Pattern ?? Pattern);

    /// <summary>
    ///     Finds a line style by its name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The line style, or null when there is none of that name.</returns>
    public static LinePattern? PatternOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.ToLowerInvariant() switch
        {
            "dashed" => LinePattern.Dashed,
            "dotted" => LinePattern.Dotted,
            "bold" => LinePattern.Bold,
            _ => null,
        };
    }

    /// <summary>
    ///     Applies the colors and the line style to a style, which the drawing then uses as if the skin had set it.
    /// </summary>
    /// <param name="style">The style of the element.</param>
    /// <returns>The style with the parts that are written.</returns>
    public ElementStyle Over(ElementStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var painted = style with { Fill = Back ?? style.Fill, Line = Line ?? style.Line };
        if (Text is { } text)
        {
            painted = painted with { FontColor = text };
        }

        return Pattern switch
        {
            LinePattern.Dashed => painted with { LineWidth = 1, Dash = [7, 7] },
            LinePattern.Dotted => painted with { LineWidth = 1, Dash = [1, 3] },
            LinePattern.Bold => painted with { LineWidth = 2, Dash = null },
            _ => painted,
        };
    }

    /// <summary>
    ///     Reads one part of the colors: a color, a named color, or a line style with or without a color.
    /// </summary>
    /// <param name="colors">The colors of the parts before it.</param>
    /// <param name="text">The text.</param>
    /// <param name="start">The index of the part.</param>
    /// <param name="end">The index after the part.</param>
    /// <param name="location">The location for the error.</param>
    /// <param name="unnamed">The name that a color without one stands for.</param>
    /// <returns>The colors with this part.</returns>
    private static ElementColors ReadPart(ElementColors colors, string text, int start, int end, PlantUmlLocation location, string unnamed)
    {
        var part = text[start..end];
        var colon = part.IndexOf(':', StringComparison.Ordinal);
        var name = (colon < 0 ? part : part[..colon]).ToLowerInvariant();
        Rgba32? color = TryReadColor(part[(colon + 1)..], out var read) ? read : null;
        if (name.StartsWith("line.", StringComparison.Ordinal))
        {
            LinePattern?[] patterns = [colors.Pattern, ReadPattern(name["line.".Length..], location)];
            return colors with { Line = colon < 0 ? colors.Line : color, Pattern = patterns.Min() };
        }

        if (colon < 0 && color is null)
        {
            // #foo:red names a part that is not drawn; #foo: x is a wrong color before a text
            var after = end + 1;
            if (end < text.Length && text[end] == ':')
            {
                DiagramDetector.SkipColorWord(text, ref after);
                if (TryReadColor(text[(end + 1)..after], out _))
                {
                    throw SvekSyntax.Unsupported($"'{DiagramDetector.Shorten(text[start..after])}' is not drawn", location);
                }
            }

            throw NoColor(part, location);
        }

        // A value that is no color takes an earlier one away, as in PlantUML
        return (colon < 0 ? unnamed : name) switch
        {
            "line" => colors with { Line = color },
            "text" => colors with { Text = part[(colon + 1)..].Equals("automatic", StringComparison.OrdinalIgnoreCase) ? ElementStyle.AutomaticText : color },
            "header" => colors with { Header = color },
            "back" => colors with { Back = color },
            _ => colors,
        };
    }

    /// <summary>
    ///     Reads the older form of a line: <c>##</c>, a style in brackets, and a color, both optional.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the first hash; advanced past the color.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The colors with the line alone.</returns>
    private static ElementColors ReadOlderForm(string text, ref int index, PlantUmlLocation location)
    {
        index += 2;
        LinePattern? pattern = null;
        if (index < text.Length && text[index] == '[')
        {
            var close = text.IndexOf(']', index);
            if (close < 0)
            {
                throw SvekSyntax.Error($"'{DiagramDetector.Shorten(text[index..])}' is not closed", location, "close it with ']'");
            }

            pattern = ReadPattern(text[(index + 1)..close], location);
            index = close + 1;
        }

        var start = index;
        DiagramDetector.SkipColorWord(text, ref index);
        return new ElementColors(null, start == index ? null : ReadColor(text[start..index], location), null, null, pattern);
    }

    /// <summary>
    ///     Reads the name of a line style.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The line style.</returns>
    private static LinePattern ReadPattern(string name, PlantUmlLocation location) =>
        PatternOf(name) ?? throw SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' is not a line style", location, "write dashed, dotted or bold");

    /// <summary>
    ///     Reads one color, with or without its hash.
    /// </summary>
    /// <param name="word">The color.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The color.</returns>
    private static Rgba32 ReadColor(string word, PlantUmlLocation location) =>
        TryReadColor(word, out var color) ? color : throw NoColor(word, location);

    /// <summary>
    ///     Tries to read one color, with or without its hash.
    /// </summary>
    /// <param name="word">The color.</param>
    /// <param name="color">Receives the color.</param>
    /// <returns>True when the word is a color.</returns>
    private static bool TryReadColor(string word, out Rgba32 color) =>
        SkinParams.TryParseColor(word.StartsWith('#') ? word : "#" + word, out color);

    /// <summary>
    ///     Decides whether the older form of a line (<c>##</c>) is at an index.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index.</param>
    /// <returns>True when it is.</returns>
    private static bool IsOlderForm(string text, int index) => string.CompareOrdinal(text, index, "##", 0, 2) == 0;

    /// <summary>
    ///     Creates the exception of a word that is no color.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <param name="location">The location.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException NoColor(string word, PlantUmlLocation location) =>
        SvekSyntax.Error($"'{DiagramDetector.Shorten(word)}' is not a color", location, "write a color such as #LightBlue or #AABBCC");
}

// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     The stereotypes written after a name (<c>&lt;&lt;a&gt;&gt; &lt;&lt;(C,red) b&gt;&gt;</c>), as PlantUML's
///     <c>StereotypeDecoration</c> reads them at an element that may have a spot.
/// </summary>
/// <param name="Labels">The texts to show, in order; a blank one is one space.</param>
/// <param name="Spot">The character of the spot, or null.</param>
/// <param name="SpotColor">The color of the spot, or null for the one of the element.</param>
internal sealed record Stereotype(IReadOnlyList<string> Labels, char? Spot, Rgba32? SpotColor)
{
    /// <summary>
    ///     Reads stereotypes as they are written, with the white space around them. This is also all that a state, a
    ///     frame, a link or a note has of them.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index; advanced past the stereotypes read.</param>
    /// <returns>The texts between the brackets, trimmed; one of blanks alone is one space. <c>&lt;&lt;&gt;&gt;</c> is no stereotype.</returns>
    public static IReadOnlyList<string> ReadNames(string text, ref int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        var names = new List<string>();
        var at = index;
        SvekSyntax.SkipSpaces(text, ref at);
        while (string.CompareOrdinal(text, at, "<<", 0, 2) == 0 && text.IndexOf(">>", at + 2, StringComparison.Ordinal) is var close && close > at + 2)
        {
            var name = text[(at + 2)..close].Trim();
            names.Add(name.Length == 0 ? " " : name);
            at = close + 2;
            SvekSyntax.SkipSpaces(text, ref at);
            index = at;
        }

        return names;
    }

    /// <summary>
    ///     Takes the spots out of the stereotypes of an element that may have one. The last spot counts.
    /// </summary>
    /// <param name="names">The stereotypes as written (see <see cref="ReadNames"/>).</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The labels and the spot.</returns>
    /// <exception cref="PlantUmlException">Thrown when the color of a spot is not a color.</exception>
    public static Stereotype From(IReadOnlyList<string> names, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(names);
        var labels = new List<string>();
        var (spot, color) = ((char?)null, (Rgba32?)null);
        foreach (var name in names)
        {
            var label = name;
            if (TryReadSpot(name, location, out var character, out var spotColor, out var rest))
            {
                (spot, color, label) = (character, spotColor, rest);
            }

            if (label.Length > 0)
            {
                labels.Add(label);
            }
        }

        return new Stereotype(labels, spot, color);
    }

    /// <summary>
    ///     Adds the colors in the stereotypes of a state or an action (<c>&lt;&lt;#red;line:blue&gt;&gt;</c>,
    ///     <c>&lt;&lt;##blue&gt;&gt;</c>, and <c>&lt;&lt;###blue&gt;&gt;</c> for the text) to those written beside it. Part
    ///     by part, a stereotype wins over the colors beside it, and a later one over an earlier one.
    /// </summary>
    /// <param name="names">The stereotypes.</param>
    /// <param name="written">The colors written beside the element, or null.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The colors, or null when there is none.</returns>
    /// <exception cref="PlantUmlException">Thrown when a stereotype with a hash is no color, or one is a list of style settings.</exception>
    public static ElementColors? ReadColors(IReadOnlyList<string> names, ElementColors? written, PlantUmlLocation location)
    {
        ArgumentNullException.ThrowIfNull(names);
        var colors = written;
        foreach (var name in names)
        {
            if (!name.StartsWith('#'))
            {
                // <<LineColor:blue;FontColor:red>> is a style, which this version does not read
                if (name.Contains(':', StringComparison.Ordinal) && name.Contains(';', StringComparison.Ordinal))
                {
                    throw SvekSyntax.Unsupported($"'<<{DiagramDetector.Shorten(name)}>>' is not drawn", location);
                }

                continue;
            }

            var end = 0;
            var read = name.StartsWith("###", StringComparison.Ordinal)
                ? SkinParams.TryParseColor(name[2..], out var text) ? new ElementColors(null, null, text, null, null) : null
                : ElementColors.Read(name, ref end, location) is { } parts && end == name.Length ? parts : null;
            colors = read is null
                ? throw SvekSyntax.Error($"'{DiagramDetector.Shorten(name)}' is not a color", location, "write a color such as <<#LightBlue>> or <<#red;line:blue>>")
                : colors?.With(read) ?? read;
        }

        return colors;
    }

    /// <summary>
    ///     Reads the spot at the start of a stereotype: <c>(C)</c> or <c>(C,red)</c>, with an optional comma after it.
    ///     The color is a name or six digits after a hash; anything else, such as <c>(C,#F00)</c>, is a label.
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <param name="location">The location for the error.</param>
    /// <param name="spot">Receives the character.</param>
    /// <param name="color">Receives the color, or null.</param>
    /// <param name="label">Receives the text after the spot.</param>
    /// <returns>True when it starts with a spot.</returns>
    /// <exception cref="PlantUmlException">Thrown when the color has the form of one but is not one.</exception>
    private static bool TryReadSpot(string name, PlantUmlLocation location, out char spot, out Rgba32? color, out string label)
    {
        (spot, color, label) = (default, null, string.Empty);
        var close = name.Length > 2 && name[0] == '(' && !char.IsWhiteSpace(name[1]) ? name.IndexOf(')', 2) : -1;
        if (close < 0)
        {
            return false;
        }

        var inside = name[2..close].Trim();
        if (close > 2)
        {
            var word = inside.StartsWith(',') ? inside[1..].TrimStart() : string.Empty;
            var isHex = word.Length == 7 && word[0] == '#' && word.Skip(1).All(char.IsAsciiHexDigit);
            if (!isHex && (word.Length == 0 || word.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')))
            {
                return false;
            }

            if (!SkinParams.TryParseColor(isHex ? word : "#" + word, out var read))
            {
                throw SvekSyntax.Error($"'{DiagramDetector.Shorten(word)}' is not a color", location, "write a color such as #FF7700 or Orange");
            }

            color = read;
        }

        spot = name[1];
        label = name[(close + 1)..];
        label = (label.StartsWith(',') ? label[1..] : label).Trim();
        return true;
    }
}

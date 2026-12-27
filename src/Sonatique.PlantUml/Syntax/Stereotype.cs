// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     The stereotypes written after a name (<c>&lt;&lt;a&gt;&gt; &lt;&lt;(C,red) b&gt;&gt;</c>), as PlantUML's
///     <c>StereotypeDecoration</c> reads them at an element that may have a spot.
/// </summary>
/// <param name="Labels">The texts to show, in order, with the white space of the names (see <see cref="Shown"/>).</param>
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
    /// <param name="trim">Whether the white space inside the brackets is taken off; one of blanks alone is then one space.</param>
    /// <returns>The texts between the brackets. <c>&lt;&lt;&gt;&gt;</c> is no stereotype.</returns>
    public static IReadOnlyList<string> ReadNames(string text, ref int index, bool trim = true)
    {
        ArgumentNullException.ThrowIfNull(text);
        var names = new List<string>();
        var at = index;
        SvekSyntax.SkipSpaces(text, ref at);
        while (string.CompareOrdinal(text, at, "<<", 0, 2) == 0 && text.IndexOf(">>", at + 2, StringComparison.Ordinal) is var close && close > at + 2)
        {
            var name = text[(at + 2)..close];
            names.Add(trim ? Shown(name) : name);
            at = close + 2;
            SvekSyntax.SkipSpaces(text, ref at);
            index = at;
        }

        return names;
    }

    /// <summary>
    ///     Gets the text to draw for a stereotype whose white space was kept, because <c>hide stereotype</c> compares it:
    ///     without that at its ends, and a blank one as one space.
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <returns>The text.</returns>
    public static string Shown(string name) => string.IsNullOrWhiteSpace(name) ? " " : name.Trim();

    /// <summary>
    ///     Takes the spots out of the stereotypes of an element that may have one. The last spot counts.
    /// </summary>
    /// <param name="names">The stereotypes (see <see cref="ReadNames"/>).</param>
    /// <param name="location">The location for the error.</param>
    /// <param name="isParticipant">
    ///     Whether they are those of a participant, not trimmed. As in PlantUML, each loses one blank at each side, not
    ///     all, and <c>&lt;&lt;O-O&gt;&gt;</c> alone shows no text.
    /// </param>
    /// <returns>The labels and the spot.</returns>
    /// <exception cref="PlantUmlException">Thrown when the color of a spot is not a color.</exception>
    public static Stereotype From(IReadOnlyList<string> names, PlantUmlLocation location, bool isParticipant = false)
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
                if (string.IsNullOrWhiteSpace(label))
                {
                    continue;
                }
            }

            labels.Add(label);
        }

        if (isParticipant)
        {
            labels = labels is [var only] && only.Equals("O-O", StringComparison.OrdinalIgnoreCase) ? [] : labels.ConvertAll(WithoutOuterBlanks);
        }

        return new Stereotype(labels, spot, color);

        static string WithoutOuterBlanks(string text)
        {
            var left = text.StartsWith(' ') ? text[1..] : text;
            return left.EndsWith(' ') ? left[..^1] : left;
        }
    }

    /// <summary>
    ///     Adds the colors in the stereotypes of a state or an action (<c>&lt;&lt;#red;line:blue&gt;&gt;</c>,
    ///     <c>&lt;&lt;##blue&gt;&gt;</c>, and <c>&lt;&lt;###blue&gt;&gt;</c> for the text) to those written beside it. Part
    ///     by part, a stereotype wins over the colors beside it, and a later one over an earlier one. As in PlantUML, a
    ///     line, a text color or a line style that is unknown after <c>##</c> or <c>###</c> is passed over.
    /// </summary>
    /// <param name="names">The stereotypes.</param>
    /// <param name="written">The colors written beside the element, or null.</param>
    /// <param name="statement">The statement that holds the stereotypes, for the error.</param>
    /// <param name="start">The index in the statement where they start.</param>
    /// <returns>The colors, or null when there is none.</returns>
    /// <exception cref="PlantUmlException">Thrown when a stereotype with one hash is no color.</exception>
    public static ElementColors? ReadColors(IReadOnlyList<string> names, ElementColors? written, SourceStatement statement, int start)
    {
        ArgumentNullException.ThrowIfNull(names);
        ArgumentNullException.ThrowIfNull(statement);
        var colors = written;
        foreach (var name in names)
        {
            start = statement.Text.IndexOf(name, start, StringComparison.Ordinal);
            if (name.StartsWith('#'))
            {
                colors ??= new ElementColors(null, null, null, null, null);
                colors = name.StartsWith("##", StringComparison.Ordinal) ? colors.With(ReadLineOrText(name)) : ReadParts(name, colors, statement.Locate(start));
            }

            // (<<LineColor:blue;FontColor:red>> is a style, which this version passes over)
            start += name.Length;
        }

        return colors;
    }

    /// <summary>
    ///     Reads a stereotype that colors the line (<c>##[dashed]blue</c>) or the text (<c>###blue</c>).
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <returns>The colors; what is unknown is null.</returns>
    private static ElementColors ReadLineOrText(string name)
    {
        if (name.StartsWith("###", StringComparison.Ordinal))
        {
            return new ElementColors(null, null, TextColor(name[3..]), null, null);
        }

        // (Without a closing bracket the whole says nothing; an unknown line style is a plain line)
        var close = name.StartsWith("##[", StringComparison.Ordinal) ? name.IndexOf(']', StringComparison.Ordinal) : 1;
        LinePattern? pattern = close > 1 ? ElementColors.PatternOf(name[3..close]) ?? LinePattern.Solid : null;
        return new ElementColors(null, close < 0 ? null : Color(name[(close + 1)..]), null, null, pattern);
    }

    /// <summary>
    ///     Reads a stereotype of colors (<c>#red;line.dashed;text:blue</c>). PlantUML reads it more freely than the colors
    ///     beside an element: every hash and an unknown line style are passed over, and the last color without a name
    ///     counts. An unknown value after a name takes an earlier color away.
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <param name="colors">The colors so far.</param>
    /// <param name="location">The location for the error.</param>
    /// <returns>The colors.</returns>
    /// <exception cref="PlantUmlException">Thrown when a part without a name is no color, or a name is unknown.</exception>
    private static ElementColors ReadParts(string name, ElementColors colors, PlantUmlLocation location)
    {
        var pattern = new[] { "dashed", "dotted", "bold" }.FirstOrDefault(p => name.Contains("line." + p, StringComparison.OrdinalIgnoreCase));
        colors = colors with { Pattern = pattern is null ? colors.Pattern : ElementColors.PatternOf(pattern) };
        foreach (var part in name.Replace("#", string.Empty, StringComparison.Ordinal).Split(';'))
        {
            var colon = part.IndexOf(':', StringComparison.Ordinal);
            var value = part[(colon + 1)..];
            if (colon < 0)
            {
                colors = part.Length == 0 || part.Contains('.', StringComparison.Ordinal) ? colors : colors with
                {
                    Back = Color(part) ?? throw SvekSyntax.Error($"'{DiagramDetector.Shorten(part)}' is not a color", location, "write a color such as <<#LightBlue>> or <<#red;line:blue>>"),
                };
                continue;
            }

            colors = part[..colon].Split('.')[0].ToLowerInvariant() switch
            {
                "back" => colors with { Back = Color(value) },
                "line" => colors with { Line = Color(value) },
                "text" => colors with { Text = TextColor(value) },
                "header" => colors with { Header = Color(value) },
                "arrow" or "shadowing" => colors,
                _ => throw SvekSyntax.Unsupported($"'{DiagramDetector.Shorten(part)}' is not drawn", location),
            };
        }

        return colors;
    }

    /// <summary>
    ///     Reads a color in a stereotype. As PlantUML, it leaves out two hashes at most.
    /// </summary>
    /// <param name="word">The color, with or without its hashes.</param>
    /// <returns>The color, or null when the word is none.</returns>
    private static Rgba32? Color(string word)
    {
        word = word.StartsWith("##", StringComparison.Ordinal) ? word[1..] : word;
        return SkinParams.TryParseColor(word.StartsWith('#') ? word : "#" + word, out var color) ? color : null;
    }

    /// <summary>
    ///     Reads the color of a text in a stereotype: a color, or <c>automatic</c>.
    /// </summary>
    /// <param name="word">The color, with or without its hash.</param>
    /// <returns>The color, or null when the word is none.</returns>
    private static Rgba32? TextColor(string word) =>
        word.TrimStart('#').Equals("automatic", StringComparison.OrdinalIgnoreCase) ? ElementStyle.AutomaticText : Color(word);

    /// <summary>
    ///     Reads the spot at the start of a stereotype, after white space: <c>(C)</c> or <c>(C,red)</c>, with an
    ///     optional comma after it. The color is a name or six digits after a hash; anything else, such as
    ///     <c>(C,#F00)</c>, is a label.
    /// </summary>
    /// <param name="name">The stereotype.</param>
    /// <param name="location">The location for the error.</param>
    /// <param name="spot">Receives the character.</param>
    /// <param name="color">Receives the color, or null.</param>
    /// <param name="label">Receives the text after the spot, not trimmed.</param>
    /// <returns>True when it starts with a spot.</returns>
    /// <exception cref="PlantUmlException">Thrown when the color has the form of one but is not one.</exception>
    private static bool TryReadSpot(string name, PlantUmlLocation location, out char spot, out Rgba32? color, out string label)
    {
        (spot, color, label) = (default, null, string.Empty);
        name = name.TrimStart();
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
        label = label.StartsWith(',') ? label[1..] : label;
        return true;
    }
}

// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     Reads the statements that every kind of diagram has: the page texts (<c>title</c>, <c>header</c>, <c>footer</c>,
///     <c>caption</c>, <c>legend</c>, <c>mainframe</c>), <c>scale</c>, and those that change nothing in the drawing
///     (<c>!pragma</c>, <c>!assume transparent dark</c>, <c>skin</c>, <c>minwidth</c>, <c>page</c>, <c>rotate</c>, and
///     <c>hide</c> of what only another kind has). It refuses a <c>sprite</c>.
/// </summary>
/// <remarks>
///     A parser asks it for each statement outside its own blocks. A statement in another form than PlantUML's is not
///     read, because its first word may be a name (<c>page -&gt; B</c>, <c>title.a -&gt; B</c>, <c>rotate : x</c>);
///     <see cref="Mistake"/> then says what is wrong.
/// </remarks>
/// <param name="limits">The limits of the call (the label length).</param>
internal sealed partial class CommonStatements(PlantUmlLimits limits)
{
    /// <summary>
    ///     Gets the page texts read so far.
    /// </summary>
    public PageTexts Page { get; private set; } = PageTexts.None;

    /// <summary>
    ///     Gets the size that the last <c>scale</c> asks for, or null without one.
    /// </summary>
    public SceneScale? Scale { get; private set; }

    /// <summary>
    ///     Reads a statement (and the lines of its block) when it is a common one.
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the statement; advanced to the last statement read.</param>
    /// <returns>True when the statement was read.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a block is not closed, a text is too long, or a scale is zero, and for a sprite.</exception>
    public bool TryRead(IReadOnlyList<SourceStatement> statements, ref int index)
    {
        ArgumentNullException.ThrowIfNull(statements);
        var statement = statements[index];
        var text = statement.Text;
        var word = DiagramDetector.FirstWord(text);
        switch (word.ToLowerInvariant())
        {
            case "title" or "header" or "footer" or "caption" or "legend" or "left" or "right" or "center" or "mainframe" when EndsWord(text, word.Length):
                return TryReadPageText(statements, ref index);
            case "scale" when ReadScale(text) is { } scale:
                Scale = scale.Factor is 0 or double.NaN
                    ? throw SvekSyntax.Error("the scale must be above zero", statement.Location, "write for example 'scale 1.5'")
                    : scale with { Location = statement.Location };
                return true;
            case "sprite" when IsSprite(text):
                throw SvekSyntax.Unsupported("sprites are not supported", statement.Location);
            default:
                return ChangesNothing(text);
        }
    }

    /// <summary>
    ///     Decides whether a statement that starts with a word of the settings (<c>scale</c>, <c>hide</c>, <c>page</c>,
    ///     <c>set</c>, ...) has the form of one. With another form, the word may be the name of an element.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is a setting.</returns>
    public static bool IsSetting(string text) =>
        ReadScale(text) is not null || SetsSeparator(text) || ChangesNothing(text) || SvekSyntax.Compact(text) is "footbox on" or "footbox off" || HidesPortion(text, out _);

    /// <summary>
    ///     Decides whether a statement defines a sprite: a name and its picture (lines in braces, a file, <c>&lt;svg</c>,
    ///     a name in a library, ...). Without them, or in a link such as <c>sprite o-- B</c>, the word is a name.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    public static bool IsSprite(string text) => Sprite().IsMatch(text) && !LinkOfSprite().IsMatch(text);

    /// <summary>Matches the first line of the forms of PlantUML's <c>CommandFactorySprite</c> and <c>CommandSprite*</c>.</summary>
    [GeneratedRegex(
        """\Asprite\s+\$?[\p{L}\p{N}_](?:[-.\p{L}\p{N}_]*[\p{L}\p{N}_])?(?>\s*)(?:(?:\[[^\]]*\]\s*)?\{|#[^#]+#\S+|:[^:]+:\S+|<svg\b.*|(?<=\s)[^<>"#]+)\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Sprite();

    /// <summary>
    ///     Matches a link whose arrow has the form of a sprite's name, because it ends with a letter or a direction:
    ///     <c>sprite o--o B</c>, <c>sprite o-left B</c>, <c>sprite x-left-B : text</c>. Only lines in braces after such a
    ///     name are a sprite.
    /// </summary>
    [GeneratedRegex(
        """\Asprite\s+[ox0](?>[-.]+)(?:(?:left|right|up|down|le|ri|do|[lrud])(?>[-.]*))?(?:[ox0]?(?>\s+)(?!(?:\[[^\]]*\]\s*)?\{\z)[^<>"#]+|(?>\S+)\s+:\s.*)\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LinkOfSprite();

    /// <summary>
    ///     Decides whether the word of a page text ends at an index: a blank, a colon or nothing follows it.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="end">The index after the word.</param>
    /// <returns>True when it does.</returns>
    public static bool EndsWord(string text, int end)
    {
        ArgumentNullException.ThrowIfNull(text);
        return end == text.Length || text[end] == ':' || char.IsWhiteSpace(text[end]);
    }

    /// <summary>
    ///     Decides whether a statement is one that every kind of diagram has and that changes nothing in the drawing.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    private static bool ChangesNothing(string text)
    {
        var word = DiagramDetector.FirstWord(text);
        var rest = text[word.Length..].Trim();
        return word.ToLowerInvariant() switch
        {
            // (The look of 'skin rose' is passed over, like the other settings of the look that are not drawn)
            "skin" => rest is "rose" or "plantuml",
            "minwidth" => IsNumber(rest, 0),
            "page" => rest.Split(['x', 'X'], StringSplitOptions.TrimEntries) is [var across, var down] && IsNumber(across, 1) && IsNumber(down, 1),
            "rotate" => rest.Length == 0,
            "" => ProgramSetting().IsMatch(text),
            "hide" or "show" or "footbox" =>
                SvekSyntax.Compact(text) is "hide footbox" or "show footbox" or "footbox" or "hide empty description" or "show empty description",
            _ => false,
        };
    }

    /// <summary>Matches a setting of the program: <c>!pragma NAME [value]</c> or <c>!assume transparent dark|light</c>.</summary>
    [GeneratedRegex(@"\A!(?:pragma\s+[a-z_][a-z_0-9]*(?:\s.*)?|assume\s+transparent\s+(?:dark|light))\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProgramSetting();

    /// <summary>
    ///     Decides whether a statement hides or shows a portion of the elements of a class diagram:
    ///     <c>hide|show [kinds, names, stereotypes or visibilities] [empty] members|fields|methods|circle|stereotype</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="ofStereotypes">Receives whether the portion is the stereotypes, which other kinds have too.</param>
    /// <returns>True when it does.</returns>
    public static bool HidesPortion(string text, out bool ofStereotypes)
    {
        ArgumentNullException.ThrowIfNull(text);
        var last = text.LastIndexOfAny([' ', '\t']) + 1;
        var portion = text[last..].ToLowerInvariant();
        ofStereotypes = portion is "stereotype" or "stereotypes";
        var i = 0;
        if ((!SvekSyntax.TryKeyword(text, ref i, "hide") && !SvekSyntax.TryKeyword(text, ref i, "show")) || last < i ||
            !(ofStereotypes || portion is "member" or "members" or "attribute" or "attributes" or "field" or "fields" or "method" or "methods"
                or "circle" or "circles" or "circled"))
        {
            return false;
        }

        // What stands between: words, names in quotes, and stereotypes
        while (i < last)
        {
            var start = i;
            if (text[i] == '"')
            {
                i = text.IndexOf('"', i + 1) + 1;
            }
            else if (string.CompareOrdinal(text, i, "<<", 0, 2) == 0)
            {
                i = text.LastIndexOf(">>", StringComparison.Ordinal) + 2;
            }
            else if (char.IsLetterOrDigit(text[i]) || char.IsWhiteSpace(text[i]) || text[i] is '_' or '.' or ',')
            {
                i++;
            }

            if (i <= start)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Decides whether a statement sets the sign between the names of packages: <c>set namespaceSeparator</c> (or
    ///     <c>set separator</c>) with one sign, <c>::</c>, <c>none</c> or <c>null</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    public static bool SetsSeparator(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return SvekSyntax.Compact(text).Split(' ') is ["set", "namespaceseparator" or "separator", var sign]
            && (sign is "none" or "null" or "::" or @"\\" || (sign.Length == 1 && !char.IsLetterOrDigit(sign[0]) && sign[0] != '#'));
    }

    /// <summary>
    ///     Decides whether words after <c>legend</c> are its position (<c>left</c>, <c>top right</c>, or none), so that its
    ///     text is on the next lines.
    /// </summary>
    /// <param name="words">The words.</param>
    /// <returns>The alignment and whether the legend is above the diagram, or null when the words are the text of the legend.</returns>
    public static (TextAlign Align, bool Top)? LegendPosition(string words)
    {
        ArgumentNullException.ThrowIfNull(words);
        TextAlign? align = null;
        bool? top = null;
        foreach (var word in words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            switch (word.ToLowerInvariant())
            {
                case "left" or "right" or "center" when align is null:
                    align = ParseAlign(word);
                    break;
                case "top" or "bottom" when top is null:
                    top = word.Equals("top", StringComparison.OrdinalIgnoreCase);
                    break;
                default:
                    return null;
            }
        }

        return (align ?? TextAlign.Center, top ?? false);
    }

    /// <summary>
    ///     Explains what is wrong with a statement that starts with a word of the common statements and that nothing read.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>The exception, or null when the statement does not start with such a word.</returns>
    public static PlantUmlException? Mistake(SourceStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var word = DiagramDetector.FirstWord(statement.Text).ToLowerInvariant();
        var shown = $"'{DiagramDetector.Shorten(statement.Text)}'";
        return word switch
        {
            // (mainframe.b; and left.b; are no page texts)
            "left" or "right" or "center" or "mainframe" or "rotate" when !EndsWord(statement.Text, word.Length) => null,
            "left" or "right" or "center" =>
                SvekSyntax.Error($"'{word}' must be followed by 'header' or 'footer'", statement.Location, $"write for example '{word} header text'"),
            "mainframe" => SvekSyntax.Error("the main frame has no text", statement.Location, "write for example 'mainframe Overview'"),
            "scale" => SvekSyntax.Error($"{shown} is not a size", statement.Location, "write for example 'scale 1.5', 'scale 2/3', 'scale 200 width' or 'scale max 800*600'"),
            "skin" or "hide" or "show" => SvekSyntax.Unsupported($"{shown} is not drawn", statement.Location),
            "minwidth" => SvekSyntax.Error($"{shown} is not a width", statement.Location, "write for example 'minwidth 300'"),
            "page" => SvekSyntax.Error($"{shown} is not a number of pages", statement.Location, "write for example 'page 2x1'"),
            "rotate" => SvekSyntax.Error("'rotate' has text after it", statement.Location, "write 'rotate' alone on its line"),
            _ => null,
        };
    }

    /// <summary>
    ///     Explains a color before the name of an element (<c>#red [C]</c>, <c>node #red N</c>), which PlantUML reads and
    ///     does not draw.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index where the color may stand.</param>
    /// <returns>The exception, or null when no color and name stand there.</returns>
    public static PlantUmlException? ColorBeforeName(SourceStatement statement, int index)
    {
        ArgumentNullException.ThrowIfNull(statement);
        var text = statement.Text;
        SvekSyntax.SkipSpaces(text, ref index);
        if (index >= text.Length || text[index] != '#')
        {
            return null;
        }

        var name = DiagramDetector.EndOfColor(text, index);
        return name > index + 1 && name < text.Length && char.IsWhiteSpace(text[name]) && !text.EndsWith('{') && SvekSyntax.IsNameToTheEnd(text, name)
            ? new PlantUmlException(PlantUmlDiagnosticCodes.StatementUnsupported, "the color before the name of an element would be lost", statement.Locate(index), "write it after the name: 'component C #red'")
            : null;
    }

    /// <summary>
    ///     Reads a page text: on one line after its word (with an optional colon, and without the quotes around it), or
    ///     as a block up to <c>end title</c>, ...
    /// </summary>
    /// <param name="statements">The statements of the diagram.</param>
    /// <param name="index">The index of the statement; advanced to the last statement read.</param>
    /// <returns>True when the statement is a page text.</returns>
    private bool TryReadPageText(IReadOnlyList<SourceStatement> statements, ref int index)
    {
        var statement = statements[index];
        var text = statement.Text;
        var word = DiagramDetector.FirstWord(text).ToLowerInvariant();
        var i = word.Length;
        TextAlign? align = null;
        if (word is "left" or "right" or "center")
        {
            align = ParseAlign(word);
            SvekSyntax.SkipSpaces(text, ref i);
            word = SvekSyntax.TryKeyword(text, ref i, "header") ? "header" : SvekSyntax.TryKeyword(text, ref i, "footer") ? "footer" : string.Empty;
            if (word.Length == 0 || !EndsWord(text, i))
            {
                return false;
            }
        }

        string value;
        var rest = text[i..].Trim();
        var position = word == "legend" ? LegendPosition(rest) : null;
        if (position is not null || (rest.Length == 0 && word != "mainframe"))
        {
            (value, index) = SvekSyntax.ReadBlock(statements, index, "end" + word, $"the {word}");
        }
        else
        {
            value = rest.StartsWith(':') ? rest[1..].TrimStart() : rest;
            if (value.Length == 0 || (word == "mainframe" && !value.Any(c => char.IsLetterOrDigit(c) || c is '_' or '.')))
            {
                return false;
            }

            // (As in PlantUML, the frame keeps its quotes)
            value = word != "mainframe" && value.Length > 1 && SvekSyntax.IsQuote(value[0]) && SvekSyntax.IsQuote(value[^1]) ? value[1..^1] : value;
        }

        SvekSyntax.CheckLabel(value, statement.Location, limits);

        // (An empty text takes the room of a line)
        var page = new PageText(value.Length == 0 ? " " : value, TextAlign.Center, statement.Location);
        Page = word switch
        {
            // (An empty title leaves the one before it)
            "title" => string.IsNullOrWhiteSpace(value) ? Page : Page with { Title = page },
            "header" => Page with { Header = page with { Align = align ?? TextAlign.Right } },
            "footer" => Page with { Footer = page with { Align = align ?? TextAlign.Center } },
            "caption" => Page with { Caption = page },
            "mainframe" => Page with { MainFrame = page with { Align = TextAlign.Left } },
            _ => Page with { Legend = page with { Align = position?.Align ?? TextAlign.Center }, LegendOnTop = position?.Top ?? false },
        };
        return true;
    }

    /// <summary>
    ///     Reads <c>scale</c> with a size: <c>N</c>, <c>N/M</c>, or <c>[max] N width</c>, <c>[max] N height</c> and
    ///     <c>[max] W*H</c> (also <c>WxH</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The scale, whose factor may be zero or no number, or null when the text has another form.</returns>
    private static SceneScale? ReadScale(string text)
    {
        var i = 0;
        if (!SvekSyntax.TryKeyword(text, ref i, "scale") || i == text.Length || !char.IsWhiteSpace(text[i]))
        {
            return null;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        var onlySmaller = SvekSyntax.TryKeyword(text, ref i, "max");
        var rest = text[i..].Trim().ToLowerInvariant();
        var end = rest.AsSpan().IndexOfAnyExcept("0123456789.");
        if (!TryNumber(end < 0 ? rest : rest[..end], out var first))
        {
            return null;
        }

        var unit = end < 0 ? string.Empty : rest[end..].Trim();
        var hasBlank = end >= 0 && char.IsWhiteSpace(rest[end]);
        return unit switch
        {
            "" when !onlySmaller => new SceneScale(first, null, null, false),
            "width" when hasBlank => new SceneScale(null, first, null, onlySmaller),
            "height" when hasBlank => new SceneScale(null, null, first, onlySmaller),
            ['*' or 'x', ..] when TryNumber(unit[1..].Trim(), out var height) => new SceneScale(null, first, height, onlySmaller),
            ['/', ..] when !onlySmaller && TryNumber(unit[1..].Trim(), out var divisor) => new SceneScale(divisor == 0 ? double.NaN : first / divisor, null, null, false),
            _ => null,
        };
    }

    /// <summary>
    ///     Reads a number of digits with at most one point, without a sign or an exponent.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="value">Receives the number.</param>
    /// <returns>True when the text is one.</returns>
    private static bool TryNumber(ReadOnlySpan<char> text, out double value) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);

    /// <summary>
    ///     Decides whether a text is a whole number.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="least">The smallest number that counts.</param>
    /// <returns>True when it is.</returns>
    private static bool IsNumber(string text, int least) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= least;

    /// <summary>
    ///     Reads an alignment word.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The alignment.</returns>
    private static TextAlign ParseAlign(string word) => word.ToLowerInvariant() switch
    {
        "left" => TextAlign.Left,
        "right" => TextAlign.Right,
        _ => TextAlign.Center,
    };
}

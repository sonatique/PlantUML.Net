// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Text;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     How the lines of a text block are aligned in its width.
/// </summary>
internal enum TextAlign
{
    /// <summary>Lines start at the left of the block.</summary>
    Left,

    /// <summary>Lines are centered in the block.</summary>
    Center,

    /// <summary>Lines end at the right of the block.</summary>
    Right,
}

/// <summary>
///     Which markup a text has, as PlantUML's <c>CreoleMode</c>, and where its rules go.
/// </summary>
internal enum TextMode
{
    /// <summary>Marks inside the lines, headings, rules, lists, trees, and code: page texts, messages, actions.</summary>
    Full,

    /// <summary>As <see cref="Full"/>, without lists, and two underscores are text: members and labels of links.</summary>
    NoUnderscores,

    /// <summary>Marks inside the lines only: the lines of a tree.</summary>
    Line,

    /// <summary>
    ///     As <see cref="Full"/>, and a line that starts and ends with <c>--</c>, <c>==</c>, <c>..</c> or <c>__</c> divides
    ///     the text into sections, each with a rule across the shape: notes and the elements of a description diagram.
    /// </summary>
    Body,

    /// <summary>As <see cref="NoUnderscores"/>, with the sections of <see cref="Body"/>: the name of a received signal.</summary>
    MemberBody,
}

/// <summary>
///     One laid-out line of text: its runs, its width, its height, and the descent below its baseline.
/// </summary>
/// <param name="Runs">The runs in order; empty for an empty line. A run without text is a gap.</param>
/// <param name="Width">The width (the indent and the sum of the run advances).</param>
/// <param name="Height">The line height (the largest of its fonts, and more with raised or lowered text).</param>
/// <param name="Descent">The distance from the baseline to the bottom of the line.</param>
internal sealed record TextLine(IReadOnlyList<SceneTextRun> Runs, double Width, double Height, double Descent)
{
    /// <summary>
    ///     Gets the space before the runs, which holds the mark of a list item or the branches of a tree.
    /// </summary>
    public double Indent { get; init; }

    /// <summary>
    ///     Gets the alignment that a tag at the start of the line asks for, or null.
    /// </summary>
    public TextAlign? Align { get; init; }

    /// <summary>
    ///     Gets the space above the line.
    /// </summary>
    public double Above { get; init; }

    /// <summary>
    ///     Gets the space below the line.
    /// </summary>
    public double Below { get; init; }

    /// <summary>
    ///     Gets the mark of a list item, the branches of a tree, a table, and the icons, placed relative to the top left
    ///     corner of the line.
    /// </summary>
    public IReadOnlyList<SceneItem> Marks { get; init; } = [];

    /// <summary>
    ///     Gets the picture of a nested diagram, which keeps its look, placed as <see cref="Marks"/>. Its parts are no parts
    ///     of the diagram that has the text, so their role is <c>nested</c>.
    /// </summary>
    public IReadOnlyList<SceneItem> Diagram { get; init; } = [];

    /// <summary>
    ///     Gets the rule at half the height of the line, or null.
    /// </summary>
    public TextRule? Rule { get; init; }

    /// <summary>
    ///     Gets the width of the section that holds the line and the width of the text in it, or null when the line is
    ///     aligned in the whole block.
    /// </summary>
    public (double Outer, double Inner)? Section { get; init; }
}

/// <summary>
///     A laid-out text: lines stacked from the top, with the size of the whole block.
/// </summary>
/// <param name="Lines">The lines from top to bottom.</param>
internal sealed record TextBlock(IReadOnlyList<TextLine> Lines)
{
    /// <summary>
    ///     Gets an empty block.
    /// </summary>
    public static TextBlock Empty { get; } = new([]);

    /// <summary>
    ///     Gets the alignment that the text itself asks for with <c>\l</c> or <c>\r</c>, or null. It wins over the one of
    ///     <see cref="Draw(double, double, TextAlign, string, double?, SceneStroke?, double, Rgba32?)"/>; the texts that PlantUML
    ///     sets without it are laid out with it removed.
    /// </summary>
    public TextAlign? Natural { get; init; }

    /// <summary>
    ///     Gets the width of the block: its widest line.
    /// </summary>
    public double Width => Lines.Count == 0 ? 0 : Lines.Max(l => l.Section?.Outer ?? l.Width);

    /// <summary>
    ///     Gets the height of the block: the sum of its line heights.
    /// </summary>
    public double Height => Lines.Sum(l => l.Above + l.Height + l.Below);

    /// <summary>
    ///     Gets the text of the block, its lines joined with line feeds.
    /// </summary>
    public string Text => string.Join('\n', Lines.Select(l => string.Concat(l.Runs.Select(r => r.Text))));

    /// <summary>
    ///     Draws the block with its top left corner at a point; its rules go across a box.
    /// </summary>
    /// <param name="x">The left of the block.</param>
    /// <param name="top">The top of the block.</param>
    /// <param name="align">The alignment of the lines.</param>
    /// <param name="role">The role of the items.</param>
    /// <param name="width">The width of the box that holds the text, or null for the width of the block.</param>
    /// <param name="line">The outline of the box, which gives the rules their color; null for the color of the text.</param>
    /// <param name="margin">The space between the left of the box and the left of the block.</param>
    /// <param name="fill">The fill of the box, which the small boxes of a tree have too, or null.</param>
    /// <returns>One text item per non-empty line (without runs for a line of blanks), and the shapes of rules, lists, and trees.</returns>
    public IEnumerable<SceneItem> Draw(double x, double top, TextAlign align, string role, double? width = null, SceneStroke? line = null, double margin = 0, Rgba32? fill = null)
    {
        var (left, right) = (x - margin, x - margin + (width ?? Width));
        return Draw(x, top, align, role, line, (rule, y) => rule.Draw(left, right, y, line, role), fill);
    }

    /// <summary>
    ///     Draws the block with its top left corner at a point; a function draws its rules, for a shape without straight
    ///     sides.
    /// </summary>
    /// <remarks>
    ///     A line's baseline is its top plus its height minus its descent, as PlantUML places text; the lines are aligned
    ///     in the width of the block, or of their section.
    /// </remarks>
    /// <param name="x">The left of the block.</param>
    /// <param name="top">The top of the block.</param>
    /// <param name="align">The alignment of the lines.</param>
    /// <param name="role">The role of the items.</param>
    /// <param name="line">The outline of the box, which gives the branches of a tree and the lines of a table their width and their dashes, or null for solid lines of 1.</param>
    /// <param name="drawRule">Draws a rule at a y.</param>
    /// <param name="fill">The fill of the box, which the small boxes of a tree have too, or null.</param>
    /// <returns>The items, as of the other method.</returns>
    public IEnumerable<SceneItem> Draw(double x, double top, TextAlign align, string role, SceneStroke? line, Func<TextRule, double, IEnumerable<SceneItem>> drawRule, Rgba32? fill = null)
    {
        var width = Width;
        var y = top;

        // In PlantUML most texts lose their branches and table lines with an outline of zero; here they are drawn
        var pen = line is { Width: > 0 } ? line : null;
        foreach (var textLine in Lines)
        {
            y += textLine.Above;
            foreach (var item in textLine.Rule is { } rule ? drawRule(rule, y + (textLine.Height / 2)) : [])
            {
                yield return item;
            }

            var (outer, inner) = textLine.Section ?? (width, width);
            var blockAlign = Natural ?? align;
            var lineX = x + ((width - outer) * PartBefore(blockAlign)) + ((inner - textLine.Width) * PartBefore(textLine.Align ?? blockAlign));
            foreach (var mark in textLine.Marks)
            {
                var item = ScenePage.Translate(mark, lineX, y) with { Role = role };
                yield return item is ScenePath { Stroke: { } stroke } path
                    ? path with { Fill = path.Segments[^1].Kind == SceneSegmentKind.Close ? fill : null, Stroke = stroke with { Width = pen?.Width ?? 1, Dash = pen?.Dash } }
                    : item;
            }

            foreach (var item in textLine.Diagram)
            {
                yield return ScenePage.Translate(item, lineX, y) with { Role = "nested", Id = null };
            }

            // As in PlantUML, a text starts after the blanks at its start, which are measured but not drawn
            var (runs, start, blanks) = (textLine.Runs, lineX + textLine.Indent, new List<SceneTextRun>());
            while (runs.Count > 0 && (runs[0].Text.Length == 0 || runs[0].Text[0] == ' '))
            {
                var text = runs[0].Text.TrimStart(' ');
                var rest = text.Length == 0 ? 0 : TextLayout.WidthOf(text, runs[0].Font);
                blanks.Add(runs[0] with { Text = runs[0].Text[text.Length..], Width = runs[0].Width - rest });
                start += runs[0].Width - rest;
                runs = text.Length == 0 ? [.. runs.Skip(1)] : [runs[0] with { Text = text, Width = rest }, .. runs.Skip(1)];
            }

            if (textLine.Runs.Count > 0)
            {
                yield return new SceneText(start, y + textLine.Height - textLine.Descent, runs, new SceneRect(start, y, runs.Sum(r => r.Width), textLine.Height))
                {
                    Role = role,
                    Blanks = blanks,
                };
            }

            y += textLine.Height + textLine.Below;
        }
    }

    /// <summary>
    ///     Gets the part of the free space that is before an aligned text.
    /// </summary>
    /// <param name="align">The alignment.</param>
    /// <returns>The part.</returns>
    private static double PartBefore(TextAlign align) => align switch
    {
        TextAlign.Center => 0.5,
        TextAlign.Right => 1,
        _ => 0,
    };
}

/// <summary>
///     Measures and lays out the texts of a diagram with the widths of the Liberation fonts, as PlantUML measures them
///     with Java's logical fonts, and reads PlantUML's creole markup.
/// </summary>
/// <remarks>
///     <para>
///         <b>Fonts.</b> Only the Liberation fonts are used: <c>SansSerif</c>, <c>sans-serif</c>,
///         <c>Arial</c>, <c>Helvetica</c>, and any unknown family are Liberation Sans (which has the metrics of Arial,
///         Java's <c>SansSerif</c> on Windows), <c>Serif</c> and <c>Times</c> are Liberation Serif, and
///         <c>Monospaced</c> and <c>Courier</c> are Liberation Mono. See <see cref="FontWidths"/> for a character
///         that these fonts lack.
///     </para>
///     <para>
///         <b>Metrics.</b> A run is as wide as the sum of the advances of its glyphs (fractional, no kerning, as Java
///         measures with fractional metrics). A line is as high as the ascent, descent and line gap of its font, where
///         the ascent and the descent are at least those of Java's logical fonts on Windows (2059 and 450 units of 2048),
///         because PlantUML's <c>SansSerif</c> is a logical font whose line makes room for the fonts it falls back on: a
///         line of 14 pixels is 17.609 pixels high.
///     </para>
/// </remarks>
internal sealed partial class TextLayout
{
    /// <summary>The smallest ascent of Java's logical fonts on Windows, as a fraction of the size.</summary>
    internal const double LogicalMinAscent = 2059.0 / 2048.0;

    /// <summary>The smallest descent of Java's logical fonts on Windows, as a fraction of the size.</summary>
    internal const double LogicalMinDescent = 450.0 / 2048.0;

    /// <summary>The family of code and of text between doubled quotes.</summary>
    private const string MonospacedFamily = "Monospaced";

    /// <summary>The diagrams that were found in texts of one statement.</summary>
    private readonly Dictionary<(PlantUmlLocation Location, string Text), (DiagramBlock Diagram, bool IsLocated)> _diagrams = [];

    /// <summary>
    ///     Gets the diagram that has the texts, with the diagrams in them.
    /// </summary>
    public DiagramBlock Block { get; init; } = new(null, default, []);

    /// <summary>
    ///     Gets or sets the skin parameters that the diagrams in the texts get. Each page of a graph has its own.
    /// </summary>
    public IReadOnlyList<SkinParamEntry> Settings { get; set; } = [];

    /// <summary>
    ///     Gets what draws a diagram in a text with <see cref="Settings"/>, or null where the texts have none.
    /// </summary>
    public Func<DiagramBlock, IReadOnlyList<SkinParamEntry>, Scene>? DrawNested { get; init; }

    /// <summary>
    ///     Gets the font that measures a PlantUML font family.
    /// </summary>
    /// <param name="family">The family as PlantUML writes it.</param>
    /// <returns>The font.</returns>
    public static FontKind CssFamily(string family)
    {
        var name = (family ?? string.Empty).Trim().Trim('"', '\'').ToLowerInvariant();
        if (name is "monospaced" or "monospace" or "courier" or "courier new" or "liberation mono" or "consolas")
        {
            return FontKind.Mono;
        }

        return name is "serif" or "times" or "times new roman" or "liberation serif" ? FontKind.Serif : FontKind.Sans;
    }

    /// <summary>
    ///     Gets the height of a line of a font and its descent below the baseline.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <returns>The line height and the descent, in scene units.</returns>
    public (double Height, double Descent) LineMetrics(SceneFont font) => MetricsOf(font);

    /// <inheritdoc cref="LineMetrics"/>
    internal static (double Height, double Descent) MetricsOf(SceneFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        var (ascent, descent, gap) = FontWidths.Metrics(CssFamily(font.Family));
        ascent = Math.Max(ascent, LogicalMinAscent);
        descent = Math.Max(descent, LogicalMinDescent);
        return ((ascent + descent + gap) * font.Size, descent * font.Size);
    }

    /// <summary>
    ///     Measures the advance of a text in a font.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The font.</param>
    /// <returns>The width in scene units.</returns>
    public double Width(string text, SceneFont font) => WidthOf(text, font);

    /// <inheritdoc cref="Width"/>
    internal static double WidthOf(string text, SceneFont font)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(font);
        return FontWidths.Of(text, CssFamily(font.Family), font.Bold, font.Italic, font.Size);
    }

    /// <summary>
    ///     Lays out a text as PlantUML displays it: <c>\n</c> breaks a line, creole markup changes the style of a part or
    ///     makes a line a heading, a rule, or an item, and lines longer than a width are wrapped at spaces.
    /// </summary>
    /// <param name="display">The text as written in the diagram (real line feeds also break lines).</param>
    /// <param name="font">The base font.</param>
    /// <param name="color">The base color.</param>
    /// <param name="wrapWidth">The width at which lines are wrapped, or zero for no wrapping.</param>
    /// <param name="location">The location of the construct, for the exception.</param>
    /// <param name="mode">The markup that the text has.</param>
    /// <returns>The block; empty for an empty text.</returns>
    /// <exception cref="PlantUmlException">Thrown when the text uses creole markup outside the supported subset.</exception>
    public TextBlock Layout(
        string display,
        SceneFont font,
        Rgba32 color,
        double wrapWidth = 0,
        PlantUmlLocation location = default,
        TextMode mode = TextMode.Full)
    {
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(font);
        if (display.Length == 0)
        {
            return TextBlock.Empty;
        }

        // A noncharacter of the source would be read as the character that it stands for
        if (display.AsSpan().ContainsAnyInRange(Hidden, HiddenBackslash))
        {
            display = string.Concat(display.Select(c => c is >= Hidden and <= HiddenBackslash ? '\uFFFD' : c));
        }

        var reader = new BlockReader(this, font, color, wrapWidth, mode, location);
        var sources = SplitLines(display, out var natural);
        for (var i = display.Contains("<<", StringComparison.Ordinal) ? 0 : sources.Count; i < sources.Count; i++)
        {
            // (a nested diagram reads its stereotypes itself)
            if (DrawNested is not null && NestedDiagrams.EndOf(sources, i) is var end and >= 0)
            {
                i = end;
                continue;
            }

            sources[i] = SvekSyntax.Guillemets(sources[i], acrossLines: sources[i].Contains(LineMarks.Newline));
        }

        if (sources.Count > 1 && sources[^1].Length == 0 && NestedDiagrams.IndexOf(sources[^2]) is not null)
        {
            // (as in PlantUML, one empty line after a diagram that ends a text is not of the text)
            sources.RemoveAt(sources.Count - 1);
        }

        // (no source can have it, so this is a defect of the library, and its diagram would be lost)
        if (sources.Exists(line => NestedDiagrams.HasMark(line) && NestedDiagrams.IndexOf(line) is null))
        {
            throw new InvalidOperationException("the mark of a nested diagram is in the middle of a text");
        }

        var block = new TextBlock(reader.Read(sources)) { Natural = mode is TextMode.Body or TextMode.MemberBody ? null : natural };
        if (reader.Unsupported is { } markup)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.MarkupUnsupported,
                $"the creole markup '{markup}' is not supported",
                location,
                "use **bold**, //italic//, \"\"mono\"\", __underline__, --strike--, ~~wave~~, <back>, <sup>, <sub>, <color>, <size>, <font> and icons such as <&star>, and lines with headings, lists, rules, trees and tables");
        }

        return block;
    }

    /// <summary>
    ///     Draws the diagram that lines of a text hold.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="start">The index of its first line, or of its mark.</param>
    /// <param name="end">The index of its last line, or -1 for a mark.</param>
    /// <param name="location">The location of the text.</param>
    /// <returns>The drawing.</returns>
    /// <exception cref="PlantUmlException">Thrown when the diagram cannot be drawn.</exception>
    private Scene DiagramAt(List<string> lines, int start, int end, PlantUmlLocation location)
    {
        if (end < 0)
        {
            return DrawNested!(Block.Nested[NestedDiagrams.IndexOf(lines[start])!.Value], Settings);
        }

        // (an element can lay out its text more than once, and its diagram counts once)
        (DiagramBlock Diagram, bool IsLocated) nested = default;
        try
        {
            var key = (location, string.Join('\n', lines.GetRange(start, end - start)));
            if (!_diagrams.TryGetValue(key, out nested))
            {
                _diagrams[key] = nested = NestedDiagrams.Read(Block, location, lines, start, end);
            }

            return DrawNested!(nested.Diagram, Settings);
        }
        catch (PlantUmlException e) when (!nested.IsLocated)
        {
            // (the diagram is in one line, so its place is that of the text)
            throw new PlantUmlException(e.Code, e.Message, location, e.Hint, e.InnerException);
        }
    }

    /// <summary>
    ///     Splits a display text into its lines: at PlantUML's <c>\n</c> (a backslash and an n, unless the backslash is
    ///     escaped), at real line feeds, and at the marks that end a line. An address in double brackets stays as written.
    /// </summary>
    /// <remarks>
    ///     As in PlantUML, a mark in an address or in a line of a block (<see cref="SourceStatement.JoinLines"/>) stays in
    ///     its line, as a <see cref="LineMarks.Newline"/>: there it breaks a cell, an item or a heading.
    /// </remarks>
    /// <param name="display">The display text.</param>
    /// <param name="natural">Receives the alignment that the last <c>\l</c> or <c>\r</c> asks for, or null.</param>
    /// <returns>The lines, with escaped backslashes undone, and with the marks of backslashes and tabs.</returns>
    internal static List<string> SplitLines(string display, out TextAlign? natural)
    {
        natural = null;
        var lines = new List<string>();
        var current = new StringBuilder();
        var isRaw = false;
        var i = 0;
        while (i < display.Length)
        {
            var c = display[i];
            isRaw = c != '\n' && SourceStatement.IsRawAt(display.AsSpan(i), isRaw);
            var next = !isRaw && i + 1 < display.Length ? display[i + 1] : '\0';
            if (c == '\\' && next is 'n' or 'r' or 'l')
            {
                // PlantUML's \r and \l also break the line, and set all the lines to the right or to the left
                natural = next switch { 'r' => TextAlign.Right, 'l' => TextAlign.Left, _ => natural };
                lines.Add(current.ToString());
                current.Clear();
                i += 2;
                continue;
            }

            if (c == '\\' && next == '\\')
            {
                current.Append(c);
                i += 2;
                continue;
            }

            natural = c switch { LineMarks.NewlineRight => TextAlign.Right, LineMarks.NewlineLeft => TextAlign.Left, _ => natural };
            if (IsLineEnd(c) && (isRaw || (i > 0 && display[i - 1] == '\r')))
            {
                current.Append(LineMarks.Newline);
            }
            else if (c == '\n' || IsLineEnd(c))
            {
                lines.Add(current.ToString());
                current.Clear();
            }
            else if (c != '\r')
            {
                current.Append(c);
            }

            i++;
        }

        lines.Add(current.ToString());
        return lines;
    }

    /// <summary>
    ///     Decides whether a character is a mark that ends a line.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a mark of the four.</returns>
    internal static bool IsLineEnd(char c) => c is >= LineMarks.Newline and <= LineMarks.Breakline;

    /// <summary>
    ///     Measures the styled pieces of one line into a line. As in PlantUML, the pieces stand with their bottoms on one
    ///     line, not with their baselines, and raised or lowered text is moved from there.
    /// </summary>
    /// <param name="pieces">The pieces.</param>
    /// <param name="font">The base font, which gives an empty line its height.</param>
    /// <param name="indent">The space before the pieces.</param>
    /// <param name="mark">The mark of a list item, for a line whose top is at zero, or null.</param>
    /// <returns>The line.</returns>
    private static TextLine Measure(List<CreolePiece> pieces, SceneFont font, double indent = 0, SceneItem? mark = null)
    {
        // Everything is measured upwards from the bottom of a text that is not raised. The top of a circle or a square is
        // ten above it, and a square is three high for PlantUML. A number stands on it.
        var first = pieces.Find(p => p.Rise == 0 && p.Gap is null && p.Icon is null)?.Font ?? font;
        var baseline = BaselineOf(first);
        var (low, high) = mark switch
        {
            SceneText number => (0, number.Box.Height),
            not null => (10 - Math.Floor(Scene.BoundsOf([mark])!.Value.Height), 10),
            _ when pieces.Count == 0 => (0, HeightOf(font)),
            _ => (double.PositiveInfinity, double.NegativeInfinity),
        };
        var markTop = high;
        var runs = new List<SceneTextRun>();
        var icons = new List<(CreoleIcon Icon, double X, double Top)>();
        double width = 0;
        foreach (var piece in pieces)
        {
            if (piece.Gap is { } space)
            {
                runs.Add(new SceneTextRun(string.Empty, piece.Font, piece.Color, space));
                width += space;
                (low, high) = (Math.Min(low, 0), Math.Max(high, 1));
                continue;
            }

            // The lines of the label of an address are one below the other, and the text goes on after the widest. An
            // address without a label takes no space. As PlantUML draws a label, an icon that stands higher than the first
            // part of its line is lower by as much, and one that stands lower is higher.
            List<List<CreolePiece>> lines = piece.Label ?? (piece is { Icon: null, Text: "" } ? [] : [[piece]]);
            var bottom = lines.Count == 0 ? piece.Rise : BoxOf(lines[0][0]).Rise;
            var rest = lines.Sum(line => line.Max(p => BoxOf(p).Height));
            (low, high) = (Math.Min(low, bottom), Math.Max(high, bottom + rest));
            double end = 0;
            double x = 0;
            foreach (var line in lines)
            {
                if (x > 0)
                {
                    runs.Add(new SceneTextRun(string.Empty, piece.Font, piece.Color, -x));
                }

                var lineHeight = line.Max(p => BoxOf(p).Height);
                rest -= lineHeight;
                x = 0;
                foreach (var part in line)
                {
                    var (rise, height) = BoxOf(part);
                    rise = bottom + rest + (lineHeight - height) + (BoxOf(line[0]).Rise - rise);
                    if (part.Icon is { } icon)
                    {
                        icons.Add((icon, indent + width + x, rise + height));
                        runs.Add(new SceneTextRun(string.Empty, part.Font, part.Color, icon.Width));
                        x += icon.Width;
                    }
                    else
                    {
                        x += AddRuns(runs, part, rise + BaselineOf(part.Font) - baseline);
                    }
                }

                end = Math.Max(end, x);
            }

            if (end > x)
            {
                runs.Add(new SceneTextRun(string.Empty, piece.Font, piece.Color, end - x));
            }

            width += end;
        }

        return new TextLine(runs, indent + width, high - low, baseline - low)
        {
            Indent = indent,
            Marks = [.. mark is null ? [] : new[] { ScenePage.Translate(mark, 0, high - markTop) }, .. icons.SelectMany(i => i.Icon.At(i.X, high - i.Top))],
        };

        static (double Rise, double Height) BoxOf(CreolePiece piece) => piece.Icon is { } icon ? (icon.Rise, icon.Height) : (piece.Rise, HeightOf(piece.Font));

        // PlantUML makes no text lower than ten
        static double HeightOf(SceneFont font) => Math.Max(10, MetricsOf(font).Height);

        static double BaselineOf(SceneFont font)
        {
            var (height, descent) = MetricsOf(font);
            return Math.Max(0, 10 - height) + descent;
        }
    }

    /// <summary>
    ///     Adds the runs of a text: a tab goes to the next multiple of eight blanks from the start of the text.
    /// </summary>
    /// <param name="runs">The runs.</param>
    /// <param name="piece">The text with its style.</param>
    /// <param name="rise">How far the text is above the baseline of the line.</param>
    /// <returns>The width of the text.</returns>
    private static double AddRuns(List<SceneTextRun> runs, CreolePiece piece, double rise)
    {
        var parts = piece.Text.Split('\t');
        double x = 0;
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
            {
                var tab = WidthOf("        ", piece.Font);
                var gap = tab - (x % tab);
                runs.Add(new SceneTextRun(string.Empty, piece.Font, piece.Color, gap));
                x += gap;
            }

            if (parts[i].Length > 0)
            {
                var width = WidthOf(parts[i], piece.Font);
                runs.Add(new SceneTextRun(parts[i], piece.Font, piece.Color, width)
                {
                    Underline = piece.Underline,
                    Strike = piece.Strike,
                    Wave = piece.Wave,
                    MarkColor = piece.MarkColor,
                    Background = piece.Back ? piece.MarkColor : null,
                    Rise = rise,
                });
                x += width;
            }
        }

        return x;
    }

    /// <summary>
    ///     Wraps the pieces of a line at spaces so that no line is wider than a width (a word wider than the width stays
    ///     on its own line).
    /// </summary>
    /// <param name="pieces">The pieces of the line.</param>
    /// <param name="wrapWidth">The width, or zero for no wrapping.</param>
    /// <param name="indent">The part of the width that the mark of a list item takes.</param>
    /// <returns>The wrapped lines.</returns>
    private static List<List<CreolePiece>> Wrap(List<CreolePiece> pieces, double wrapWidth, double indent)
    {
        if (!(wrapWidth > 0))
        {
            return [pieces];
        }

        // Split the pieces into words that keep their style, each with the blanks before it, then fill lines greedily
        var words = new List<(List<CreolePiece> Blanks, List<CreolePiece> Pieces)> { ([], []) };
        foreach (var piece in pieces)
        {
            // A gap, an icon, and a label of several parts have no text here: they stay whole and hold on to their neighbors
            var parts = piece.Text.Split(' ');
            for (var i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    if (words[^1].Pieces.Count > 0)
                    {
                        words.Add(([], []));
                    }

                    words[^1].Blanks.Add(piece with { Text = " " });
                }

                if (parts[i].Length > 0 || parts.Length == 1)
                {
                    words[^1].Pieces.Add(piece with { Text = parts[i] });
                }
            }
        }

        // A line of blanks keeps the first of them
        if (words is [{ Pieces.Count: 0 }])
        {
            return [[.. pieces.Take(1)]];
        }

        var lines = new List<List<CreolePiece>>();
        var line = new List<CreolePiece>();
        var lineWidth = indent;
        foreach (var (blanks, word) in words.Where(w => w.Pieces.Count > 0))
        {
            var wordWidth = word.Sum(p => p.Width);
            var space = blanks.Sum(p => p.Width);
            if (line.Count > 0 && lineWidth + space + wordWidth > wrapWidth)
            {
                lines.Add(line);
                line = [];
                lineWidth = indent;
            }

            // Only the first line keeps the blanks at its start
            if (line.Count > 0 || lines.Count == 0)
            {
                line.AddRange(blanks);
                lineWidth += space;
            }

            line.AddRange(word);
            lineWidth += wordWidth;
        }

        lines.Add(line);
        return lines;
    }
}

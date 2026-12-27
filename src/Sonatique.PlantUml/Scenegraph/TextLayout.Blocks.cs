// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     A rule in a text: one or two lines from one side of a shape to the other, with a title in their middle.
/// </summary>
/// <param name="Style">The character that writes it: <c>-</c> thin, <c>=</c> double, <c>.</c> dotted, <c>_</c> as wide as the outline.</param>
/// <param name="Title">The title, or null.</param>
/// <param name="Inset">The space between the sides of the shape and the ends of the rule.</param>
/// <param name="Color">The color where the shape gives none.</param>
internal sealed record TextRule(char Style, TextBlock? Title, double Inset, Rgba32 Color)
{
    /// <summary>
    ///     The outline of a place where PlantUML draws the rules without a color, so that only their space is seen.
    /// </summary>
    public static readonly SceneStroke Hidden = new(new Rgba32(0, 0, 0, 0), 1);

    /// <summary>
    ///     Gets the stroke of the rule.
    /// </summary>
    /// <param name="outline">The outline of the shape, or null.</param>
    /// <returns>The stroke.</returns>
    public SceneStroke Stroke(SceneStroke? outline) =>
        new(outline?.Color ?? Color, Style == '_' && outline is not null ? outline.Width : 1) { Dash = Style == '.' ? [1, 2] : null };

    /// <summary>
    ///     Draws the rule between two sides, with its title in the gap in its middle.
    /// </summary>
    /// <param name="left">The left side.</param>
    /// <param name="right">The right side.</param>
    /// <param name="y">The y of the rule.</param>
    /// <param name="outline">The outline of the shape, or null.</param>
    /// <param name="role">The role of the items.</param>
    /// <returns>The items.</returns>
    public IEnumerable<SceneItem> Draw(double left, double right, double y, SceneStroke? outline, string role) =>
        Draw(_ => (left, right), y, outline, role);

    /// <summary>
    ///     Draws the rule across a shape without straight sides.
    /// </summary>
    /// <param name="sides">Gets the left and the right side of the shape at a y.</param>
    /// <param name="y">The y of the rule.</param>
    /// <param name="outline">The outline of the shape, or null.</param>
    /// <param name="role">The role of the items.</param>
    /// <returns>The items.</returns>
    public IEnumerable<SceneItem> Draw(Func<double, (double Left, double Right)> sides, double y, SceneStroke? outline, string role)
    {
        foreach (var lineY in Lines(y))
        {
            var (start, end) = sides(lineY);
            (start, end) = (start + Inset, end - Inset);
            var half = Title is null ? end - start : (end - start - Title.Width) / 2;
            foreach (var x in Title is null ? [start] : new[] { start, end - half })
            {
                yield return new ScenePath(SceneShapes.Line(x, lineY, x + half, lineY)) { Role = role, Stroke = Stroke(outline) };
            }
        }

        var (left, right) = sides(y);
        foreach (var item in DrawTitle(left, right, y, outline, role))
        {
            yield return item;
        }
    }

    /// <summary>
    ///     Gets the lines of the rule: two for a double one.
    /// </summary>
    /// <param name="y">The y of the rule.</param>
    /// <returns>The y of every line.</returns>
    public double[] Lines(double y) => Style == '=' ? [y, y + 2] : [y];

    /// <summary>
    ///     Draws the title in the middle of the rule.
    /// </summary>
    /// <param name="left">The left side.</param>
    /// <param name="right">The right side.</param>
    /// <param name="y">The y of the rule.</param>
    /// <param name="outline">The outline of the shape, or null.</param>
    /// <param name="role">The role of the items.</param>
    /// <returns>The items; none without a title.</returns>
    public IEnumerable<SceneItem> DrawTitle(double left, double right, double y, SceneStroke? outline, string role)
    {
        if (Title is null)
        {
            return [];
        }

        var x = left + ((right - left - Title.Width) / 2);
        return Title.Draw(x, y - (Title.Height / 2) - 0.5, TextAlign.Left, role, line: outline);
    }
}

/// <content>
///     The markup of whole lines: headings (<c>= a</c>), rules (<c>----</c>, <c>--a--</c>), lists (<c>* a</c>,
///     <c># a</c>), trees (<c>|_ a</c>), and <c>&lt;code&gt;</c>. Tables are in their own file.
/// </content>
internal sealed partial class TextLayout
{
    /// <summary>
    ///     Reads the lines of a text one after the other, as PlantUML's creole parser, and lays them out.
    /// </summary>
    /// <remarks>
    ///     A deep list or tree is a number and no recursion; only the title of a rule is a text in a text, and it has no
    ///     rule of the same kind. The reader is used by one layout on one thread.
    /// </remarks>
    /// <param name="layout">The layout, which measures.</param>
    /// <param name="font">The base font.</param>
    /// <param name="color">The base color.</param>
    /// <param name="wrapWidth">The width at which lines are wrapped, or zero.</param>
    /// <param name="mode">The markup that the text has.</param>
    /// <param name="location">The location of the text.</param>
    private sealed partial class BlockReader(TextLayout layout, SceneFont font, Rgba32 color, double wrapWidth, TextMode mode, PlantUmlLocation location)
    {
        /// <summary>The size of a level of a tree.</summary>
        private const double TreeStep = 8;

        /// <summary>The space above and below a tree or a table, and between a branch and its text.</summary>
        private const double TreeMargin = 2;

        /// <summary>The space above and below the text of a section.</summary>
        private const double SectionMargin = 4;

        /// <summary>The marks inside a line.</summary>
        private readonly CreoleParser _parser = new(font, color, mode is not (TextMode.NoUnderscores or TextMode.MemberBody));

        /// <summary>Whether a rule starts a section.</summary>
        private readonly bool _hasSections = mode is TextMode.Body or TextMode.MemberBody;

        /// <summary>The lines laid out so far.</summary>
        private readonly List<TextLine> _lines = [];

        /// <summary>The last number of every level of the numbered lists.</summary>
        private readonly List<int> _numbers = [];

        /// <summary>The alignment of the line before, which the next line keeps, or null.</summary>
        private TextAlign? _align;

        /// <summary>
        ///     Gets the first markup that is not drawn, or null.
        /// </summary>
        public string? Unsupported => _parser.Unsupported;

        /// <summary>
        ///     Reads the text.
        /// </summary>
        /// <param name="sources">The lines as written.</param>
        /// <returns>The lines, laid out.</returns>
        public List<TextLine> Read(List<string> sources)
        {
            var start = 0;
            for (var i = 0; _hasSections && i < sources.Count; i++)
            {
                if (IsSectionRule(sources[i]))
                {
                    ReadSection(sources, start, i);
                    start = i;
                }

                // (the rules in a nested diagram are its own)
                i = Math.Max(i, NestedDiagrams.EndOf(sources, i));
            }

            ReadSection(sources, start, sources.Count);
            return _lines;
        }

        /// <summary>
        ///     Reads a section: its rule, when it has one, and the lines up to the next rule.
        /// </summary>
        /// <param name="sources">The lines as written.</param>
        /// <param name="start">The index of the first line.</param>
        /// <param name="end">The index after the last line.</param>
        private void ReadSection(List<string> sources, int start, int end)
        {
            _numbers.Clear();
            _align = null;
            var first = _lines.Count;
            if (!_hasSections || start == end || !IsSectionRule(sources[start]))
            {
                ReadLines(sources, start, end);
                SetSection(first, null, new TextBlock(_lines[first..]).Width);
                return;
            }

            var source = sources[start];
            var title = source.Length > 4 ? TitleOf(source[2..^2].Trim()) : null;
            _lines.Add(new TextLine([], 0, title?.Height ?? 0, 0) { Rule = new TextRule(source[0], title, 1, color), Below = title is null ? SectionMargin : 0 });
            ReadLines(sources, start + 1, end);
            var text = new TextBlock(_lines[(first + 1)..]);
            _lines[^1] = _lines[^1] with { Below = _lines[^1].Below + Math.Max(SectionMargin, title is null ? 0 : (title.Height / 2) - text.Height) };
            SetSection(first, title, text.Width);
        }

        /// <summary>
        ///     Gives the lines of a section the width in which they are aligned. A section is as wide as its title needs, and
        ///     its text starts at its left.
        /// </summary>
        /// <param name="first">The index of the first line of the section.</param>
        /// <param name="title">The title, or null.</param>
        /// <param name="width">The width of the text of the section.</param>
        private void SetSection(int first, TextBlock? title, double width)
        {
            // (a received signal has the 6 at each side of its text in its own margins)
            var outer = title is null ? width : mode == TextMode.MemberBody ? Math.Max(width, title.Width + 8 - 12) : Math.Max(width + 6, title.Width + 8);
            var section = (outer, width);
            for (var i = first; i < _lines.Count; i++)
            {
                _lines[i] = _lines[i] with { Section = section };
            }
        }

        /// <summary>
        ///     Reads lines without sections.
        /// </summary>
        /// <param name="sources">The lines as written.</param>
        /// <param name="start">The index of the first line.</param>
        /// <param name="end">The index after the last line.</param>
        private void ReadLines(List<string> sources, int start, int end)
        {
            var i = start;
            while (i < end)
            {
                var source = sources[i];
                var close = NestedDiagrams.EndOf(sources, i);
                if (layout.DrawNested is not null && (close >= 0 || NestedDiagrams.IndexOf(source) is not null))
                {
                    AddDiagram(layout.DiagramAt(sources, i, close, location));
                    i = Math.Max(i, close) + 1;
                    continue;
                }

                if (mode == TextMode.Line)
                {
                    AddText(source, font);
                }
                else if (IsTable(source))
                {
                    var next = i + 1;
                    while (next < end && IsTable(sources[next]))
                    {
                        next++;
                    }

                    AddTable(sources.GetRange(i, next - i));
                    i = next;
                    continue;
                }
                else if (source == "<latex>")
                {
                    _parser.Refuse(source);
                }
                else if (source.StartsWith("|_", StringComparison.Ordinal))
                {
                    var next = i + 1;
                    while (next < end && sources[next].AsSpan().TrimStart(" \t").StartsWith("|_", StringComparison.Ordinal))
                    {
                        next++;
                    }

                    AddTree(sources.GetRange(i, next - i));
                    i = next;
                    continue;
                }
                else if (source == "<code>")
                {
                    // (as in PlantUML, a diagram ends the code, and the closing mark after it is text)
                    close = sources.FindIndex(i + 1, end - i - 1, line => line == "</code>" || NestedDiagrams.IndexOf(line) is not null);
                    close = close < 0 ? end : close;
                    AddCode(sources.GetRange(i + 1, close - i - 1));
                    i = close < end && sources[close] == "</code>" ? close + 1 : close;
                    continue;
                }
                else
                {
                    AddLine(source);
                }

                i++;
            }
        }

        /// <summary>
        ///     Adds the picture of a nested diagram as a line of its own.
        /// </summary>
        /// <param name="scene">The diagram.</param>
        private void AddDiagram(Scene scene)
        {
            var (width, height) = ScenePages.SizeOf(scene);
            var background = new ScenePath(SceneShapes.Rect(0, 0, width, height)) { Role = string.Empty, Fill = scene.Background };
            _lines.Add(new TextLine([], width, height, 0) { Diagram = [background, .. ScenePages.Placed(scene, 0, 0)] });
        }

        /// <summary>
        ///     Adds a line that may be a rule, an item of a list, or a heading.
        /// </summary>
        /// <param name="source">The line as written.</param>
        private void AddLine(string source)
        {
            var isBar = source.Length >= 4 && source.All(c => c == '=');
            if (isBar || IsRule(source, '-') || IsRule(source, '=') || IsRule(source, '.'))
            {
                // As in PlantUML, a %newline() in the title makes one rule more, and the title stands at the left
                foreach (var part in PartsOf(isBar ? string.Empty : source[2..^2]))
                {
                    var title = part.Length == 0 ? null : TitleOf(part) with { Natural = null };
                    _align = title?.Lines.LastOrDefault()?.Align ?? _align;
                    _lines.Add(new TextLine([], title?.Width ?? 10, title?.Height ?? 10, 0) { Rule = new TextRule(source[0], title, 0, color) });
                }

                return;
            }

            var hasLists = mode is not (TextMode.NoUnderscores or TextMode.MemberBody);
            if (hasLists && StarsOf(source) is var stars and > 0)
            {
                // A circle on the first level and squares below it
                var mark = stars == 1 ? SceneShapes.Ellipse(5.5, 2.5, 2.5, 2.5) : SceneShapes.Rect((8 * stars) - 7, 0, 3.5, 3.5);
                AddText(source[stars..].Trim(), font, stars == 1 ? 12 : 8 * stars, new ScenePath(mark) { Role = string.Empty, Fill = color });
                return;
            }

            // The last character is never a part of the mark: a line of signs only is an item or a heading with one
            if (hasLists && LengthOf(source, '#') is var signs and > 0)
            {
                while (_numbers.Count < signs)
                {
                    _numbers.Add(0);
                }

                _numbers.RemoveRange(signs, _numbers.Count - signs);
                foreach (var item in PartsOf(source[signs..].Trim()))
                {
                    var number = string.Create(CultureInfo.InvariantCulture, $"{++_numbers[^1]}.");
                    var (left, width) = (layout.Width("9. ", font) * (signs - 1), layout.Width(number, font));
                    var (height, descent) = layout.LineMetrics(font);
                    var mark = new SceneText(left, height - descent, [new SceneTextRun(number, font, color, width)], new SceneRect(left, 0, width, height)) { Role = string.Empty };
                    AddText(item, font, left + width + layout.Width(".", font), mark);
                }

                return;
            }

            if (LengthOf(source, '=') is var level and > 0)
            {
                var heading = level > 3 ? font with { Italic = true } : font with { Bold = true, Size = font.Size + (level == 3 ? 1 : 6 - (2 * level)) };
                AddText(source[level..].Trim(), heading);
                return;
            }

            AddText(source, font);
        }

        /// <summary>
        ///     Adds a text with marks inside it. As in PlantUML, each line that a <c>%newline()</c> breaks off is an item or a
        ///     heading too. The other marks break the line inside its item, where PlantUML draws a character without a picture.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="lineFont">The font of the line.</param>
        /// <param name="indent">The space before the text.</param>
        /// <param name="mark">The mark in that space, for a line whose top is at zero, or null.</param>
        private void AddText(string text, SceneFont lineFont, double indent = 0, SceneItem? mark = null)
        {
            foreach (var part in PartsOf(text))
            {
                var first = mark;
                foreach (var line in LinesOf(part))
                {
                    var parsed = _parser.Parse(line, lineFont);
                    _align = _parser.Align ?? _align;

                    // As in PlantUML, a line with nothing to draw is a blank, and lines with a largest width are not aligned by a tag
                    foreach (var pieces in Wrap(parsed.Count == 0 && first is null ? _parser.Parse(" ", lineFont) : parsed, wrapWidth, indent))
                    {
                        _lines.Add(Measure(pieces, lineFont, indent, first) with { Align = wrapWidth > 0 ? null : _align });
                        first = null;
                    }
                }
            }
        }

        /// <summary>
        ///     Splits a line of a block at each <c>%newline()</c>, the only mark that PlantUML reads there. As in PlantUML, the
        ///     ones at its end break nothing off.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <returns>The parts; none for a line of these marks only.</returns>
        private static string[] PartsOf(string line) =>
            line.TrimEnd(LineMarks.Newline) is var rest && rest.Length == 0 && line.Length > 0 ? [] : rest.Split(LineMarks.Newline);

        /// <summary>
        ///     Splits a part of a line of a block at the other marks. Here too the ones at its end break nothing off.
        /// </summary>
        /// <param name="part">The part, as of <see cref="PartsOf"/>.</param>
        /// <returns>The lines, at least one.</returns>
        private static string[] LinesOf(string part) => part.TrimEnd(LineMarks.LineEnds).Split(LineMarks.LineEnds);

        /// <summary>
        ///     Adds the lines between <c>&lt;code&gt;</c> and <c>&lt;/code&gt;</c>: nothing is read in them.
        /// </summary>
        /// <param name="sources">The lines as written.</param>
        private void AddCode(List<string> sources)
        {
            _align = null;
            var mono = font with { Family = MonospacedFamily };
            var (height, descent) = layout.LineMetrics(mono);

            // PlantUML gives a tab no width here
            sources = [.. sources.SelectMany(source => source.Split(LineMarks.LineEnds)).Select(source => source
                .Replace("\t", string.Empty).Replace(LineMarks.Tab.ToString(), string.Empty).Replace(LineMarks.Backslash, '\\'))];
            var width = sources.Select(source => layout.Width(source, mono)).DefaultIfEmpty().Max();
            foreach (var source in sources)
            {
                var run = new SceneTextRun(source, mono, color, layout.Width(source, mono));
                _lines.Add(source.Length == 0 ? new TextLine([], width, 0, 0) : new TextLine([run], width, height, descent));
            }
        }

        /// <summary>
        ///     Adds a tree: every line has a branch to it from the line above it on its level or on the level before.
        /// </summary>
        /// <param name="sources">The lines as written; two blanks or a tab before <c>|_</c> are one level.</param>
        private void AddTree(List<string> sources)
        {
            _align = null;
            var first = _lines.Count;
            var ends = new Dictionary<int, double>();
            double top = 0;

            // PlantUML breaks the line of a tree at \n also in a block
            foreach (var source in sources.SelectMany(SplitWritten))
            {
                var (i, level) = (0, 1);
                while (i < source.Length && (source[i] == '\t' || (source[i] == ' ' && i + 1 < source.Length && source[i + 1] == ' ')))
                {
                    i += source[i] == '\t' ? 1 : 2;
                    level++;
                }

                var rest = source.AsSpan().TrimStart(" \t");
                var text = rest.StartsWith("|_", StringComparison.Ordinal) ? rest[2..].ToString() : source;
                var x = level * TreeStep;
                var lines = LinesOf(text).Select(line => Measure(_parser.Parse(line.Length == 0 ? " " : line, hasAlign: false), font, x + TreeStep + TreeMargin)).ToList();
                var line = lines[0];
                var y = line.Height / 2;
                var from = Math.Max(ends.GetValueOrDefault(level), ends.GetValueOrDefault(level - 1));
                ends[level] = top + y;
                var stroke = new SceneStroke(color, 1);
                _lines.Add(line with
                {
                    Marks =
                    [
                        new ScenePath(SceneShapes.Rect(x + TreeStep - 1, y - 1, 2, 2)) { Role = string.Empty, Stroke = stroke },
                        new ScenePath(SceneShapes.Line(x, y, x + TreeStep, y)) { Role = string.Empty, Stroke = stroke },
                        new ScenePath(SceneShapes.Line(x, from - top, x, y)) { Role = string.Empty, Stroke = stroke },
                        .. line.Marks,
                    ],
                });
                _lines.AddRange(lines[1..]);
                top += lines.Sum(l => l.Height);
            }

            // The lines are one block: they have the same width, so that they are aligned as one
            var width = _lines.Skip(first).Max(line => line.Width);
            for (var i = first; i < _lines.Count; i++)
            {
                _lines[i] = _lines[i] with { Width = width };
            }

            _lines[first] = _lines[first] with { Above = TreeMargin };
            _lines[^1] = _lines[^1] with { Below = TreeMargin };
        }

        /// <summary>
        ///     Lays out the title of a rule. As in PlantUML, the marks in it are read as in a text of one line; its backslashes
        ///     stand as written.
        /// </summary>
        /// <param name="title">The title as written.</param>
        /// <returns>The title.</returns>
        private TextBlock TitleOf(string title)
        {
            var reader = new BlockReader(layout, font, color, 0, TextMode.Full, location);
            var lines = SplitLines(SourceStatement.JoinLines([title]).Replace("\r", string.Empty, StringComparison.Ordinal), out var natural);
            var block = new TextBlock(reader.Read(lines)) { Natural = natural };
            if (reader.Unsupported is { } markup)
            {
                _parser.Refuse(markup);
            }

            return block;
        }

        /// <summary>
        ///     Decides whether a line starts a section.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <returns>True for a line that starts and ends with one of the four pairs.</returns>
        private static bool IsSectionRule(string line) =>
            line.Length > 1 && line[0] == line[1] && line[^1] == line[0] && line[^2] == line[0] && line[0] is '-' or '=' or '.' or '_' && line != "...";

        /// <summary>
        ///     Decides whether a line is a rule inside a section: a pair at its start and at its end, and none of its
        ///     characters between them.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="c">The character of the rule.</param>
        /// <returns>True for a rule.</returns>
        private static bool IsRule(string line, char c) =>
            line.Length >= 4 && line[0] == c && line[1] == c && line[^1] == c && line[^2] == c && !line.AsSpan(2, line.Length - 4).Contains(c);

        /// <summary>
        ///     Counts the signs at the start of a line, without its last character.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <param name="c">The sign.</param>
        /// <returns>The number of signs.</returns>
        private static int LengthOf(string line, char c)
        {
            var i = 0;
            while (i + 1 < line.Length && line[i] == c)
            {
                i++;
            }

            return i;
        }

        /// <summary>
        ///     Counts the stars of a list item. Stars before a blank make an item; other stars do when the stars after them
        ///     are bold text only, so that <c>**a** b</c> is no item.
        /// </summary>
        /// <param name="line">The line.</param>
        /// <returns>The number of stars, or zero when the line is no item.</returns>
        private static int StarsOf(string line)
        {
            var stars = line.AsSpan().IndexOfAnyExcept('*');
            if (stars <= 0)
            {
                return 0;
            }

            var i = stars;
            while (i < line.Length)
            {
                if (line[i] != '*')
                {
                    i++;
                    continue;
                }

                // Two stars, a text, and two stars
                var close = i + 1 < line.Length && line[i + 1] == '*' ? line.IndexOf('*', i + 2) : -1;
                if (close <= i + 2 || close + 1 == line.Length || line[close + 1] != '*')
                {
                    break;
                }

                i = close + 2;
            }

            return i == line.Length || (char.IsWhiteSpace(line[stars]) && stars + 1 < line.Length) ? stars : 0;
        }
    }
}

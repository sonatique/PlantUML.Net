// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Scenegraph;

/// <content>
///     The markup of tables: <c>|= a |= b |</c>, <c>| a |&lt;#red&gt; b |</c>, <c>&lt;#yellow,#blue&gt;| a |</c>.
/// </content>
internal sealed partial class TextLayout
{
    /// <summary>The noncharacter that stands for the bar of <c>\|</c> while a line is split into cells.</summary>
    private const char HiddenBar = '\uFDDB';

    /// <summary>The noncharacter that stands for a doubled backslash while a cell is split into lines.</summary>
    private const char HiddenBackslash = '\uFDDC';

    /// <summary>
    ///     Decides whether a line of a text is a line of a table.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True when it starts and ends with a bar, with or without a color before the first one.</returns>
    public static bool IsTable(string line) => TableLine().IsMatch(line);

    [GeneratedRegex(@"\A(?:<(?<row>#[A-Za-z0-9_]+)(?:,(?<grid>#?[A-Za-z0-9_]+))?>)?\|.*\|\z", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex TableLine();

    /// <summary>
    ///     Reads what comes before the text of a cell: the sign of a head cell, and a color.
    /// </summary>
    [GeneratedRegex(@"\A(?<head>=?)(?:=?\s*<(?<fill>#[A-Za-z0-9_]+)(?:,#?[A-Za-z0-9_]+)?>)?", RegexOptions.CultureInvariant)]
    private static partial Regex CellStart();

    /// <content>The tables of a text.</content>
    private sealed partial class BlockReader
    {
        /// <summary>
        ///     Adds a table as one line. A column is as wide as its widest cell and a row as high as its highest one, with
        ///     no space around the texts. The lines of the grid go through the whole table, also where a row has fewer
        ///     cells.
        /// </summary>
        /// <param name="sources">The lines as written.</param>
        private void AddTable(List<string> sources)
        {
            _align = null;
            var bold = font with { Bold = true };
            var (normal, head) = ((font, new CreoleParser(font, color, true)), (bold, new CreoleParser(bold, color, true)));
            var starts = sources.ConvertAll(source => TableLine().Match(source));
            var rows = sources.ConvertAll(source => CellsOf(source, normal, head));
            if ((normal.Item2.Unsupported ?? head.Item2.Unsupported) is { } markup)
            {
                _parser.Refuse(markup);
            }

            var lefts = new double[rows.Max(row => row.Count) + 1];
            foreach (var row in rows)
            {
                for (var i = 0; i < row.Count; i++)
                {
                    lefts[i + 1] = Math.Max(lefts[i + 1], row[i].Text.Width);
                }
            }

            for (var i = 1; i < lefts.Length; i++)
            {
                lefts[i] += lefts[i - 1];
            }

            var items = new List<SceneItem>();
            var tops = new List<double> { 0 };
            for (var r = 0; r < rows.Count; r++)
            {
                var (row, top) = (rows[r], tops[^1]);
                var height = row.Select(cell => cell.Text.Height).DefaultIfEmpty().Max();
                AddBox(starts[r].Groups["row"], 0, lefts[^1]);
                for (var i = 0; i < row.Count; i++)
                {
                    var (fill, text) = row[i];
                    AddBox(fill, lefts[i], lefts[i + 1]);

                    // The only line of a cell can go to the right of the column; more lines are aligned among themselves
                    var x = text.Lines is [{ Align: TextAlign.Right }] ? lefts[i + 1] - text.Width : lefts[i];
                    items.AddRange(text.Draw(x, top, TextAlign.Left, string.Empty));
                }

                tops.Add(top + height);

                void AddBox(Group fill, double left, double right)
                {
                    if (fill.Success)
                    {
                        items.Add(new ScenePath(SceneShapes.Rect(left, top, right - left, height)) { Role = string.Empty, Fill = ColorOrWhite(fill.Value) });
                    }
                }
            }

            // The first line gives the grid its color
            var grid = starts[0].Groups["grid"];
            var stroke = new SceneStroke(grid.Success ? ColorOrWhite(grid.Value) : color, 1);
            var lines = tops.Select(y => SceneShapes.Line(0, y, lefts[^1], y)).Concat(lefts.Select(x => SceneShapes.Line(x, 0, x, tops[^1])));
            items.AddRange(lines.Select(line => new ScenePath(line) { Role = string.Empty, Stroke = stroke }));
            _lines.Add(new TextLine([], lefts[^1], tops[^1], 0) { Above = TreeMargin, Below = TreeMargin, Marks = items });
        }

        /// <summary>
        ///     Reads the cells of a line of a table. Two bars with nothing between them make no cell.
        /// </summary>
        /// <param name="source">The line as written.</param>
        /// <param name="normal">The font of a cell and its marks.</param>
        /// <param name="head">The font of a head cell and its marks.</param>
        /// <returns>The cells, each with its color and its text.</returns>
        private static List<(Group Fill, TextBlock Text)> CellsOf(string source, (SceneFont Font, CreoleParser Marks) normal, (SceneFont Font, CreoleParser Marks) head)
        {
            var cells = new List<(Group, TextBlock)>();
            var bars = source[source.IndexOf('|')..].Replace("\\|", HiddenBar.ToString());
            foreach (var cell in bars.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                var start = CellStart().Match(cell);
                var (cellFont, marks) = start.Groups["head"].Length > 0 ? head : normal;
                var lines = new List<TextLine>();
                foreach (var line in SplitWritten(cell[start.Length..].Replace(HiddenBar, '|')).SelectMany(line => line.Split(LineMarks.LineEnds)))
                {
                    // PlantUML takes the short tag off before the line is read as any other line
                    var isRight = line.StartsWith("<r>", StringComparison.Ordinal);
                    var pieces = marks.Parse(isRight ? line[3..] : line);
                    var align = marks.Align ?? (isRight ? TextAlign.Right : null);
                    lines.Add(Measure(pieces.Count > 0 ? pieces : marks.Parse(" "), cellFont) with { Align = align });
                }

                cells.Add((start.Groups["fill"], new TextBlock(lines)));
            }

            return cells;
        }

        /// <summary>
        ///     Splits a line of a table or a tree at every <c>\n</c> and every <c>%newline()</c>. A doubled backslash is a
        ///     backslash.
        /// </summary>
        /// <param name="text">The text as written.</param>
        /// <returns>The lines.</returns>
        private static IEnumerable<string> SplitWritten(string text) =>
            text.Replace(@"\\", HiddenBackslash.ToString()).Replace(@"\n", LineMarks.Newline.ToString()).Split(LineMarks.Newline).Select(line => line.Replace(HiddenBackslash, '\\'));
    }
}

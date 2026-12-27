// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Json;

/// <summary>
///     The table of a JSON value below the title of its box (PlantUML's <c>TextBlockCucaJSon</c>): an object is a row
///     for each key with its value beside it, an array a row for each value, and an object or an array inside another
///     one is a table in its cell.
/// </summary>
/// <remarks>
///     The table is measured once and is immutable afterwards. An empty object or array has no size. The items carry the
///     id of the entity and one of the roles <c>json-separator</c>, <c>json-key</c>, and <c>json-value</c>. The outline
///     and the title are drawn by the owner of the table.
/// </remarks>
internal sealed class JsonTable : ISvekEntityImage, ISvekRows
{
    /// <summary>The space beside the text of a cell.</summary>
    private const double CellMarginX = 5;

    /// <summary>The space above and below the text of a cell.</summary>
    private const double CellMarginY = 2;

    /// <summary>The value.</summary>
    private readonly JsonValue _value;

    /// <summary>The measured value.</summary>
    private readonly Cell _root;

    /// <summary>The id the items carry.</summary>
    private readonly string _id;

    /// <summary>The stroke of the rules.</summary>
    private readonly SceneStroke _stroke;

    /// <summary>The fill of the box, which is also that of the marks of a tree.</summary>
    private readonly Rgba32? _fill;

    /// <summary>
    ///     Measures the table of a value.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="id">The id of the entity.</param>
    /// <param name="style">The font, the text color, the line color, and the fill of the box.</param>
    /// <param name="minWidth">The width of the box that the table fills, when the table is narrower.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <exception cref="PlantUmlException">Thrown when a text uses markup that is not supported.</exception>
    public JsonTable(JsonValue value, string id, ElementStyle style, double minWidth, TextLayout text)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(text);
        (_value, _id) = (value, id);
        _stroke = new SceneStroke(style.Line ?? default, 1);
        _fill = style.Fill;
        _root = Measure(value, style, text);
        Width = Math.Max(_root.Width, minWidth);
    }

    /// <inheritdoc/>
    public double Width { get; }

    /// <inheritdoc/>
    public double Height => _root.Height;

    /// <inheritdoc/>
    public SvekClip Clip => new(ClipShape.Rectangle, new SceneRect(0, 0, Width, Height));

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(double x, double y)
    {
        var items = new List<SceneItem>();
        Draw(_root, x, y, Width, items);
        return items;
    }

    /// <inheritdoc/>
    public SceneRect? RowOf(string member) =>
        _value is JsonObject o && o.Members.Select(m => m.Key.Text).ToList().IndexOf(member) is var row and >= 0
            ? new SceneRect(0, _root.Rows.Take(row).Sum(r => r.Height), Width, _root.Rows[row].Height)
            : null;

    /// <summary>
    ///     Measures a value and the values inside it.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="style">The style of the texts.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The cell.</returns>
    private static Cell Measure(JsonValue value, ElementStyle style, TextLayout text)
    {
        if (value is JsonScalar scalar)
        {
            var block = Layout(scalar, style, text);
            return new Cell(block.Width + (2 * CellMarginX), block.Height + (2 * CellMarginY), block, 0, []);
        }

        List<Row> rows = value is JsonObject o
            ? [.. o.Members.Select(m => new Row(Layout(m.Key, style, text), Measure(m.Value, style, text)))]
            : [.. ((JsonArray)value).Items.Select(v => new Row(null, Measure(v, style, text)))];
        var keyWidth = rows.Max(r => r.Key?.Width + (2 * CellMarginX)) ?? 0;
        var valueWidth = rows.Count == 0 ? 0 : rows.Max(r => r.Value.Width);
        return new Cell(keyWidth + valueWidth, rows.Sum(r => r.Height), null, keyWidth, rows);
    }

    /// <summary>
    ///     Lays out the text of a cell.
    /// </summary>
    /// <param name="scalar">The text.</param>
    /// <param name="style">The style.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The block.</returns>
    private static TextBlock Layout(JsonScalar scalar, ElementStyle style, TextLayout text)
    {
        // PlantUML keeps a line end of JSON (\n) in the line, where it shows as a blank; a text breaks at \\n. An empty
        // text is as high as a blank
        var line = scalar.Text.Length == 0 ? "\u00A0" : scalar.Text.Replace('\n', ' ').Replace('\r', ' ');

        // PlantUML sees no heading, rule or list of several items in a line with such a line end (it still sees one item,
        // or a tree)
        var mode = scalar.Text.AsSpan().ContainsAny('\n', '\r') ? TextMode.Line : TextMode.Full;
        return text.Layout(line, new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic), style.FontColor, 0, scalar.Location, mode);
    }

    /// <summary>
    ///     Draws a cell and the cells inside it.
    /// </summary>
    /// <param name="cell">The cell.</param>
    /// <param name="x">The left.</param>
    /// <param name="y">The top.</param>
    /// <param name="width">The width up to the right border of the box.</param>
    /// <param name="items">Receives the items in paint order.</param>
    private void Draw(Cell cell, double x, double y, double width, List<SceneItem> items)
    {
        if (cell.Text is not null)
        {
            items.AddRange(cell.Text.Draw(x + CellMarginX, y + CellMarginY, TextAlign.Left, "json-value", line: _stroke, fill: _fill).Select(t => t with { Id = _id }));
            return;
        }

        if (cell.KeyWidth > 0)
        {
            items.Add(Rule(x + cell.KeyWidth, y, x + cell.KeyWidth, y + cell.Height));
        }

        foreach (var (i, row) in cell.Rows.Index())
        {
            // The first value of an array has no line above it, not even below the title
            if (i > 0 || row.Key is not null)
            {
                items.Add(Rule(x, y, x + width, y));
            }

            if (row.Key is not null)
            {
                items.AddRange(row.Key.Draw(x + CellMarginX, y + CellMarginY, TextAlign.Left, "json-key", line: _stroke, fill: _fill).Select(t => t with { Id = _id }));
            }

            Draw(row.Value, x + cell.KeyWidth, y, width - cell.KeyWidth, items);
            y += row.Height;
        }
    }

    /// <summary>
    ///     Creates a line between cells.
    /// </summary>
    /// <param name="x1">The x of its start.</param>
    /// <param name="y1">The y of its start.</param>
    /// <param name="x2">The x of its end.</param>
    /// <param name="y2">The y of its end.</param>
    /// <returns>The line.</returns>
    private ScenePath Rule(double x1, double y1, double x2, double y2) =>
        new(SceneShapes.Line(x1, y1, x2, y2)) { Role = "json-separator", Id = _id, Stroke = _stroke };

    /// <summary>
    ///     A measured value.
    /// </summary>
    /// <param name="Width">The width.</param>
    /// <param name="Height">The height.</param>
    /// <param name="Text">The text of a single value, or null for an object or an array.</param>
    /// <param name="KeyWidth">The width of the column of the keys; zero for an array and for an empty object.</param>
    /// <param name="Rows">The rows of an object or an array.</param>
    private sealed record Cell(double Width, double Height, TextBlock? Text, double KeyWidth, IReadOnlyList<Row> Rows);

    /// <summary>
    ///     A row of an object or an array.
    /// </summary>
    /// <param name="Key">The key, or null in an array.</param>
    /// <param name="Value">The value.</param>
    private sealed record Row(TextBlock? Key, Cell Value)
    {
        /// <summary>Gets the height: that of the higher of both cells.</summary>
        public double Height { get; } = Math.Max(Key?.Height + (2 * CellMarginY) ?? 0, Value.Height);
    }
}

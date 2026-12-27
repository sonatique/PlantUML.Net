// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Json;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;

namespace Sonatique.PlantUml.Class;

/// <content>
///     The object, map, and JSON boxes (PlantUML's <c>EntityImageObject</c>, <c>EntityImageMap</c>,
///     <c>TextBlockMap</c>, and <c>EntityImageJson</c>).
/// </content>
internal static partial class ClassRenderer
{
    /// <summary>The space beside the name of an object or a map (<c>xMarginCircle</c>).</summary>
    private const double ObjectMarginX = 5;

    /// <summary>The padding around the name of an object or a map (the <c>object</c> padding of the skin).</summary>
    private const double ObjectPadding = 2;

    /// <summary>The width of the fields of an object that has none (<c>TextBlockEmpty(10, 16)</c>).</summary>
    private const double EmptyFieldsWidth = 10;

    /// <summary>The height of the fields of an object that has none.</summary>
    private const double EmptyFieldsHeight = 16;

    /// <summary>The height below the title of a JSON box whose value is empty (<c>marginEmptyFieldsOrMethod</c>).</summary>
    private const double EmptyJsonHeight = 13;

    /// <summary>The margin of a map cell beside its text.</summary>
    private const double MapCellMarginX = 5;

    /// <summary>The width that the second column of a map has for an entry without a value.</summary>
    private const double MapLinkWidth = 7;

    /// <summary>The margin of a map cell above and below its text.</summary>
    private const double MapCellMarginY = 2;

    /// <summary>
    ///     Builds the image of an object: its centered stereotypes and name, then its fields below a line.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <param name="minHeight">The least height.</param>
    /// <returns>The image.</returns>
    private static ClassImage ObjectImage(Painter painter, ClassPortions portions, double minHeight)
    {
        var (name, stereotype, titleWidth, titleHeight) = MeasureObjectTitle(painter, portions);
        var body = ClassBody.Shown(painter.Entity.Body, portions.HiddenMembers);
        var emptyFields = portions.Fields && body.Count == 0;
        List<Compartment> fields = portions.Fields && !emptyFields ? Blocks(painter, body, methodsByLine: false) : [];
        var fieldsWidth = fields.Count == 0 ? 0 : fields.Max(c => c.Width);
        var fieldsHeight = fields.Sum(c => c.Height);
        if (emptyFields)
        {
            (fieldsWidth, fieldsHeight) = (EmptyFieldsWidth, EmptyFieldsHeight);
        }
        var width = Math.Max(fieldsWidth, titleWidth + (2 * ObjectMarginX));
        var height = Math.Max(minHeight, titleHeight + fieldsHeight);
        return new ClassImage(width, height, (x, y) =>
        {
            var items = new List<SceneItem>
            {
                painter.Path(SceneShapes.Rect(x, y, width, height, painter.Style.RoundCorner / 2), "class", painter.Fill, painter.Stroke(painter.Style.LineWidth, painter.Style.Dash)),
            };
            items.AddRange(DrawObjectTitle(painter, name, stereotype, x, y, width));
            var top = y + titleHeight;
            if (emptyFields)
            {
                items.Add(painter.Path(SceneShapes.Line(x + 1, top, x + width - 1, top), "class-separator", null, painter.Stroke(painter.Style.LineWidth, painter.Style.Dash)));
            }

            foreach (var compartment in fields)
            {
                items.AddRange(DrawCompartment(painter, compartment, x, top, width));
                top += compartment.Height;
            }

            return items;
        }, rowOf: member => MemberRowOf(member, painter.Entity.Body, fields, titleHeight), rowsOfLinks: members => RowsOfLinks(members, fields, titleHeight, width));
    }

    /// <summary>
    ///     Builds the image of a map: its centered stereotypes and name, then one row per entry with the key centered
    ///     in the first column and the value in the second, ruled by lines one pixel wide. An entry that only a link leaves
    ///     has its key in the middle of the row.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <param name="minHeight">The least height; the last row takes what is left of it.</param>
    /// <returns>The image.</returns>
    private static ClassImage MapImage(Painter painter, ClassPortions portions, double minHeight)
    {
        var (name, stereotype, titleWidth, titleHeight) = MeasureObjectTitle(painter, portions);
        var rows = painter.Entity.Entries
            .Select(e =>
            {
                var key = ClassMember.VisibilityOf(e.Key) == MemberVisibility.None ? e.Key : e.Key[1..];
                return (Key: painter.Layout(key, painter.MemberStyle), Value: e.Value is null ? null : painter.Layout(e.Value, painter.MemberStyle));
            })
            .ToList();
        var columnA = rows.Count == 0 ? 0 : rows.Max(r => r.Key.Width) + (2 * MapCellMarginX);
        var columnB = rows.Count == 0 ? 0 : rows.Max(r => r.Value is null ? MapLinkWidth : r.Value.Width + (2 * MapCellMarginX));
        var rowHeights = rows.Select(r => Math.Max(r.Key.Height, r.Value?.Height ?? 0) + (2 * MapCellMarginY)).ToList();
        var width = Math.Max(columnA + columnB, titleWidth + (2 * ObjectMarginX));
        if (rowHeights.Count > 0)
        {
            rowHeights[^1] += Math.Max(0, minHeight - titleHeight - rowHeights.Sum());
        }

        var height = Math.Max(minHeight, titleHeight + rowHeights.Sum());
        return new ClassImage(width, height, (x, y) =>
        {
            var items = new List<SceneItem>
            {
                painter.Path(SceneShapes.Rect(x, y, width, height, painter.Style.RoundCorner / 2), "class", painter.Fill, painter.Stroke(painter.Style.LineWidth)),
            };
            items.AddRange(DrawHeader(painter, x, y, width, titleHeight));
            items.AddRange(DrawObjectTitle(painter, name, stereotype, x, y, width));
            var top = y + titleHeight;
            for (var i = 0; i < rows.Count; i++)
            {
                var (key, value) = rows[i];
                var rowHeight = rowHeights[i];
                items.Add(painter.Path(SceneShapes.Line(x, top, x + width, top), "map-separator", null, painter.Stroke(1)));
                var keyBlock = key.Width + (2 * MapCellMarginX);
                items.AddRange(painter.DrawText(key, x + (((value is null ? width : columnA) - keyBlock) / 2) + MapCellMarginX, top + MapCellMarginY, TextAlign.Left, "map-key"));
                if (value is not null)
                {
                    items.AddRange(painter.DrawText(value, x + columnA + MapCellMarginX, top + MapCellMarginY, TextAlign.Left, "map-value"));
                    items.Add(painter.Path(SceneShapes.Line(x + columnA, top, x + columnA, top + rowHeight), "map-separator", null, painter.Stroke(1)));
                }

                top += rowHeight;
            }

            return items;
        }, rowOf: RowOf, rowsOfLinks: RowsOfLinks);

        SceneRect? RowOf(string key) => painter.Entity.Entries.FindIndex(e => e.Key == key) is var row and >= 0 ? BoxOf(row, rowHeights.Take(row).Sum()) : null;

        SceneRect BoxOf(int row, double top) => new(0, titleHeight + top, width, rowHeights[row]);

        Dictionary<string, SceneRect> RowsOfLinks(IReadOnlyCollection<string> keys)
        {
            var found = new Dictionary<string, SceneRect>(StringComparer.Ordinal);
            var names = keys.ToHashSet(StringComparer.Ordinal);
            var top = 0.0;
            for (var i = 0; i < rows.Count; i++)
            {
                // (a link may name the key with its visibility character or without it)
                var key = painter.Entity.Entries[i].Key;
                foreach (var name in new[] { key, ClassMember.VisibilityOf(key) == MemberVisibility.None ? key : key[1..] }.Where(names.Contains))
                {
                    found.TryAdd(name, BoxOf(i, top));
                }

                top += rowHeights[i];
            }

            return found;
        }
    }

    /// <summary>
    ///     Builds the image of a JSON box: its centered stereotypes and name, then the table of its value.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <param name="minHeight">The least height.</param>
    /// <returns>The image.</returns>
    private static ClassImage JsonImage(Painter painter, ClassPortions portions, double minHeight)
    {
        var (name, stereotype, titleWidth, titleHeight) = MeasureObjectTitle(painter, portions);
        var table = new JsonTable(painter.Entity.Json!, painter.Id, painter.Style, titleWidth + (2 * ObjectMarginX), painter.Text);
        var height = Math.Max(minHeight, titleHeight + (table.Height > 0 ? table.Height : EmptyJsonHeight));
        return new ClassImage(table.Width, height, (x, y) =>
        [
            painter.Path(SceneShapes.Rect(x, y, table.Width, height, painter.Style.RoundCorner / 2), "class", painter.Fill, painter.Stroke(painter.Style.LineWidth, painter.Style.Dash)),
            .. DrawHeader(painter, x, y, table.Width, titleHeight),
            .. DrawObjectTitle(painter, name, stereotype, x, y, table.Width),
            .. table.Draw(x, y + titleHeight),
        ], rowOf: key => table.RowOf(key) is { } row ? row with { Y = row.Y + titleHeight } : null);
    }

    /// <summary>
    ///     Measures the title of an object, a map, or a JSON box: its name with a padding of 2, and its stereotypes above it.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="portions">What is shown of the entity.</param>
    /// <returns>The name, the stereotypes (or null), and the size of the title.</returns>
    private static (TextBlock Name, TextBlock? Stereotype, double Width, double Height) MeasureObjectTitle(Painter painter, ClassPortions portions)
    {
        var name = painter.Layout(painter.Entity.Display, painter.NameStyle);
        var labels = LabelsOf(painter.Entity, portions);
        var stereotype = labels.Count > 0
            ? painter.Layout(string.Join("\n", labels.Select(s => "\u00AB" + s.Trim() + "\u00BB")), painter.StereotypeStyle)
            : null;
        var width = Math.Max(name.Width + (2 * ObjectPadding), stereotype?.Width ?? 0);
        var height = name.Height + (2 * ObjectPadding) + (stereotype?.Height ?? 0);
        return (name, stereotype, width, height);
    }

    /// <summary>
    ///     Draws the background of the title of a map or a JSON box that has a color of its own.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="x">The left of the box.</param>
    /// <param name="y">The top of the box.</param>
    /// <param name="width">The width of the box.</param>
    /// <param name="height">The height of the title.</param>
    /// <returns>The background, or nothing.</returns>
    private static IEnumerable<SceneItem> DrawHeader(Painter painter, double x, double y, double width, double height) =>
        painter.Entity.Colors?.Header is { } color && color != painter.Fill
            ? [painter.Path(StateRenderer.RoundedTop(x, y, width, height, painter.Style.RoundCorner / 2), "class-header", color, painter.Stroke(painter.Style.LineWidth, painter.Style.Dash))]
            : [];

    /// <summary>
    ///     Draws the title of an object or a map, centered.
    /// </summary>
    /// <param name="painter">The painter of the entity.</param>
    /// <param name="name">The name.</param>
    /// <param name="stereotype">The stereotypes, or null.</param>
    /// <param name="x">The left of the box.</param>
    /// <param name="y">The top of the box.</param>
    /// <param name="width">The width of the box.</param>
    /// <returns>The items.</returns>
    private static IEnumerable<SceneItem> DrawObjectTitle(Painter painter, TextBlock name, TextBlock? stereotype, double x, double y, double width)
    {
        var top = y;
        if (stereotype is not null)
        {
            foreach (var item in painter.DrawText(stereotype, x + ((width - stereotype.Width) / 2), top, TextAlign.Center, "class-stereotype"))
            {
                yield return item;
            }

            top += stereotype.Height;
        }

        var nameBlock = name.Width + (2 * ObjectPadding);
        foreach (var item in painter.DrawText(name, x + ((width - nameBlock) / 2) + ObjectPadding, top + ObjectPadding, TextAlign.Center, "class-name"))
        {
            yield return item;
        }
    }
}

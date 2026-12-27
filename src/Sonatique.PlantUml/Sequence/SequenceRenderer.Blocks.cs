// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The group frames with their header tabs and sections, the references, and the dividers.
/// </content>
internal static partial class SequenceRenderer
{
    /// <summary>
    ///     Draws a group frame: its header tab with the keyword (or the title of a partition), its condition, its outline,
    ///     and its sections.
    /// </summary>
    /// <param name="group">The placed group.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawGroup(PlacedGroup group, SkinTheme theme, List<SceneItem> items)
    {
        var header = theme[SkinElement.GroupHeader];
        var frame = theme[group.Start.IsPartition ? SkinElement.SequencePartition : SkinElement.Group];
        var (x, y, w, h) = (group.X, group.Y, group.Width, group.Height);
        var (tabW, tabH) = (group.TabWidth, group.TabHeight);
        var (left, width) = group.Outline ?? (x, w);
        if (!group.Start.IsPartition)
        {
            items.Add(new ScenePath(SceneShapes.Polygon((x, y), (x + tabW, y), (x + tabW, y + tabH - 10), (x + tabW - 10, y + tabH), (x, y + tabH)))
            {
                Role = "group-header",
                Fill = group.Start.HeaderFill ?? header.Fill,
                Stroke = StrokeOf(header),
            });
        }

        items.Add(new ScenePath(SceneShapes.Rect(left, y, width, h)) { Role = "group", Stroke = StrokeOf(frame) });
        var rule = new SceneStroke(frame.Line ?? default, 1);
        items.AddRange(group.Start.IsPartition
            ? group.Keyword.Draw(left + ((width - group.Keyword.Width) / 2), y + 4, TextAlign.Left, "group-text", line: rule)
            : group.Keyword.Draw(x + 15, y + 1, TextAlign.Left, "group-text", tabW, rule, 15));
        if (group.Label is { } label)
        {
            items.AddRange(label.Draw(x + tabW + 15, y + 2, TextAlign.Left, "group-text", line: rule));
        }

        // (as in PlantUML, the sections of a partition look like those of a group)
        rule = rule with { Color = theme[SkinElement.Group].Line ?? default };
        var dashed = rule with { Dash = [2, 2] };
        foreach (var section in group.Sections)
        {
            items.Add(new ScenePath(SceneShapes.Line(x, section.Y, x + w, section.Y)) { Role = "group-else", Stroke = dashed });
            if (section.Label is { } condition)
            {
                items.AddRange(condition.Draw(x + 5, section.Y + 2, TextAlign.Left, "group-text", condition.Width + 10, rule, 5));
            }
        }
    }

    /// <summary>
    ///     Draws a reference: its frame, its tab, and its text in the middle.
    /// </summary>
    /// <param name="reference">The placed reference.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawReference(PlacedReference reference, SkinTheme theme, List<SceneItem> items)
    {
        var header = theme[SkinElement.ReferenceHeader];
        var frame = theme[SkinElement.Reference];
        var (x, y, tabW, tabH) = (reference.X, reference.Y, reference.TabWidth, reference.TabHeight);
        var tabFill = reference.Reference.Colors?.Back ?? header.Fill;
        items.Add(new ScenePath(SceneShapes.Rect(x, y, reference.Width, reference.Height)) { Role = "reference", Fill = frame.Fill, Stroke = StrokeOf(frame) });
        items.Add(new ScenePath(SceneShapes.Polygon((x, y), (x + tabW, y), (x + tabW, y + tabH - 10), (x + tabW - 10, y + tabH), (x, y + tabH)))
        {
            Role = "reference-header",
            Fill = tabFill,
            Stroke = StrokeOf(header),
        });
        var rule = new SceneStroke(frame.Line ?? SkinTheme.Black, 1);
        items.AddRange(reference.Header.Draw(x + 13, y + 2, TextAlign.Left, "reference-text", line: rule));
        items.AddRange(reference.Text.Draw(x + ((reference.Width - reference.Text.Width) / 2), y + tabH + 4, TextAlign.Center, "reference-text", reference.Text.Width + 8, rule, 4, tabFill));
    }

    /// <summary>
    ///     Draws a divider: a double line across the diagram with the text in a box over its middle.
    /// </summary>
    /// <param name="divider">The placed divider.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawDivider(PlacedDivider divider, SkinTheme theme, List<SceneItem> items)
    {
        var style = theme[SkinElement.Separator];
        var middle = divider.Top + (divider.Height / 2);
        var (x1, x2) = (divider.X1, divider.X2);
        var back = style.Fill ?? SkinTheme.White;
        var line = style.Line ?? default;
        items.Add(new ScenePath(SceneShapes.Rect(x1, middle - 1, x2 - x1, 3)) { Role = "divider", Fill = back, Stroke = new SceneStroke(back, 1) });
        var thin = new SceneStroke(line, style.LineWidth / 2);
        items.Add(new ScenePath([.. SceneShapes.Line(x1, middle - 1, x2, middle - 1), .. SceneShapes.Line(x1, middle + 2, x2, middle + 2)])
        {
            Role = "divider",
            Stroke = thin,
        });
        if (divider.Text is not { } text)
        {
            return;
        }

        var rectX = x1 + ((x2 - x1 - divider.RectWidth) / 2);
        var rectY = divider.Top + ((divider.Height - divider.RectHeight) / 2);
        items.Add(new ScenePath(SceneShapes.Rect(rectX, rectY, divider.RectWidth, divider.RectHeight))
        {
            Role = "divider",
            Fill = back,
            Stroke = new SceneStroke(line, style.LineWidth),
        });
        items.AddRange(text.Draw(rectX + 6, rectY + style.Padding, TextAlign.Left, "divider-text", text.Width + 8, new SceneStroke(line, style.LineWidth), 4, back));
    }
}

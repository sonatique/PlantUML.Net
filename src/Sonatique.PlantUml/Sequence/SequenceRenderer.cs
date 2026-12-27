// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     Draws the geometry of a sequence diagram as a scene, with PlantUML's shapes and the theme's colors.
/// </summary>
/// <remarks>
///     <para>
///         The paint order follows PlantUML: boxes, group fills, life lines, activation boxes, heads, tails, and then
///         the events in order (heads of created participants, messages with their heads and texts, notes, group frames
///         with their header tabs and sections, dividers, page breaks, delay texts, and destroy crosses). Every item carries a role (<c>participant-head</c>,
///         <c>participant-tail</c>, <c>lifeline</c>, <c>activation</c>, <c>message</c>, <c>message-head</c>,
///         <c>message-text</c>, <c>note</c>, <c>note-text</c>, <c>group</c>, <c>group-header</c>, <c>group-text</c>,
///         <c>divider</c>, <c>divider-text</c>, <c>page-break</c>, <c>delay-text</c>, <c>destroy</c>, <c>box</c>, <c>box-text</c>, and
///         <c>class-spot</c> and <c>class-spot-text</c> for the circle of a stereotype) and, for participants, the
///         participant's code as its id.
///     </para>
///     <para>
///         The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class SequenceRenderer
{
    /// <summary>The color of the cross of a destroyed life line in PlantUML's default skin.</summary>
    private static readonly Rgba32 DestroyColor = new(0xA8, 0x00, 0x36, 255);

    /// <summary>
    ///     Draws a sequence diagram.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="geometry">The geometry.</param>
    /// <returns>The scene of the body of each page (without page texts), with its view box at the origin. A page is drawn when it is read.</returns>
    public static IEnumerable<Scene> Render(SequenceModel model, SequenceGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(geometry);
        var theme = model.Theme;
        var behind = new List<SceneItem>();
        DrawGroupFills(geometry, theme[SkinElement.GroupBody].Fill, behind);
        DrawLifelines(geometry, theme, behind);
        DrawActivations(geometry, theme, behind);
        var heads = new List<SceneItem>();
        foreach (var participant in geometry.Participants.Where(p => !double.IsNaN(p.HeadBottom)))
        {
            DrawParticipant(participant, participant.HeadBottom - participant.PrefHeight, true, heads);
        }

        var tails = new List<SceneItem>();
        foreach (var participant in geometry.Participants.Where(p => !double.IsNaN(p.TailTop)))
        {
            DrawParticipant(participant, participant.TailTop, false, tails);
        }

        // (the frame around rows side by side can cross a note in it, which PlantUML draws over the frame)
        var framesFirst = model.Events.Any(e => e.WithPrevious);
        var rows = new List<SceneItem>();
        foreach (var item in geometry.Items.OrderBy(i => framesFirst && i is PlacedGroup ? 0 : 1))
        {
            if (item is PlacedHead head)
            {
                var created = geometry.Participants[head.Participant];
                DrawParticipant(created with { PosB = created.PosB + head.Shift, PosC = created.PosC + head.Shift }, head.Top, true, rows);
            }

            DrawItem(item, theme, rows);
        }

        // As in PlantUML, a page shows one pixel more. What stands above the first page or below the last one is on it.
        var pages = geometry.Pages;
        var parts = pages.Select((page, i) => (i == 0 ? double.NegativeInfinity : page.Top, i == pages.Count - 1 ? double.PositiveInfinity : page.Bottom + 1)).ToList();
        var (cutBehind, cutRows) = (ScenePages.Cut(behind, parts), ScenePages.Cut(rows, parts));
        var (start, end) = (pages[0].Top, pages[^1].Bottom);

        // (one by one, because the caller stops when there is no room for more)
        return pages.Select((page, i) =>
        {
            // The rows of the page start below its heads, and its tails follow them
            var (up, less) = (start - page.Top, page.Bottom - page.Top - (end - start));
            var items = new List<SceneItem>();
            DrawBoxes(geometry, theme, less, items);
            items.AddRange(cutBehind[i].Select(item => ScenePage.Translate(item, 0, up)));
            items.AddRange(heads);
            items.AddRange(tails.Select(item => ScenePage.Translate(item, 0, less)));
            items.AddRange(cutRows[i].Select(item => ScenePage.Translate(item, 0, up)));
            var moved = items.Select(item => ScenePage.Translate(item, geometry.OffsetX, 0)).ToList();
            var width = geometry.Width - (geometry.Overhang - page.Overhang);
            return new Scene(new SceneRect(0, 0, width, geometry.Height + less), moved)
            {
                Background = theme.Background,
                Overhang = page.Overhang,
                CutAt = parts[i].Item2 + up,
            };
        });
    }

    /// <summary>
    ///     Draws one placed event.
    /// </summary>
    /// <param name="item">The event.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawItem(PlacedItem item, SkinTheme theme, List<SceneItem> items)
    {
        switch (item)
        {
            case PlacedMessage message:
                DrawMessage(message, theme, items);
                break;
            case PlacedSelf self:
                DrawSelf(self, theme, items);
                break;
            case PlacedNote note:
                DrawNote(note, theme, items);
                break;
            case PlacedGroup group:
                DrawGroup(group, theme, items);
                break;
            case PlacedReference reference:
                DrawReference(reference, theme, items);
                break;
            case PlacedDivider divider:
                DrawDivider(divider, theme, items);
                break;
            case PlacedPageBreak page:
                items.Add(new ScenePath(SceneShapes.Line(page.X1, page.Top + 10, page.X2, page.Top + 10))
                {
                    Role = "page-break",
                    Stroke = new SceneStroke(SkinTheme.LineColor, 0.5) { Dash = [2, 2] },
                });
                break;
            case PlacedDelay delay:
                items.AddRange(delay.Text.Draw(delay.X, delay.Top, TextAlign.Center, "delay-text", line: TextRule.Hidden));
                break;
            case PlacedDestroy destroy:
                DrawDestroy(destroy, items);
                break;
            case PlacedMeasure measure:
                DrawMeasure(measure, theme, items);
                break;
        }
    }

    /// <summary>
    ///     Creates a stroke from a style, or null when the style has no line.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <returns>The stroke.</returns>
    private static SceneStroke? StrokeOf(ElementStyle style) => style.Stroke;

    /// <summary>
    ///     Draws the boxes around participants.
    /// </summary>
    /// <param name="geometry">The geometry.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="less">How much higher the page is than all rows (below zero for one of several pages).</param>
    /// <param name="items">The scene items.</param>
    private static void DrawBoxes(SequenceGeometry geometry, SkinTheme theme, double less, List<SceneItem> items)
    {
        var style = theme[SkinElement.Box];
        foreach (var box in geometry.Boxes)
        {
            items.Add(new ScenePath(SceneShapes.Rect(box.X, box.Y, box.Width, box.Height + less))
            {
                Role = "box",
                Fill = box.Box.Fill ?? style.Fill,
                Stroke = StrokeOf(style),
            });
            if (box.Title is { } title)
            {
                items.AddRange(title.Draw(box.X + ((box.Width - title.Width) / 2), box.Y, TextAlign.Left, "box-text", title.Width + 6, StrokeOf(style), 3, box.Box.Fill ?? style.Fill));
            }
        }
    }

    /// <summary>
    ///     Draws the fills of the group frames and their sections that have one, under everything else and the outer ones
    ///     first.
    /// </summary>
    /// <param name="geometry">The geometry.</param>
    /// <param name="body">The fill of the frames and sections without a color of their own, or null for none.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawGroupFills(SequenceGeometry geometry, Rgba32? body, List<SceneItem> items)
    {
        foreach (var group in geometry.Items.OfType<PlacedGroup>().OrderBy(g => g.Y))
        {
            // (as in PlantUML, a section has no fill of its own in a partition)
            var (x, width) = group.Outline ?? (group.X, group.Width);
            var frame = group.Start.Fill ?? body;
            var (top, fill) = (group.Y, frame);
            var changes = new SortedDictionary<double, Rgba32?>();
            foreach (var section in group.Start.IsPartition ? [] : group.Sections)
            {
                var next = section.Fill ?? body ?? frame;
                if (next != fill)
                {
                    changes[section.Y] = fill = next;
                }
            }

            // (as in PlantUML, a section that starts below its frame, beside a higher row, has no fill)
            changes[group.Y + group.Height] = fill = frame;
            foreach (var (y, next) in changes)
            {
                if (fill is not null)
                {
                    items.Add(new ScenePath(SceneShapes.Rect(x, top, width, y - top)) { Role = "group-fill", Fill = fill });
                }

                (top, fill) = (y, next);
            }
        }
    }

    /// <summary>
    ///     Draws the life lines: dashed, and dotted in delays.
    /// </summary>
    /// <param name="geometry">The geometry.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawLifelines(SequenceGeometry geometry, SkinTheme theme, List<SceneItem> items)
    {
        var line = theme[SkinElement.LifeLine];
        var delay = theme[SkinElement.Delay];
        foreach (var part in geometry.Lifelines.Where(l => l.Y2 > l.Y1))
        {
            var stroke = part.Delay
                ? new SceneStroke(line.Line ?? SkinTheme.LineColor, delay.LineWidth) { Dash = delay.Dash }
                : StrokeOf(line);
            items.Add(new ScenePath(SceneShapes.Line(part.X, part.Y1, part.X, part.Y2)) { Role = "lifeline", Id = part.Participant, Stroke = stroke });
        }
    }

    /// <summary>
    ///     Draws the activation boxes. A box that a delay cuts has no line there: its fill has an outline in its own color,
    ///     and the lines are drawn over it.
    /// </summary>
    /// <param name="geometry">The geometry.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawActivations(SequenceGeometry geometry, SkinTheme theme, List<SceneItem> items)
    {
        var style = theme[SkinElement.ActivationBox];
        foreach (var box in geometry.Activations)
        {
            var fill = box.Fill ?? style.Fill;
            var stroke = StrokeOf(style);
            var cut = box.OpenTop || box.OpenBottom;
            items.Add(new ScenePath(SceneShapes.Rect(box.X, box.Y1, 10, box.Y2 - box.Y1))
            {
                Role = "activation",
                Id = box.Participant,
                Fill = fill,
                Stroke = !cut ? stroke : fill is { } color ? new SceneStroke(color, 1) : null,
            });
            if (cut && stroke is not null)
            {
                var (right, segments) = (box.X + 10, new List<SceneSegment>());
                segments.AddRange(SceneShapes.Line(box.X, box.Y1, box.X, box.Y2));
                segments.AddRange(SceneShapes.Line(right, box.Y1, right, box.Y2));
                if (!box.OpenTop)
                {
                    segments.AddRange(SceneShapes.Line(box.X, box.Y1, right, box.Y1));
                }

                if (!box.OpenBottom)
                {
                    segments.AddRange(SceneShapes.Line(box.X, box.Y2, right, box.Y2));
                }

                items.Add(new ScenePath(segments) { Role = "activation", Id = box.Participant, Stroke = stroke });
            }
        }
    }

    /// <summary>
    ///     Draws the cross of a destroyed life line.
    /// </summary>
    /// <param name="destroy">The cross.</param>
    /// <param name="items">The scene items.</param>
    private static void DrawDestroy(PlacedDestroy destroy, List<SceneItem> items)
    {
        var stroke = new SceneStroke(DestroyColor, 2);
        var (x, y) = (destroy.X, destroy.Y);
        items.Add(new ScenePath([.. SceneShapes.Line(x - 9, y - 9, x + 9, y + 9), .. SceneShapes.Line(x - 9, y + 9, x + 9, y - 9)])
        {
            Role = "destroy",
            Stroke = stroke,
        });
    }
}

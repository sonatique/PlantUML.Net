// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The renderer of the shared engine: draws a placed diagram as a scene, with PlantUML's link lines, decorations,
///     and labels, its cluster outlines and titles (<c>SvekRenderer.Clusters.cs</c>), and its notes with their pointers
///     (<c>SvekRenderer.Notes.cs</c>), and calls the painters of the entity images.
/// </summary>
/// <remarks>
///     <para>
///         The drawing has PlantUML's margins around the placement (6 on the left, 12 at the top, 15 on the right, 16
///         at the bottom, measured from the pictures the jar draws). The items are painted in PlantUML's order:
///         clusters (parents first) with their region separators, entities, notes, then links with their decorations
///         and labels. Every item carries the role that names what it draws (<c>cluster</c>, <c>cluster-title</c>,
///         <c>cluster-separator</c>, <c>note</c>, <c>note-text</c>, <c>link</c>, <c>link-head</c>, <c>link-tail</c>,
///         <c>link-middle</c>, <c>link-label</c>, <c>link-label-arrow</c>, <c>link-tail-label</c>,
///         <c>link-head-label</c>, <c>link-tail-role</c>, <c>link-head-role</c>, <c>link-qualifier</c>,
///         <c>link-qualifier-text</c>) and the id of its element; the entity images give their own roles.
///     </para>
///     <para>
///         A link is drawn as the curve of its route (<see cref="SvekGeometry.Spline"/>), shortened by the contact
///         length of its decorations, solid, dashed (7, 7), dotted (1, 3), or bold (2 wide), in its color or the
///         theme's arrow color; a hidden link, a link drawn as a note pointer, and a link without a route are not drawn.
///         The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static partial class SvekRenderer
{
    /// <summary>The margin left of the placement.</summary>
    public const double MarginLeft = 6;

    /// <summary>The margin above the placement.</summary>
    public const double MarginTop = 12;

    /// <summary>The margin right of the placement.</summary>
    public const double MarginRight = 15;

    /// <summary>The margin below the placement.</summary>
    public const double MarginBottom = 16;

    /// <summary>
    ///     Lays a diagram out and draws it. PlantUML draws a small empty square when nothing is left in it.
    /// </summary>
    /// <param name="diagram">The diagram.</param>
    /// <param name="context">The context of the call.</param>
    /// <param name="page">The texts that will stand around it.</param>
    /// <returns>The scene.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when the layout needs more work than the limit allows or fails.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the call is canceled.</exception>
    public static Scene Render(SvekDiagram diagram, DiagramRenderContext context, PageTexts page)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        if (diagram.Entities.Count + diagram.Clusters.Count + diagram.Notes.Count > 0)
        {
            return Render(diagram, SvekLayout.Run(diagram, context));
        }

        var side = page == PageTexts.None ? 10 : 6;
        return new Scene(new SceneRect(0, 0, side, side), []);
    }

    /// <summary>
    ///     Draws a placed diagram.
    /// </summary>
    /// <param name="diagram">The diagram.</param>
    /// <param name="placement">Its placement.</param>
    /// <returns>The scene, whose view box is the placement with the margins, over the theme's background.</returns>
    public static Scene Render(SvekDiagram diagram, SvekPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(diagram);
        ArgumentNullException.ThrowIfNull(placement);
        var (dx, dy) = (MarginLeft, MarginTop);
        var items = new List<SceneItem>();

        // Clusters first, parents before children (the order of the diagram)
        foreach (var cluster in placement.Clusters.Where(c => !c.Cluster.IsHidden))
        {
            var box = Shift(cluster.Box, dx, dy);
            if (cluster.Cluster.Image is { } image)
            {
                items.AddRange(image.Draw(box));
            }

            items.AddRange(cluster.Separators.Select(s => new ScenePath(SceneShapes.Line(s.From.X + dx, s.From.Y + dy, s.To.X + dx, s.To.Y + dy))
            {
                Role = "cluster-separator",
                Id = cluster.Cluster.Id,
                Stroke = new SceneStroke(SkinTheme.LineColor, 1.5) { Dash = [8, 10] },
            }));
        }

        foreach (var entity in placement.Entities.Where(e => !e.Entity.IsHidden))
        {
            if (entity.Name is { } name)
            {
                items.AddRange(entity.Entity.Name!.Draw(name.X + dx, name.Y + dy, TextAlign.Center, "border-name").Select(i => i with { Id = entity.Entity.Id }));
            }

            items.AddRange(entity.Entity.Image.Draw(entity.Box.X + dx, entity.Box.Y + dy));
        }

        foreach (var note in placement.Notes.Where(n => !n.Note.IsHidden && !n.Note.IsBlank))
        {
            items.AddRange(DrawNote(note, diagram.Theme, dx, dy));
        }

        foreach (var link in placement.Links.Where(l => !l.Link.IsHidden))
        {
            items.AddRange(DrawLink(link, diagram.Theme, dx, dy));
        }

        // (always black, as in PlantUML)
        foreach (var (text, from, to, box) in placement.Constraints)
        {
            items.Add(new ScenePath(SceneShapes.Line(from.X + dx, from.Y + dy, to.X + dx, to.Y + dy)) { Role = "link-constraint", Stroke = new SceneStroke(SkinTheme.Black, 1) { Dash = [3, 3] } });
            items.AddRange(text.Draw(box.X + dx, box.Y + dy, TextAlign.Center, "link-constraint-text"));
        }

        var view = new SceneRect(0, 0, placement.Width + MarginLeft + MarginRight, placement.Height + MarginTop + MarginBottom);
        return new Scene(view, items) { Background = diagram.Theme.Background };
    }

    /// <summary>
    ///     Draws one placed link: its line, its decorations, and its labels.
    /// </summary>
    /// <param name="link">The placed link.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="dx">The horizontal offset of the drawing.</param>
    /// <param name="dy">The vertical offset of the drawing.</param>
    /// <returns>The items; none for a link that is not drawn.</returns>
    public static IReadOnlyList<SceneItem> DrawLink(PlacedLink link, SkinTheme theme, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(link);
        ArgumentNullException.ThrowIfNull(theme);
        var model = link.Link;
        if (!link.Drawn || link.Route.Count < 2)
        {
            return [];
        }

        // The stroke of the line: the link's color and width, or the theme's
        var style = theme[SkinElement.SvekArrow];
        var color = model.Color ?? style.Line ?? SkinTheme.LineColor;
        var width = model.Style == LinkStyle.Bold ? 2 : model.Thickness ?? theme.ArrowThickness;
        IReadOnlyList<double>? dash = model.Style switch
        {
            LinkStyle.Dashed => [7, 7],
            LinkStyle.Dotted => [1, 3],
            _ => null,
        };

        // The decorations at both ends, and the line that stops where they begin
        var route = link.Route.Select(p => new SvekPoint(p.X + dx, p.Y + dy)).ToList();
        var tail = SvekGeometry.Extremity(model.TailDecor, route[0], SvekGeometry.ArrivalAngle(route, atEnd: false));
        var head = SvekGeometry.Extremity(model.HeadDecor, route[^1], SvekGeometry.ArrivalAngle(route, atEnd: true));
        var line = SvekGeometry.Shorten(route, tail?.ContactLength ?? 0, head?.ContactLength ?? 0);
        var items = new List<SceneItem>
        {
            new ScenePath(SvekGeometry.Line(line, link.LineType))
            {
                Role = "link",
                Id = model.Id,
                Stroke = width > 0 ? new SceneStroke(color, width) { Dash = dash } : null,
            },
        };

        var background = theme.Background ?? SkinTheme.White;
        foreach (var (parts, role) in new[] { (tail?.Parts, "link-tail"), (head?.Parts, "link-head"), (SvekGeometry.MiddleSign(model.Middle, line, link.LineType), "link-middle") })
        {
            items.AddRange((parts ?? []).Select(part => new ScenePath(part.Segments)
            {
                Role = role,
                Id = model.Id,
                Fill = part.Fill switch
                {
                    ExtremityFill.Line => color,
                    ExtremityFill.Background => background,
                    _ => null,
                },
                Stroke = part.StrokeWidth == 0 ? null : new SceneStroke(color, part.StrokeWidth ?? 1),
            }));
        }

        // Each further color is one more line, 2 right of and 2 below the last one, without decorations,
        // above the decorations of the first
        items.AddRange(model.Colors.Select((further, i) => new ScenePath(SvekGeometry.Line(line.Select(p => new SvekPoint(p.X + (2 * (i + 1)), p.Y + (2 * (i + 1)))).ToList(), link.LineType))
        {
            Role = "link",
            Id = model.Id,
            Stroke = width > 0 ? new SceneStroke(further, width) { Dash = dash } : null,
        }));

        // The labels: the middle one with its triangle, then the end labels and the roles
        if (link.Label is { } label)
        {
            items.AddRange(DrawLabel(label, model, style with { FontColor = model.TextColor ?? style.FontColor }, color, "link-label", dx, dy));
        }

        foreach (var (end, role) in new[] { (link.TailLabel, "link-tail-label"), (link.HeadLabel, "link-head-label"), (link.TailRole, "link-tail-role"), (link.HeadRole, "link-head-role") })
        {
            items.AddRange(end is null ? [] : DrawLabel(end, model, style, color, role, dx, dy));
        }

        items.AddRange(new[] { link.TailQualifier, link.HeadQualifier }.OfType<PlacedLabel>().SelectMany(q => DrawQualifier(q, model, theme, dx, dy)));
        return items;
    }

    /// <summary>
    ///     Draws the box of a qualifier in the look of a class, with an outline of 0.5 (PlantUML's <c>Kal</c>).
    /// </summary>
    /// <param name="qualifier">The qualifier.</param>
    /// <param name="link">The link.</param>
    /// <param name="theme">The look.</param>
    /// <param name="dx">The horizontal offset of the drawing.</param>
    /// <param name="dy">The vertical offset of the drawing.</param>
    /// <returns>The items.</returns>
    private static IEnumerable<SceneItem> DrawQualifier(PlacedLabel qualifier, SvekLink link, SkinTheme theme, double dx, double dy)
    {
        var box = Shift(qualifier.Box, dx, dy);
        var style = theme[SkinElement.Class];
        var stroke = new SceneStroke(style.Line ?? SkinTheme.LineColor, 0.5);
        yield return new ScenePath(SceneShapes.Rect(box.X, box.Y, box.Width, box.Height, 0)) { Role = "link-qualifier", Id = link.Id, Fill = style.Fill, Stroke = stroke };
        foreach (var item in qualifier.Text.Draw(box.X + SvekLayout.QualifierMarginX, box.Y + SvekLayout.QualifierMarginY, TextAlign.Left, "link-qualifier-text", line: stroke))
        {
            yield return item with { Id = link.Id };
        }
    }

    /// <summary>
    ///     Draws a placed label: its text inside its margin, after the triangle of its direction mark (PlantUML's
    ///     <c>TextBlockArrow2</c>: a filled triangle of 80 % of the font size in a square of the font size, centered on
    ///     the text, pointing along the link) and its hollow icon.
    /// </summary>
    /// <param name="label">The label.</param>
    /// <param name="link">The link.</param>
    /// <param name="style">The style of the link labels.</param>
    /// <param name="color">The color of the link, which the rules in the label have.</param>
    /// <param name="role">The role of the text.</param>
    /// <param name="dx">The horizontal offset of the drawing.</param>
    /// <param name="dy">The vertical offset of the drawing.</param>
    /// <returns>The items.</returns>
    private static IEnumerable<SceneItem> DrawLabel(PlacedLabel label, SvekLink link, ElementStyle style, Rgba32 color, string role, double dx, double dy)
    {
        var box = Shift(label.Box, dx, dy);
        var arrowSize = label.ArrowAngle is null ? 0 : style.FontSize;
        var left = box.X + SvekLayout.LabelMargin + arrowSize;
        if (label.Icon is { } icon)
        {
            yield return ClassRenderer.Icon(icon.Visibility, filled: false, left, box.Y + ((box.Height - icon.Size + 1) / 2), icon.Size) with { Role = "link-label-icon", Id = link.Id };
            left += icon.Size + 2;
        }

        var top = box.Y + ((box.Height - label.Text.Height) / 2);
        foreach (var item in label.Text.Draw(left, top, TextAlign.Center, role, line: new SceneStroke(color, 1)))
        {
            yield return item with { Id = link.Id };
        }

        if (label.ArrowAngle is { } angle)
        {
            // PlantUML measures the angle from the y axis toward the x axis
            var half = (int)(style.FontSize * 0.8) / 2;
            var (cx, cy) = (box.X + SvekLayout.LabelMargin + half, box.Y + (box.Height / 2));
            var alpha = (Math.PI / 2) - angle;
            const double Beta = Math.PI * 4 / 5;
            (double X, double Y) Point(double a) => (cx + (half * Math.Sin(a)), cy + (half * Math.Cos(a)));
            yield return new ScenePath(SceneShapes.Polygon(Point(alpha), Point(alpha + Beta), Point(alpha - Beta)))
            {
                Role = "link-label-arrow",
                Id = link.Id,
                Fill = style.FontColor,
                Stroke = new SceneStroke(style.FontColor, 1),
            };
        }
    }

    /// <summary>
    ///     Moves a rectangle.
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <param name="dx">The horizontal offset.</param>
    /// <param name="dy">The vertical offset.</param>
    /// <returns>The moved rectangle.</returns>
    private static SceneRect Shift(SceneRect box, double dx, double dy) => box with { X = box.X + dx, Y = box.Y + dy };
}

// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     One page text of a diagram (a title, header, footer, caption, or legend): its display text, its alignment, and
///     its location.
/// </summary>
/// <param name="Text">The display text (creole markup and <c>\n</c> allowed).</param>
/// <param name="Align">The horizontal alignment on the page.</param>
/// <param name="Location">The location of the statement.</param>
internal sealed record PageText(string Text, TextAlign Align, PlantUmlLocation Location);

/// <summary>
///     The size that a <c>scale</c> statement asks for: a factor, or a width, a height or both in pixels.
/// </summary>
/// <param name="Factor">The factor, or null for a size.</param>
/// <param name="Width">The width in pixels, or null.</param>
/// <param name="Height">The height in pixels, or null.</param>
/// <param name="OnlySmaller">Whether the picture is made smaller only (<c>scale max ...</c>).</param>
internal sealed record SceneScale(double? Factor, double? Width, double? Height, bool OnlySmaller)
{
    /// <summary>The largest factor; PlantUML draws no picture larger than that either.</summary>
    private const double Largest = 4;

    /// <summary>Gets the location of the statement.</summary>
    public PlantUmlLocation Location { get; init; }

    /// <summary>
    ///     Gets the factor for a picture. As in PlantUML, a size of zero has no effect.
    /// </summary>
    /// <param name="width">The width of the picture.</param>
    /// <param name="height">The height of the picture.</param>
    /// <returns>The factor, above zero.</returns>
    public double For(double width, double height)
    {
        var factor = Factor ?? Math.Min((Width ?? double.PositiveInfinity) / width, (Height ?? double.PositiveInfinity) / height);
        return factor > 0 ? Math.Min(factor, OnlySmaller ? 1 : Largest) : 1;
    }
}

/// <summary>
///     The page texts of a diagram; each one is null when the diagram has none.
/// </summary>
internal sealed record PageTexts
{
    /// <summary>
    ///     Gets an instance without any page text.
    /// </summary>
    public static PageTexts None { get; } = new();

    /// <summary>Gets the title, drawn bold above the diagram.</summary>
    public PageText? Title { get; init; }

    /// <summary>Gets the header, drawn small at the top (right aligned by default).</summary>
    public PageText? Header { get; init; }

    /// <summary>Gets the footer, drawn small at the bottom (centered by default).</summary>
    public PageText? Footer { get; init; }

    /// <summary>Gets the caption, drawn below the diagram and its legend.</summary>
    public PageText? Caption { get; init; }

    /// <summary>Gets the legend, drawn in a rounded box below the diagram (centered by default).</summary>
    public PageText? Legend { get; init; }

    /// <summary>Gets whether the legend is above the diagram, below the title.</summary>
    public bool LegendOnTop { get; init; }

    /// <summary>Gets the text of the frame around the diagram, drawn in a tab at its top left.</summary>
    public PageText? MainFrame { get; init; }
}

/// <summary>
///     The spacing of the page that differs between diagram types: the margins around the drawing, which its body holds
///     already, and what the body of the type has more or less than PlantUML counts.
/// </summary>
/// <param name="Left">The margin at the left and at the top.</param>
/// <param name="Right">The margin at the right.</param>
/// <param name="Bottom">The space at the end of the body that the texts below it may overlap, and that follows them.</param>
internal sealed record PageMetrics(double Left, double Right, double Bottom)
{
    /// <summary>
    ///     Gets the spacing of a sequence diagram.
    /// </summary>
    public static PageMetrics Sequence { get; } = new(5, 6, 0);

    /// <summary>
    ///     Gets the spacing of an activity diagram.
    /// </summary>
    public static PageMetrics Activity { get; } = new(10, 11, 5) { FrameTrim = (30, 30) };

    /// <summary>
    ///     Gets the spacing of a diagram that PlantUML lays out with Graphviz (class, object, state, and description
    ///     diagrams), measured from the pictures the jar draws.
    /// </summary>
    public static PageMetrics Svek { get; } = new(0, 6, 0) { BodyExtra = 1, FrameTrim = (15, 16) };

    /// <summary>
    ///     Gets the pixels that the body of the type is too high; 0 by default.
    /// </summary>
    public double BodyExtra { get; init; }

    /// <summary>
    ///     Gets what the main frame counts less than the size of the body, or null (the default) when it counts the ends
    ///     of what is drawn.
    /// </summary>
    public (double Width, double Height)? FrameTrim { get; init; }
}

/// <summary>
///     Places the page texts of a diagram around its body: the header and the title above it, the legend, the caption
///     and the footer below it, as PlantUML's annotated diagram does.
/// </summary>
/// <remarks>
///     <para>
///         The body is the diagram scene without page texts, whose view box starts at the origin. The main frame is
///         drawn around it first. The page is as wide as the widest of the body and the page texts; the body and the
///         centered texts are centered in it. The spacing follows PlantUML: the header is 10 pixels of the document font
///         in gray, right aligned at the margin; the title is bold with a margin of 10; the legend is a box with rounded
///         corners 12 pixels from the body, above or below it; the caption follows; the footer is last.
///     </para>
///     <para>
///         The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class ScenePage
{
    /// <summary>
    ///     Places the page texts around a body.
    /// </summary>
    /// <param name="body">The body scene (view box at the origin).</param>
    /// <param name="page">The page texts.</param>
    /// <param name="theme">The theme that styles the texts.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <param name="metrics">The spacing of the diagram type; <see cref="PageMetrics.Sequence"/> when null.</param>
    /// <returns>The page scene; the body itself when there is no page text.</returns>
    public static Scene Decorate(Scene body, PageTexts page, SkinTheme theme, TextLayout text, PageMetrics? metrics = null)
    {
        var spacing = metrics ?? PageMetrics.Sequence;
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(text);
        if (page == PageTexts.None)
        {
            return body;
        }

        var trim = spacing.Bottom + spacing.BodyExtra;
        if (page.MainFrame is not null)
        {
            body = Frame(body, page.MainFrame, theme, text, spacing);
            trim = spacing.Bottom;
        }

        var header = Layout(page.Header, theme[SkinElement.Header], text);
        var title = Layout(page.Title, theme[SkinElement.Title], text);
        var legend = Layout(page.Legend, theme[SkinElement.Legend], text);
        var caption = Layout(page.Caption, theme[SkinElement.Caption], text);
        var footer = Layout(page.Footer, theme[SkinElement.Footer], text);

        // The page is as wide as its widest part; a legend at a side stays at the side of the body
        var margins = spacing.Left + spacing.Right;
        var legendStyle = theme[SkinElement.Legend];
        var bodyWidth = body.ViewBox.Width - body.Overhang;
        var legendWidth = Math.Max(bodyWidth, legend?.Width + (2 * legendStyle.Padding) + 24 + margins ?? 0);
        var width = legendWidth;
        width = Math.Max(width, title?.Width + margins + 20 ?? 0);
        width = Math.Max(width, header?.Width + margins ?? 0);
        width = Math.Max(width, footer?.Width + margins ?? 0);
        width = Math.Max(width, caption?.Width + margins + 2 ?? 0);

        double X(TextAlign align, double itemWidth, double outer, double margin) => ((width - outer) / 2) + align switch
        {
            TextAlign.Left => spacing.Left + margin,
            TextAlign.Right => outer - spacing.Right - margin - itemWidth,
            _ => spacing.Left + ((outer - margins - itemWidth) / 2),
        };

        var items = new List<SceneItem>();
        double y = 0;
        if (header is not null)
        {
            items.AddRange(header.Draw(X(page.Header!.Align, header.Width, width, 0), spacing.Left, TextAlign.Right, "header", line: TextRule.Hidden));
            y += header.Height + 1;
        }

        if (title is not null)
        {
            items.AddRange(title.Draw(X(TextAlign.Center, title.Width, width, 0), y + spacing.Left + 10, TextAlign.Center, "title", line: TextRule.Hidden));
            y += title.Height + 21;
        }

        void DrawLegend(double top)
        {
            var (boxWidth, boxHeight) = (legend!.Width + (2 * legendStyle.Padding), legend.Height + (2 * legendStyle.Padding));
            var boxX = X(page.Legend!.Align, boxWidth, legendWidth, 12);
            items.Add(new ScenePath(SceneShapes.Rect(boxX, top, boxWidth, boxHeight, legendStyle.RoundCorner / 2))
            {
                Role = "legend",
                Fill = legendStyle.Fill,
                Stroke = legendStyle.Stroke,
            });

            // As in PlantUML, only the rules in the text know the border
            items.AddRange(legend.Draw(boxX + legendStyle.Padding, top + legendStyle.Padding, TextAlign.Left, "legend", null, (rule, ruleY) => rule.Draw(boxX, boxX + boxWidth, ruleY, legendStyle.Stroke, "legend")));
            y += boxHeight + 25;
        }

        if (legend is not null && page.LegendOnTop)
        {
            DrawLegend(y + spacing.Left + 12);
        }

        // The body, centered
        var dx = (width - bodyWidth) / 2;
        items.AddRange(body.Items.Select(item => Translate(item, dx, y)));
        y += body.ViewBox.Height - trim;

        if (legend is not null && !page.LegendOnTop)
        {
            DrawLegend(y + 7);
        }

        if (caption is not null)
        {
            items.AddRange(caption.Draw(X(TextAlign.Center, caption.Width, width, 0), y - 4, TextAlign.Center, "caption", line: TextRule.Hidden));
            y += caption.Height + 3;
        }

        if (footer is not null)
        {
            items.AddRange(footer.Draw(X(page.Footer!.Align, footer.Width, width, 0), y - 5, TextAlign.Center, "footer", line: TextRule.Hidden));
            y += footer.Height + 1;
        }

        return body with { ViewBox = new SceneRect(0, 0, Math.Max(width, dx + body.ViewBox.Width), y + spacing.Bottom), Items = items, Overhang = 0 };
    }

    /// <summary>
    ///     Draws the main frame around a body: a rectangle with the text in a tab at its top left.
    /// </summary>
    /// <param name="body">The body scene (view box at the origin).</param>
    /// <param name="page">The text of the frame.</param>
    /// <param name="theme">The theme.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <param name="spacing">The spacing of the diagram type.</param>
    /// <returns>The scene with the frame.</returns>
    private static Scene Frame(Scene body, PageText page, SkinTheme theme, TextLayout text, PageMetrics spacing)
    {
        var style = theme[SkinElement.MainFrame];
        var label = Layout(page, style, text)!;

        var (bodyWidth, bodyHeight, shift) = (body.ViewBox.Width, body.ViewBox.Height, 0.0);
        if (spacing.FrameTrim is { } less)
        {
            (bodyWidth, bodyHeight) = (bodyWidth - less.Width, bodyHeight - less.Height);
        }
        else
        {
            var ends = body.Items.Where(i => Scene.BoundsOf([i])?.Bottom != body.CutAt).SelectMany(EndsOf).DefaultIfEmpty().ToList();
            shift = Math.Max(0, spacing.Left - ends.Min(e => e.Left));
            (bodyWidth, bodyHeight) = (ends.Max(e => e.Right) + shift - spacing.Left, ends.Max(e => e.Bottom) - spacing.Left);
        }

        var (x, y) = (spacing.Left + 5, spacing.Left + 10);
        var width = Math.Max(Math.Max(bodyWidth, 0) + 12, label.Width + 10) + 10;
        var height = Math.Max(bodyHeight, 0) + (2 * label.Height) + 12;
        var (tabRight, tabBottom) = (x + label.Width + 10, y + label.Height + 3);
        var line = new SceneStroke(style.Line ?? SkinTheme.LineColor, style.LineWidth);
        var items = new List<SceneItem>
        {
            new ScenePath(SceneShapes.Rect(x, y, width, height, style.RoundCorner / 2)) { Role = "main-frame", Fill = theme.Background, Stroke = line },
            new ScenePath([SceneSegment.Move(tabRight, y), SceneSegment.Line(tabRight, tabBottom - 10), SceneSegment.Line(tabRight - 10, tabBottom), SceneSegment.Line(x, tabBottom)])
            {
                Role = "main-frame",
                Stroke = line,
            },
        };
        items.AddRange(label.Draw(x + 3, y + 1, TextAlign.Center, "main-frame", line: line, fill: theme.Background));
        items.AddRange(body.Items.Select(item => Translate(item, 10 + shift, label.Height + 21)));
        var after = spacing.Right - 1;
        return body with { ViewBox = new SceneRect(0, 0, x + width + 5 + after, y + height + 10 + after), Items = items, Overhang = 0 };
    }

    /// <summary>
    ///     Gets the sides of an item of a sequence diagram, as PlantUML measures what it draws: a rectangle or an ellipse
    ///     ends one pixel early, the polygon of an arrow head or a hexagon goes 10 pixels further at both sides, and a
    ///     database 10 pixels further at the right and at the bottom.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>The sides: once for a shape, and once for every text of a line.</returns>
    private static IEnumerable<(double Left, double Right, double Bottom)> EndsOf(SceneItem item)
    {
        if (item is SceneText text)
        {
            return text.TextBoxes(text.X, text.Baseline).Select(b => (b.X, b.Right, b.Bottom));
        }

        if (item is not ScenePath { Segments: var segments } || Scene.BoundsOf([item]) is not { } box)
        {
            return [];
        }

        var closed = segments[^1].Kind == SceneSegmentKind.Close;
        var curves = segments.Count(s => s.Kind == SceneSegmentKind.CubicTo);
        return (closed, curves, segments.Count, item.Role) switch
        {
            (true, 4, 7, _) => [(box.X, box.Right + 10, box.Bottom + 10)],

            // (the arrow in the circle of a control, whose first side is no straight line as the one of a rectangle)
            (true, 0, 5, _) when segments[0].Y != segments[1].Y => [(box.X - 10, box.Right + 10, box.Bottom)],
            (true, 0, _, "message-head") or (true, 0, 7, "note") => [(box.X - 10, box.Right + 10, box.Bottom)],
            (true, 0, 5, _) or (true, 4, 6 or 10, _) => [(box.X - 1, box.Right - 1, box.Bottom - 1)],
            _ => [(box.X, box.Right, box.Bottom)],
        };
    }

    /// <summary>
    ///     Translates a scene item.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="dx">The horizontal offset.</param>
    /// <param name="dy">The vertical offset.</param>
    /// <returns>The moved item.</returns>
    public static SceneItem Translate(SceneItem item, double dx, double dy)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (dx == 0 && dy == 0)
        {
            return item;
        }

        return item switch
        {
            ScenePath path => path with
            {
                Segments = path.Segments.Select(s => s with { X = s.X + dx, Y = s.Y + dy, X1 = s.X1 + dx, Y1 = s.Y1 + dy, X2 = s.X2 + dx, Y2 = s.Y2 + dy }).ToList(),
            },
            SceneText line => line with
            {
                X = line.X + dx,
                Baseline = line.Baseline + dy,
                Box = line.Box with { X = line.Box.X + dx, Y = line.Box.Y + dy },
            },
            _ => item,
        };
    }

    /// <summary>
    ///     Lays out one page text in its style, or returns null when there is none.
    /// </summary>
    /// <param name="page">The page text, or null.</param>
    /// <param name="style">The style.</param>
    /// <param name="text">The text layout.</param>
    /// <returns>The block, or null.</returns>
    private static TextBlock? Layout(PageText? page, ElementStyle style, TextLayout text)
    {
        if (page is null)
        {
            return null;
        }

        var font = new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic);
        return text.Layout(page.Text, font, style.FontColor, 0, page.Location);
    }
}

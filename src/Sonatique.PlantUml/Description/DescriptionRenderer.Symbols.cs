// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Description;

/// <summary>
///     The image of a container that PlantUML draws with the large form of its own symbol (<c>asBig</c> of
///     <c>USymbolComponent2</c>, <c>USymbolArtifact</c>, <c>USymbolStorage</c>, <c>USymbolFile</c>, <c>USymbolQueue</c>,
///     <c>USymbolStack</c>, <c>USymbolHexagon</c>, <c>USymbolAction</c>, <c>USymbolProcess</c>, and
///     <c>USymbolCollections</c>): the symbol's outline around the members, and its stereotypes and bold title centered at
///     the top.
/// </summary>
/// <remarks>
///     <para>
///         A component is a rectangle with the component icon at its top right, the texts 13 from the top; an artifact
///         a rectangle with the document icon at its top right, the texts 2 from the top; a storage a rectangle with
///         corners of 70, the stereotypes 5 and the title 7 from the top; a file a sheet with a folded corner, a queue a
///         horizontal cylinder, and a hexagon a hexagon whose top and bottom corners are an eighth of the width from the
///         sides, the texts 2 from the top; a stack a filled box between two ledges of 15, the texts 13 from the top; an
///         action an arrow and a process a chevron, the title 2 from the top and the stereotypes below it, 4 to the right;
///         collections a box over another one 4 to the right and below, the texts 2 from the top.
///     </para>
///     <para>
///         The header, the narrowest width, and the space around the members are a rectangle cluster's
///         (<see cref="SvekClusterImage"/>), as PlantUML's Smetana pipeline reserves them for every container. An image
///         is immutable and safe for concurrent use.
///     </para>
/// </remarks>
internal sealed class DescriptionContainerImage : ISvekClusterImage
{
    /// <summary>The container.</summary>
    private readonly DescriptionElement _element;

    /// <summary>The laid-out title, or null.</summary>
    private readonly TextBlock? _title;

    /// <summary>The laid-out stereotypes, or null.</summary>
    private readonly TextBlock? _stereotype;

    /// <summary>The fill, or null.</summary>
    private readonly Rgba32? _fill;

    /// <summary>The stroke of the outline, or null.</summary>
    private readonly SceneStroke? _stroke;

    /// <summary>The corner radius.</summary>
    private readonly double _radius;

    /// <summary>The sizes of a rectangle cluster with the same texts.</summary>
    private readonly SvekClusterImage _sizes;

    /// <summary>
    ///     Initializes an image, laying out the title and the stereotypes.
    /// </summary>
    /// <param name="element">The container.</param>
    /// <param name="title">The title, or null.</param>
    /// <param name="theme">The look.</param>
    /// <param name="text">The text layout of the call.</param>
    public DescriptionContainerImage(DescriptionElement element, string? title, SkinTheme theme, TextLayout text)
    {
        _element = element;
        var skin = theme[SkinElement.Container];
        var style = element.Colors?.Over(skin) ?? skin;
        _title = title is null
            ? null
            : text.Layout(title, new SceneFont(style.FontFamily, style.FontSize, style.Bold, style.Italic), style.FontColor, 0, element.Location);
        _stereotype = element.ShownStereotypes.Count == 0
            ? null
            : text.Layout(string.Join("\n", element.ShownStereotypes.Select(s => "\u00AB" + s + "\u00BB")), new SceneFont(style.FontFamily, style.FontSize, false, true), (skin with { Fill = style.Fill }).FontColor, 0, element.Location);
        _fill = style.Fill;
        _stroke = style.Stroke;
        _radius = style.RoundCorner / 2;
        _sizes = new SvekClusterImage(ClusterSymbol.Rectangle, element.Id, _title, _stereotype, style);
    }

    /// <inheritdoc/>
    public double HeaderHeight => _sizes.HeaderHeight;

    /// <inheritdoc/>
    public double MinWidth => _sizes.MinWidth;

    /// <inheritdoc/>
    public double Padding => _sizes.Padding;

    /// <inheritdoc/>
    public IReadOnlyList<SceneItem> Draw(SceneRect box)
    {
        var (x, y, w, h) = (box.X, box.Y, box.Width, box.Height);
        var id = _element.Id;
        ScenePath Shape(IReadOnlyList<SceneSegment> segments, bool filled = true, bool stroked = true) =>
            new(segments) { Role = "cluster", Id = id, Fill = filled ? _fill : null, Stroke = stroked ? _stroke : null };

        // The outline, and the tops of the stereotypes and of the title
        var items = new List<SceneItem>();
        var stereoHeight = _stereotype?.Height ?? 0;
        var (stereoTop, titleTop, stereoShift) = (2.0, 2 + stereoHeight, 0);
        switch (_element.Symbol)
        {
            case DescriptionSymbol.Component:
                items.Add(Shape(SceneShapes.Rect(x, y, w, h, _radius)));
                DescriptionRenderer.ComponentIcon(items, x + w, y, (segments, _) => Shape(segments));
                (stereoTop, titleTop) = (13, 13 + stereoHeight);
                break;
            case DescriptionSymbol.Artifact:
                items.Add(Shape(SceneShapes.Rect(x, y, w, h, _radius)));
                DescriptionRenderer.ArtifactIcon(items, x + w, y, (segments, _) => Shape(segments));
                break;
            case DescriptionSymbol.Storage:
                items.Add(Shape(DescriptionRenderer.StorageOutline(x, y, w, h)));
                (stereoTop, titleTop) = (5, 7 + stereoHeight);
                break;
            case DescriptionSymbol.File:
                items.Add(Shape(DescriptionRenderer.FileOutline(x, y, w, h, _radius)));
                items.Add(Shape(DescriptionRenderer.FileFold(x, y, w, _radius)));
                break;
            case DescriptionSymbol.Queue:
                items.AddRange(SequenceRenderer.Queue(x, y, w - 10, h, _fill, _stroke).Select(p => p with { Role = "cluster", Id = id }));
                break;
            case DescriptionSymbol.Stack:
                items.Add(Shape(SceneShapes.Rect(x + 15, y, w - 30, h, _radius), stroked: false));
                items.Add(Shape(DescriptionRenderer.StackLedges(x, y, w, h, _radius), filled: false));
                (stereoTop, titleTop) = (13, 13 + stereoHeight);
                break;
            case DescriptionSymbol.Collections:
                var (boxWidth, boxHeight) = (w - DescriptionRenderer.CollectionsDelta, h - DescriptionRenderer.CollectionsDelta);
                items.Add(Shape(SceneShapes.Rect(x + DescriptionRenderer.CollectionsDelta, y + DescriptionRenderer.CollectionsDelta, boxWidth, boxHeight, _radius)));
                items.Add(Shape(SceneShapes.Rect(x, y, boxWidth, boxHeight, _radius)));
                break;
            case DescriptionSymbol.Action or DescriptionSymbol.Process:
                items.Add(Shape(DescriptionRenderer.ActionOutline(x, y, w, h, _element.Symbol == DescriptionSymbol.Process)));
                (stereoTop, titleTop, stereoShift) = (2 + (_title?.Height ?? 10), 2, 4);
                break;
            default:
                items.Add(Shape(DescriptionRenderer.HexagonOutline(x, y, w, h, w / 8)));
                break;
        }

        if (_stereotype is not null)
        {
            items.AddRange(_stereotype.Draw(x + stereoShift + ((w - _stereotype.Width) / 2), y + stereoTop, TextAlign.Center, "cluster-stereotype").Select(t => t with { Id = id }));
        }

        if (_title is not null)
        {
            items.AddRange(_title.Draw(x + ((w - _title.Width) / 2), y + titleTop, TextAlign.Center, "cluster-title", line: _stroke, fill: _fill).Select(t => t with { Id = id }));
        }

        return items;
    }
}

/// <summary>
///     The leaf symbols of <see cref="DescriptionRenderer"/>: node, folder, package, frame, cloud, database, and card.
/// </summary>
internal static partial class DescriptionRenderer
{
    /// <summary>
    ///     Builds the image of a node (<c>USymbolNode</c>): a box with a 3D top and right side 10 deep, margins of 15, 25,
    ///     20, and 10.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage NodeImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 40, p.TextHeight + 30);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SceneShapes.Polygon((x, y + 10), (x + 10, y), (x + w, y), (x + w, y + h - 10), (x + w - 10, y + h), (x, y + h)), "description"));
            items.Add(p.Path(SceneShapes.Line(x + w - 10, y + 10, x + w, y), "description-detail", filled: false));
            items.Add(p.Path(SceneShapes.Line(x, y + 10, x + w - 10, y + 10), "description-detail", filled: false));
            items.Add(p.Path(SceneShapes.Line(x + w - 10, y + 10, x + w - 10, y + h), "description-detail", filled: false));

            // A rule goes on across the side of the box
            var right = x + w - 10;
            p.DrawTexts(items, x + 15, y + 20, (rule, ruleY) => rule.Lines(ruleY)
                .SelectMany(lineY => new[] { SceneShapes.Line(x, lineY, right, lineY), SceneShapes.Line(right, lineY, x + w, lineY - 10) })
                .Select(line => p.Path(line, "description-name", filled: false) with { Stroke = rule.Stroke(p.RuleStroke) })
                .Concat(BoxedTitle(p, rule, x, right, ruleY)));
        });
    }

    /// <summary>
    ///     Draws the title of a rule in a box that covers the rule, as a node and a database have it.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="left">The left of the shape.</param>
    /// <param name="right">The right of the shape.</param>
    /// <param name="y">The y of the rule.</param>
    /// <returns>The items; none without a title.</returns>
    private static IEnumerable<SceneItem> BoxedTitle(Painter p, TextRule rule, double left, double right, double y)
    {
        if (rule.Title is not { } title)
        {
            return [];
        }

        var box = SceneShapes.Rect((left + right - title.Width) / 2, y - (title.Height / 2) - 0.5, title.Width, title.Height);
        return rule.DrawTitle(left, right, y, p.Stroke, "description-name").Prepend(p.Path(box, "description-name") with { Stroke = rule.Stroke(p.RuleStroke) });
    }

    /// <summary>
    ///     Builds the image of a folder or a package (<c>USymbolFolder</c>): a tab at the top left and margins of 10, 20,
    ///     13, and 10 around the tab's text and the texts. A folder's tab is empty (40 by 15) and its texts are its
    ///     stereotypes and name; a package shows its name in bold in the tab (with margins of 6) and, below, its
    ///     stereotypes and a display that differs from its name.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <param name="packageTitle">Whether the name is written in the tab (a package).</param>
    /// <returns>The image.</returns>
    private static DescriptionImage FolderImage(Painter p, bool packageTitle)
    {
        TextBlock? title = null;
        var (titleWidth, titleHeight) = (40.0, 15.0);
        if (packageTitle)
        {
            title = p.Bold;

            // Only a package has its lines centered
            p.Label = p.Name.Text == title.Text ? TextBlock.Empty : p.Name with { Natural = TextAlign.Center };
            (titleWidth, titleHeight) = (title.Width + 12, title.Height);
        }

        var (w, h) = (Math.Max(titleWidth, p.TextWidth) + 30, titleHeight + p.TextHeight + 23);
        var (tabWidth, tabHeight) = (titleWidth + 6, titleHeight + 6);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SvekRenderer.FolderOutline(x, y, w, h, tabWidth, tabHeight, p.Radius * 2), "description"));
            items.Add(p.Path(SceneShapes.Line(x, y + tabHeight, x + tabWidth + 7, y + tabHeight), "description-detail", filled: false));
            if (title is not null)
            {
                items.AddRange(p.DrawText(title, x + 10, y + 3, TextAlign.Left, "description-name"));
            }

            p.DrawTexts(items, x + 10, y + 13 + titleHeight, x, w);
        });
    }

    /// <summary>
    ///     Builds the image of a frame (<c>USymbolFrame</c>): a rectangle with an empty title corner a third as wide and
    ///     12 high, margins of 15, 25, 20, and 10.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage FrameImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 40, p.TextHeight + 30);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SceneShapes.Rect(x, y, w, h, p.Radius), "description"));
            var corner = w / 3;
            items.Add(p.Path(SceneShapes.Polyline((x + corner, y), (x + corner, y + 5), (x + corner - 7, y + 12), (x, y + 12)), "description-detail", filled: false));
            p.DrawTexts(items, x + 15, y + 20, x, w);
        });
    }

    /// <summary>
    ///     Builds the image of a cloud (<c>USymbolCloud</c>): PlantUML's bubbly outline, margins of 15.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage CloudImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 30, p.TextHeight + 30);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SvekRenderer.CloudOutline(x, y, w, h), "description"));
            p.DrawTexts(items, x + 15, y + 15, x, w);
        });
    }

    /// <summary>
    ///     Builds the image of a database (<c>USymbolDatabase</c>): a cylinder with curved ends 10 high and the front
    ///     curve of its top, margins of 10, 10, 24, and 5.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage DatabaseImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 20, p.TextHeight + 29);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SvekRenderer.DatabaseOutline(x, y, w, h), "description"));
            IReadOnlyList<SceneSegment> Curve(double top) =>
            [
                SceneSegment.Move(x, top + 10),
                SceneSegment.Cubic(x, top + 20, x + (w / 2), top + 20, x + (w / 2), top + 20),
                SceneSegment.Cubic(x + (w / 2), top + 20, x + w, top + 20, x + w, top + 10),
            ];
            items.Add(p.Path(Curve(y), "description-detail", filled: false));

            // A rule is a curve like the front of the top
            p.DrawTexts(items, x + 10, y + 24, (rule, ruleY) => rule.Lines(ruleY)
                .Select(lineY => p.Path(Curve(lineY - 15), "description-name", filled: false) with { Stroke = rule.Stroke(p.RuleStroke) })
                .Concat(BoxedTitle(p, rule, x, x + w, ruleY)));
        });
    }

    /// <summary>
    ///     Builds the image of a card (<c>USymbolCard</c>): a rectangle with margins of 10, 10, 3, and 3.
    /// </summary>
    /// <param name="p">The painter.</param>
    /// <returns>The image.</returns>
    private static DescriptionImage CardImage(Painter p)
    {
        var (w, h) = (p.TextWidth + 20, p.TextHeight + 6);
        return Painter.Box(w, h, (x, y, items) =>
        {
            items.Add(p.Path(SceneShapes.Rect(x, y, w, h, p.Radius), "description"));
            p.DrawTexts(items, x + 10, y + 3, x, w);
        });
    }
}

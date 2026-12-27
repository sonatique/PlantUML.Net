// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Scenegraph;

/// <summary>
///     The pages of a diagram with <c>newpage</c>: cuts a drawing into them, and puts them into one picture.
/// </summary>
/// <remarks>
///     PlantUML writes one picture for each page. Here they stand below one another in one picture, with their left edges
///     in line. The class is stateless and safe for concurrent use.
/// </remarks>
internal static class ScenePages
{
    /// <summary>The space between two pages, in pixels.</summary>
    private const double Gap = 10;

    /// <summary>
    ///     Puts pages below one another. Each keeps its own scale, and its own background when the pages have several.
    /// </summary>
    /// <param name="pages">The pages, at least one.</param>
    /// <returns>The picture: the page itself when there is only one.</returns>
    public static Scene Stack(IReadOnlyList<Scene> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pages.Count == 1)
        {
            return pages[0];
        }

        var background = pages[0].Background;
        var isSame = pages.All(p => p.Background == background);
        var items = new List<SceneItem>();
        var (width, y) = (0.0, 0.0);
        foreach (var page in pages)
        {
            var (pageWidth, pageHeight) = SizeOf(page);
            if (!isSame && page.Background is { } fill)
            {
                items.Add(new ScenePath(SceneShapes.Rect(0, y, pageWidth, pageHeight)) { Role = "page", Fill = fill });
            }

            items.AddRange(Placed(page, 0, y));
            width = Math.Max(width, pageWidth);
            y += pageHeight + Gap;
        }

        return new Scene(new SceneRect(0, 0, width, y - Gap), items)
        {
            Background = isSame ? background : null,
            ScaleLocation = pages.MaxBy(p => SizeOf(p).Width)!.ScaleLocation,
        };
    }

    /// <summary>
    ///     Gets the size of a drawing as a picture of its own: whole pixels, with its scale.
    /// </summary>
    /// <param name="scene">The drawing.</param>
    /// <returns>The width and the height.</returns>
    /// <exception cref="PlantUmlException">Thrown when nothing would be left of it.</exception>
    public static (double Width, double Height) SizeOf(Scene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var (width, height) = (Side(scene.ViewBox.Width), Side(scene.ViewBox.Height));
        return width < 1 || height < 1 ? throw SceneSvgWriter.WrongSize(width, height, scene.ScaleLocation) : (width, height);

        double Side(double side) => Math.Round(Scene.WholeSide(side) * scene.Scale, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    ///     Gets the items of a drawing in another one, with its scale.
    /// </summary>
    /// <param name="scene">The drawing.</param>
    /// <param name="x">Its left there.</param>
    /// <param name="y">Its top there.</param>
    /// <returns>The items.</returns>
    public static IEnumerable<SceneItem> Placed(Scene scene, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(scene);
        var factor = scene.Scale;
        return scene.Items.Select(item => ScenePage.Translate(
            factor == 1 ? item : Scaled(item, factor),
            x - (scene.ViewBox.X * factor),
            y - (scene.ViewBox.Y * factor)));
    }

    /// <summary>
    ///     Takes the pages one by one, and stops when they are too high for one picture: many pages need no layout then.
    /// </summary>
    /// <param name="pages">The pages.</param>
    /// <param name="starts">Where each page after the first one starts in the text.</param>
    /// <returns>The pages.</returns>
    /// <exception cref="PlantUmlException">Thrown, at the page that has no room, when they are too high.</exception>
    public static IReadOnlyList<Scene> Fitting(IEnumerable<Scene> pages, IReadOnlyList<PlantUmlLocation> starts)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(starts);
        var fitting = new List<Scene>();
        var height = -Gap;
        foreach (var page in pages)
        {
            height += SizeOf(page).Height + Gap;
            if (fitting.Count > 0 && height > SceneSvgWriter.MaxSide)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.RenderFailed,
                    string.Create(CultureInfo.InvariantCulture, $"the pages up to this one are more than {SceneSvgWriter.MaxSide} pixels high together"),
                    starts[fitting.Count - 1],
                    "draw some of the pages as a diagram of their own, or make them smaller with 'scale'");
            }

            fitting.Add(page);
        }

        return fitting;
    }

    /// <summary>
    ///     Cuts a drawing into pages. As in PlantUML, a rectangle and an upright line that go on over the end of a page are
    ///     cut there, and a text is on the page that has its baseline.
    /// </summary>
    /// <remarks>
    ///     PlantUML leaves out any other shape that is on no page as a whole. Here the page where it starts has it.
    /// </remarks>
    /// <param name="items">The items.</param>
    /// <param name="pages">The top and the bottom of each page, from top to bottom; two pages may have a strip in common.</param>
    /// <returns>The items of each page.</returns>
    public static List<SceneItem>[] Cut(IEnumerable<SceneItem> items, IReadOnlyList<(double Top, double Bottom)> pages)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(pages);
        var cut = new List<SceneItem>[pages.Count];
        for (var p = 0; p < cut.Length; p++)
        {
            cut[p] = [];
        }

        foreach (var item in items)
        {
            var (top, bottom) = item is SceneText text ? (text.Baseline, text.Baseline) : Scene.BoundsOf([item]) is { } box ? (box.Y, box.Bottom) : default;
            var first = FirstPage(pages, top);
            var isDrawn = false;
            for (var p = first; p < pages.Count && pages[p].Top <= bottom; p++)
            {
                if (Part(item, pages[p].Top, pages[p].Bottom, (top, bottom)) is { } part)
                {
                    cut[p].Add(part);
                    isDrawn = true;
                }
            }

            if (!isDrawn)
            {
                cut[first].Add(item);
            }
        }

        return cut;
    }

    /// <summary>
    ///     Finds the first page that does not end above a y.
    /// </summary>
    /// <param name="pages">The pages.</param>
    /// <param name="y">The y.</param>
    /// <returns>Its index; the last page when all end above it.</returns>
    public static int FirstPage(IReadOnlyList<(double Top, double Bottom)> pages, double y)
    {
        ArgumentNullException.ThrowIfNull(pages);
        var (low, high) = (0, pages.Count - 1);
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = pages[middle].Bottom < y ? (middle + 1, high) : (low, middle);
        }

        return low;
    }

    /// <summary>
    ///     Gets the part of an item that a page shows.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="top">The top of the page.</param>
    /// <param name="bottom">The bottom of the page.</param>
    /// <param name="ends">The top and the bottom of the item.</param>
    /// <returns>The part, or null when the page does not show it.</returns>
    private static SceneItem? Part(SceneItem item, double top, double bottom, (double Top, double Bottom) ends)
    {
        if (ends.Top >= top && ends.Bottom <= bottom)
        {
            return item;
        }

        if (item is not ScenePath path)
        {
            return null;
        }

        var segments = path.Segments;
        if (segments is [{ Kind: SceneSegmentKind.MoveTo } a, { Kind: SceneSegmentKind.LineTo } b, { Kind: SceneSegmentKind.LineTo } c, { Kind: SceneSegmentKind.LineTo } d, { Kind: SceneSegmentKind.Close }]
            && a.Y == b.Y && b.X == c.X && c.Y == d.Y && d.X == a.X)
        {
            var (from, to) = (Math.Max(ends.Top, top), Math.Min(ends.Bottom, bottom));
            return to > from ? path with { Segments = SceneShapes.Rect(a.X, from, b.X - a.X, to - from) } : null;
        }

        if (segments.Any(s => s.Kind is SceneSegmentKind.Close or SceneSegmentKind.CubicTo)
            || segments.Zip(segments.Skip(1)).Any(s => s.Second.Kind == SceneSegmentKind.LineTo && s.First.X != s.Second.X && s.First.Y != s.Second.Y))
        {
            return null;
        }

        var lines = new List<SceneSegment>();
        for (var i = 1; i < segments.Count; i++)
        {
            var (from, to) = (segments[i - 1], segments[i]);
            if (to.Kind != SceneSegmentKind.LineTo || Math.Max(from.Y, to.Y) < top || Math.Min(from.Y, to.Y) > bottom)
            {
                continue;
            }

            var (start, end) = (Math.Clamp(from.Y, top, bottom), Math.Clamp(to.Y, top, bottom));
            if (start == end && from.Y != to.Y)
            {
                continue;
            }

            if (lines.Count == 0 || from.Kind == SceneSegmentKind.MoveTo || lines[^1] != SceneSegment.Line(from.X, start))
            {
                lines.Add(SceneSegment.Move(from.X, start));
            }

            lines.Add(SceneSegment.Line(to.X, end));
        }

        return lines.Count > 0 ? path with { Segments = lines } : null;
    }

    /// <summary>
    ///     Makes an item larger or smaller, with its lines and its fonts.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="factor">The factor.</param>
    /// <returns>The item.</returns>
    private static SceneItem Scaled(SceneItem item, double factor)
    {
        return item switch
        {
            ScenePath path => path with
            {
                Segments = path.Segments.Select(s => s with { X = s.X * factor, Y = s.Y * factor, X1 = s.X1 * factor, Y1 = s.Y1 * factor, X2 = s.X2 * factor, Y2 = s.Y2 * factor }).ToList(),
                Stroke = path.Stroke is { } stroke ? stroke with { Width = stroke.Width * factor, Dash = stroke.Dash?.Select(d => d * factor).ToList() } : null,
            },
            SceneText text => text with
            {
                X = text.X * factor,
                Baseline = text.Baseline * factor,
                Box = new SceneRect(text.Box.X * factor, text.Box.Y * factor, text.Box.Width * factor, text.Box.Height * factor),
                Runs = Runs(text.Runs),
                Blanks = Runs(text.Blanks),
            },
            _ => item,
        };

        List<SceneTextRun> Runs(IReadOnlyList<SceneTextRun> runs) =>
            runs.Select(r => r with { Font = r.Font with { Size = r.Font.Size * factor }, Width = r.Width * factor, Rise = r.Rise * factor }).ToList();
    }
}

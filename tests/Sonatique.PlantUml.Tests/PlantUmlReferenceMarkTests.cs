using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Compares the marks of all texts of all test diagrams with PlantUML's drawings: the font, the color, the underline,
///     the strike and the wave, and the color of the box behind a text.
/// </summary>
public class PlantUmlReferenceMarkTests
{
    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     Gets the pages of the test diagrams of all kinds as type and name pairs (<see cref="PagesOf"/>).
    /// </summary>
    /// <returns>The pairs.</returns>
    public static TheoryData<string, string> Fixtures()
    {
        var data = new TheoryData<string, string>();
        var root = Path.Join(AppContext.BaseDirectory, "Fixtures", "reference");
        foreach (var file in Directory.GetFiles(root, "*.svg", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(Path.GetDirectoryName(file)!), Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>
    ///     Validates that the drawing has PlantUML's texts, each with PlantUML's marks. The color of a wave is not
    ///     compared: PlantUML writes it in its bitmaps only.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The name of the diagram.</param>
    [Theory]
    [MemberData(nameof(Fixtures))]
    public void PlantUml_ReferenceTexts_HaveTheMarksOfPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, _) = Load(type, name);

        // (PlantUML draws the title of a partition twice, at the same place)
        var expected = golden.Descendants(Svg + "text").Where(t => t.Value.Trim().Length > 0).DistinctBy(t => t.ToString()).Select(MarksOf);

        // Act: PlantUML draws the letter of a connector and of a class as a shape
        var actual = PlantUmlReferenceShapeTests.Texts(scene.Items)
            .Where(t => t.Role is not ("connector-text" or "class-spot-text"))
            .Select(t => MarksOf(t.Runs[0]));

        // Assert
        Assert.Equal(expected.Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Gets the names of the pages of the test diagrams of a kind: the name of the diagram for its first page, and with
    ///     a number after it for the others (<c>72-pages_001</c>), as PlantUML names its pictures.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <returns>The names.</returns>
    public static TheoryData<string> PagesOf(string type) =>
        new(Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "reference", type), "*.svg").Order(StringComparer.Ordinal).Select(f => Path.GetFileNameWithoutExtension(f)));

    /// <summary>
    ///     Gets the name of the diagram of a page.
    /// </summary>
    /// <param name="page">The name of the page.</param>
    /// <returns>The name without its number.</returns>
    internal static string DiagramOf(string? page) => Regex.Replace(page!, @"_\d{3}$", string.Empty);

    /// <summary>
    ///     Loads a page of a test diagram as PlantUML draws it, and lays it out.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The name of the page.</param>
    /// <returns>
    ///     PlantUML's page, ours without the diagrams in its texts, and the diagram of the page (that of all pages for a
    ///     sequence diagram).
    /// </returns>
    internal static (XDocument Golden, Scene Scene, IPlantUmlDiagram Diagram) Load(string type, string name)
    {
        var diagram = DiagramOf(name);
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", type, diagram + ".puml")));
        var pages = document.LayoutPages();
        Assert.Equal(PagesOf(type).Count((string page) => DiagramOf(page) == diagram), pages.Count);
        var index = name == diagram ? 0 : int.Parse(name[^3..], CultureInfo.InvariantCulture);
        var page = pages[index] with { Items = pages[index].Items.Where(i => i.Role != "nested").ToList() };
        return (LoadGolden(type, name), page, document.Diagram is PagedDiagram paged ? paged.Pages[index] : document.Diagram);
    }

    /// <summary>
    ///     Loads a drawing of PlantUML with its marks in one place: the texts of links stand as the other ones, and the
    ///     colored lines under and in a text, and the color of the box behind it, are attributes of the text.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The name of the diagram.</param>
    /// <returns>The drawing.</returns>
    internal static XDocument LoadGolden(string type, string name)
    {
        var golden = XDocument.Load(Path.Join(AppContext.BaseDirectory, "Fixtures", "reference", type, name + ".svg"));
        foreach (var link in golden.Descendants(Svg + "a").ToList())
        {
            link.ReplaceWith(link.Nodes());
        }

        foreach (var text in golden.Descendants(Svg + "text").ToList())
        {
            while (text.ElementsAfterSelf().FirstOrDefault() is { } line && line.Name == Svg + "line" && (string?)line.Attribute("x1") == (string?)text.Attribute("x"))
            {
                var above = (Number(text, "y") - Number(line, "y1")) / Number(text, "font-size");
                var mark = Math.Abs(above - 0.25) < 0.01 ? "strike" : Math.Abs(above + (1 / 14.0)) < 0.01 ? "underline" : null;
                if (mark is null)
                {
                    break;
                }

                text.SetAttributeValue(mark, ((string)line.Attribute("style")!).Split([':', ';'])[1]);
                line.Remove();
            }

            if ((string?)text.Attribute("filter") is { } filter)
            {
                var box = golden.Descendants(Svg + "filter").Single(f => filter == $"url(#{(string)f.Attribute("id")!})");
                text.SetAttributeValue("box", (string)box.Element(Svg + "feFlood")!.Attribute("flood-color")!);
            }
        }

        return golden;
    }

    /// <summary>
    ///     Gets the straight lines, the boxes behind the cells of tables, and the icons of a drawing of PlantUML, each with
    ///     its color. The letter in a circle is a shape too, but no icon. The place of a curve is the place of its ends.
    /// </summary>
    /// <param name="elements">The elements of the drawing.</param>
    /// <returns>The places.</returns>
    internal static List<(string What, SceneRect Box)> PartsOf(IEnumerable<XElement> elements)
    {
        static string Style(XElement e) => (string?)e.Attribute("style") ?? string.Empty;
        return elements.SelectMany<XElement, (string, SceneRect)>(e => e.Name.LocalName switch
        {
            "line" when !Style(e).Contains("dash", StringComparison.Ordinal) => [($"line {Long(Style(e).Split(':', ';')[1])}", BoxOf([Number(e, "x1"), Number(e, "y1"), Number(e, "x2"), Number(e, "y2")]))],
            "rect" when Style(e) == "stroke:none;" && (string?)e.Attribute("fill") != "none" => [($"fill {Long((string?)e.Attribute("fill"))}", new SceneRect(Number(e, "x"), Number(e, "y"), Number(e, "width"), Number(e, "height")))],
            "path" when Style(e).Length == 0 && e.ElementsBeforeSelf().LastOrDefault()?.Name.LocalName != "ellipse" =>
                [($"fill {Long((string?)e.Attribute("fill"))}", BoxOf(PlantUmlReferenceShapeTests.PathPoints((string)e.Attribute("d")!).SelectMany(p => new[] { p.X, p.Y }).ToList()))],
            _ => [],
        }).ToList();
    }

    /// <summary>
    ///     Gets the same parts of our drawing.
    /// </summary>
    /// <param name="items">The items of the drawing.</param>
    /// <returns>The places.</returns>
    internal static List<(string What, SceneRect Box)> PartsOf(IEnumerable<SceneItem> items) =>
        items.OfType<ScenePath>()
            .Where(p => p.Stroke is null ? p.Fill is not null : p.Segments.Count == 2 && p.Stroke.Dash is null)
            .Select(p => (
                p.Stroke is { } stroke ? $"line {Hex(stroke.Color)}" : $"fill {Hex(p.Fill!.Value)}",
                BoxOf(p.Segments.Where(s => s.Kind != SceneSegmentKind.Close).SelectMany(s => new[] { s.X, s.Y }).ToList())))
            .ToList();

    /// <summary>
    ///     Checks that every part of PlantUML's drawing is in ours at its place and in its color.
    /// </summary>
    /// <param name="expected">The parts of PlantUML's drawing.</param>
    /// <param name="actual">The parts of ours; the ones that were found are removed.</param>
    /// <param name="tolerance">The tolerance of a place.</param>
    /// <param name="what">What is compared.</param>
    internal static void AssertParts(List<(string What, SceneRect Box)> expected, List<(string What, SceneRect Box)> actual, double tolerance, string what)
    {
        foreach (var (name, box) in expected)
        {
            var index = actual.FindIndex(a => a.What == name && Math.Abs(a.Box.X - box.X) <= tolerance && Math.Abs(a.Box.Y - box.Y) <= tolerance && Math.Abs(a.Box.Right - box.Right) <= tolerance && Math.Abs(a.Box.Bottom - box.Bottom) <= tolerance);
            Assert.True(index >= 0, string.Create(CultureInfo.InvariantCulture, $"{what}: no '{name}' at ({box.X}, {box.Y}) of {box.Width} x {box.Height}"));
            actual.RemoveAt(index);
        }
    }

    private static SceneRect BoxOf(List<double> places)
    {
        var (xs, ys) = (places.Where((_, i) => i % 2 == 0).ToList(), places.Where((_, i) => i % 2 == 1).ToList());
        return new SceneRect(xs.Min(), ys.Min(), xs.Max() - xs.Min(), ys.Max() - ys.Min());
    }

    private static string MarksOf(XElement text)
    {
        var color = (string)text.Attribute("fill")!;
        var decoration = (string?)text.Attribute("text-decoration") ?? string.Empty;
        return Describe(
            text.Value.Trim().Replace('\u00A0', ' '),
            Number(text, "font-size"),
            (string?)text.Attribute("font-weight") == "700",
            (string?)text.Attribute("font-style") == "italic",
            color,
            (string?)text.Attribute("underline") ?? (decoration.Replace("wavy underline", string.Empty, StringComparison.Ordinal).Contains("underline", StringComparison.Ordinal) ? color : null),
            (string?)text.Attribute("strike") ?? (decoration.Contains("line-through", StringComparison.Ordinal) ? color : null),
            decoration.Contains("wavy", StringComparison.Ordinal),
            (string?)text.Attribute("box"));
    }

    private static string MarksOf(SceneTextRun run)
    {
        var color = Hex(run.MarkColor ?? run.Color);
        return Describe(
            run.Text,
            run.Font.Size,
            run.Font.Bold,
            run.Font.Italic,
            Hex(run.Color),
            run.Underline ? color : null,
            run.Strike ? color : null,
            run.Wave,
            run.Background is { } background ? Hex(background) : null);
    }

    private static string Describe(string text, double size, bool bold, bool italic, string color, string? underline, string? strike, bool wave, string? box)
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{text} | {size}{(bold ? " bold" : "")}{(italic ? " italic" : "")} {Long(color)} under {Long(underline)} strike {Long(strike)} box {Long(box)}{(wave ? " wave" : "")}");
    }

    private static string? Long(string? color) => color is { Length: 4 } ? string.Concat("#", string.Concat(color.Skip(1).Select(c => new string(c, 2)))) : color;

    private static string Hex(Rgba32 color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private static double Number(XElement element, string name) => double.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);
}

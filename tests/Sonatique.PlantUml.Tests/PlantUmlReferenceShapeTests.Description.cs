using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     The reference shape tests of the description diagrams: our drawing of the original use case,
///     component, and deployment fixtures is compared with the SVG that PlantUML draws for them (the goldens in
///     <c>Fixtures/reference/usecase</c>, <c>Fixtures/reference/component</c>, and <c>Fixtures/reference/deployment</c>).
/// </summary>
/// <remarks>
///     As for the class diagrams, absolute positions and the picture size are not compared. Per element: the outline
///     kind (its number of shapes, and the points of a polygon), its size (within 1.5 pixels or 3 %), fill, outline color
///     and width, and the offset of every text from the outline's top-left corner; per container: the points of a polygon,
///     the colors and the width of its outline, and the offsets of its title and stereotypes from it; per link: its line
///     style, decorations, and labels.
/// </remarks>
public partial class PlantUmlReferenceShapeTests
{
    /// <summary>
    ///     Gets the description fixtures as type and name pairs.
    /// </summary>
    /// <returns>The pairs.</returns>
    public static TheoryData<string, string> DescriptionFixtures()
    {
        var data = new TheoryData<string, string>();
        foreach (var type in new[] { "usecase", "component", "deployment" })
        {
            foreach (var name in PlantUmlReferenceMarkTests.PagesOf(type))
            {
                data.Add(type, name);
            }
        }

        return data;
    }

    /// <summary>
    ///     Validates that the elements of a description fixture are PlantUML's (a golden entity that is not an element of
    ///     the model is a note), and that every element has PlantUML's outline (the same number of shapes), size, colors,
    ///     and text offsets.
    /// </summary>
    /// <remarks>
    ///     A label has no outline in either drawing. PlantUML's Smetana layout leaves the outline of a hexagon out (it
    ///     takes it from Graphviz), the library draws it; for both, only the texts and their offsets from each other are
    ///     compared.
    /// </remarks>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(DescriptionFixtures))]
    public void PlantUml_Description_ReferenceElements_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, model) = LoadDescription(type, name);
        var groups = Groups(golden, "entity").ToList();
        var ids = model.Elements.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var elements = groups.Where(g => ids.Contains(QualifiedName(g))).ToList();
        var tables = model.Elements.Where(e => e.Table is not null).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);

        // Act
        var outlines = scene.Items.OfType<ScenePath>().Where(p => p.Role == "description" || (p.Role == "class" && tables.Contains(p.Id!))).ToList();

        // Assert: the same elements, each with PlantUML's shape (a hexagon with its outline, a label without)
        var hexagons = model.Elements.Where(e => e.Symbol == DescriptionSymbol.Hexagon && !e.HasMembers).Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var shaped = elements.Where(g => FirstShape(g) is not null || g.Element(Svg + "ellipse") is not null).Select(QualifiedName);
        Assert.Equal(shaped.Concat(hexagons).Order(StringComparer.Ordinal), outlines.Select(o => o.Id!).Order(StringComparer.Ordinal));
        if (!HidesOrRemoves(model.Visibility))
        {
            Assert.Equal(model.Elements.Count(e => !e.HasMembers && e.Symbol != DescriptionSymbol.Label), outlines.Count);
        }

        Assert.All(groups.Except(elements), g => Assert.True(IsNote(g), $"{QualifiedName(g)} is no element"));
        foreach (var group in elements)
        {
            var id = QualifiedName(group);
            if (tables.Contains(id))
            {
                AssertEntity(group, scene, id);
            }
            else if (FirstShape(group) is null && group.Element(Svg + "ellipse") is null)
            {
                AssertShapelessElement(group, scene, id, hexagons.Contains(id));
            }
            else
            {
                AssertDescriptionElement(group, scene, id);
            }
        }
    }

    /// <summary>
    ///     Validates that the containers of a description fixture are PlantUML's, with its outline and colors, and that
    ///     every title and stereotype is where PlantUML puts it relative to the container's outline.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(DescriptionFixtures))]
    public void PlantUml_Description_ReferenceContainers_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, _) = LoadDescription(type, name);

        // Act / Assert
        AssertClusters(golden, scene);
    }

    /// <summary>
    ///     Compares the clusters of a scene with PlantUML's: the same ones, each with PlantUML's outline and colors, and
    ///     with every title and stereotype at the same place relative to the outline.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertClusters(XDocument golden, Scene scene)
    {
        var clusters = Groups(golden, "cluster").ToList();
        var ids = scene.Items.Where(i => i.Role == "cluster").Select(i => i.Id!).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(clusters.Select(QualifiedName).Order(StringComparer.Ordinal), ids);
        Assert.All(clusters, group => AssertCluster(group, scene, QualifiedName(group)));
    }

    /// <summary>
    ///     Compares a cluster with PlantUML's: its outline and colors, and the place of every title and stereotype
    ///     relative to the outline.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The id of the cluster.</param>
    private static void AssertCluster(XElement group, Scene scene, string id)
    {
        var (left, top) = OutlineCorner(group);
        var path = scene.Items.OfType<ScenePath>().First(i => i.Role == "cluster" && i.Id == id);
        var outline = Bounds(path);
        AssertOutline(FirstShape(group)!, path, id);

        // (the bubbles of a cloud, the only outline of so many parts, end some pixels beside its box, elsewhere for
        // every size of the box)
        var tolerance = path.Segments.Count > 20 ? 4 : Tolerance;
        var drawn = Texts(scene.Items).Where(t => t.Role is "cluster-title" or "cluster-stereotype" && t.Id == id).ToList();
        foreach (var expected in group.Elements(Svg + "text"))
        {
            var match = drawn.FirstOrDefault(t => TextOf(t) == expected.Value);
            Assert.True(match is not null, $"{id}: no text '{expected.Value}'");
            drawn.Remove(match);
            AssertTitleX(Number(expected, "x") - left, OutlineWidth(group), match, outline, id, tolerance);
            AssertClose(Number(expected, "y") - top, match.Baseline - outline.Y, $"{id} '{expected.Value}' y");
        }

        Assert.Empty(drawn);
    }

    /// <summary>
    ///     Validates that the links of a description fixture have PlantUML's line styles, decorations, and labels: the
    ///     links are matched by their ends.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(DescriptionFixtures))]
    public void PlantUml_Description_ReferenceLinks_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, model) = LoadDescription(type, name);
        var names = Groups(golden, "entity").Concat(Groups(golden, "cluster")).ToDictionary(g => (string)g.Attribute("id")!, QualifiedName, StringComparer.Ordinal);
        var links = Groups(golden, "link").Except(Ties(golden)).ToList();

        // Act
        var drawn = model.Links.Where(l => scene.Items.Any(i => i.Role == "link" && i.Id == l.Id)).ToList();

        // Assert: one drawn link per golden link, matched by its ends (PlantUML writes an up or left link reversed)
        Assert.True(links.Count == drawn.Count, $"PlantUML draws {links.Count} links, ours {drawn.Count}: {string.Join(", ", drawn.Select(l => l.From.Id + "-" + l.To.Id))}");
        var unmatched = drawn.ToList();
        foreach (var link in links)
        {
            var from = names[(string)link.Attribute("data-entity-1")!];
            var to = names[(string)link.Attribute("data-entity-2")!];
            var match = unmatched.FirstOrDefault(l => l.From.Id == from && l.To.Id == to) ?? unmatched.FirstOrDefault(l => l.From.Id == to && l.To.Id == from);
            Assert.True(match is not null, $"no link from {from} to {to}");
            unmatched.Remove(match);
            AssertLink(link, scene, match.Id, match.Direction is LinkDirection.Up or LinkDirection.Left);
        }
    }

    /// <summary>
    ///     Loads a description fixture, its golden, and our scene and model.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    /// <returns>The golden, the scene, and the model.</returns>
    private static (XDocument Golden, Scene Scene, DescriptionModel Model) LoadDescription(string type, string name)
    {
        var (golden, scene, diagram) = PlantUmlReferenceMarkTests.Load(type, name);
        var model = Assert.IsType<DescriptionModel>(diagram);
        RestoreNames(golden, "group\n");
        UseOurIds(golden, model.Elements.Select(e => e.Id));
        return (golden, scene, model);
    }

    /// <summary>
    ///     Compares one element of a description diagram with PlantUML's: the number of shapes of its outline, the size
    ///     of its outline, its fill, outline color and width, and the offset of every text, of every rule in the text, and
    ///     of the mark of every list item from the outline's corner.
    /// </summary>
    /// <remarks>
    ///     The outline is the element's ellipse when it has one (an interface's circle, a use case's ellipse, an actor's
    ///     head, whose body is a path), else its first rectangle, path, or polygon.
    /// </remarks>
    /// <param name="group">The golden group of the element.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The element id.</param>
    private static void AssertDescriptionElement(XElement group, Scene scene, string id)
    {
        var shape = group.Elements(Svg + "ellipse").FirstOrDefault(e => !IsMark(e)) ?? FirstShape(group)!;
        var items = scene.Items.Where(i => i.Id == id).ToList();
        var outline = items.OfType<ScenePath>().Single(p => p.Role == "description");
        var (expected, actual) = (ShapeBounds(shape), Bounds(outline));

        // The outline: the same number of shapes, size, and colors
        var shapes = group.Elements().Count(e => e.Name.LocalName is "rect" or "path" or "polygon" or "ellipse" or "line");
        Assert.Equal(shapes, items.Count(i => i is ScenePath && i.Role.StartsWith("description", StringComparison.Ordinal)));
        AssertSize(expected.Width, actual.Width, $"{id} width");
        AssertSize(expected.Height, actual.Height, $"{id} height");
        AssertOutline(shape, outline, id);

        // Every level line and every mark of a list at its offset from the outline
        var paths = items.OfType<ScenePath>().Select(Bounds).ToList();
        foreach (var line in group.Elements().Where(e => IsLevel(e) || IsMark(e)))
        {
            var (x, y, width) = line.Name.LocalName == "line"
                ? (Math.Min(Number(line, "x1"), Number(line, "x2")), Number(line, "y1"), Math.Abs(Number(line, "x2") - Number(line, "x1")))
                : (ShapeBounds(line).X, ShapeBounds(line).Y, ShapeBounds(line).Width);
            var index = paths.FindIndex(p => Math.Abs(p.X - actual.X - x + expected.X) <= Tolerance && Math.Abs(p.Y - actual.Y - y + expected.Y) <= Tolerance && Math.Abs(p.Width - width) <= Tolerance);
            Assert.True(index >= 0, $"{id}: no {line.Name.LocalName} at ({x - expected.X:0.###}, {y - expected.Y:0.###}) of {width:0.###}");
            paths.RemoveAt(index);
        }

        // Every text at its offset from the outline, matched by content in order
        var texts = Texts(items).ToList();
        foreach (var text in group.Elements(Svg + "text"))
        {
            var match = texts.FirstOrDefault(t => TextOf(t) == text.Value);
            Assert.True(match is not null, $"{id}: no text '{text.Value}'");
            texts.Remove(match);
            AssertClose(Number(text, "x") - expected.X, match.X - actual.X, $"{id} '{text.Value}' x");
            AssertClose(Number(text, "y") - expected.Y, match.Baseline - actual.Y, $"{id} '{text.Value}' y");
        }

        Assert.Empty(texts);
    }

    /// <summary>
    ///     Decides whether a golden shape is a level line.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <returns>True for a level line.</returns>
    private static bool IsLevel(XElement shape) => shape.Name.LocalName == "line" && (string)shape.Attribute("y1")! == (string)shape.Attribute("y2")!;

    /// <summary>
    ///     Decides whether a golden shape is the mark of a list item: a circle or a square of a few pixels.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <returns>True for a mark.</returns>
    private static bool IsMark(XElement shape) =>
        shape.Name.LocalName is "rect" or "ellipse" && ShapeBounds(shape) is { Width: > 0 and <= 5, Height: > 0 and <= 5 };

    /// <summary>
    ///     Compares an outline with PlantUML's: its fill, its line color and width, and, for a polygon, where each point
    ///     is from the side or the middle of the box that is nearest to it (a container has another size than PlantUML's).
    /// </summary>
    /// <param name="shape">The golden shape.</param>
    /// <param name="outline">Our outline.</param>
    /// <param name="id">The element id.</param>
    private static void AssertOutline(XElement shape, ScenePath outline, string id)
    {
        Assert.Equal((string)shape.Attribute("fill")! is "none" ? null : Color((string)shape.Attribute("fill")!), outline.Fill);
        if (StyleOf(shape, "stroke") is "none")
        {
            // A stack's box is filled without an outline (its ledges are the line)
            Assert.Null(outline.Stroke);
        }
        else
        {
            Assert.Equal(Color(StyleOf(shape, "stroke")!), outline.Stroke!.Color);
            Assert.Equal(double.Parse(StyleOf(shape, "stroke-width")!, CultureInfo.InvariantCulture), outline.Stroke.Width);
        }

        if (shape.Name.LocalName != "polygon")
        {
            return;
        }

        var (golden, ours) = (ShapeBounds(shape), Bounds(outline));
        var expected = Points((string)shape.Attribute("points")!).Distinct().ToList();
        var actual = outline.Segments.Where(s => s.Kind != SceneSegmentKind.Close).Select(s => (s.X, s.Y)).Distinct().ToList();
        Assert.Equal(expected.Count, actual.Count);
        foreach (var (point, drawn) in expected.Zip(actual))
        {
            AssertPlace(point.X - golden.X, golden.Width, drawn.X - ours.X, ours.Width, $"{id} point x");
            AssertPlace(point.Y - golden.Y, golden.Height, drawn.Y - ours.Y, ours.Height, $"{id} point y");
        }

        static void AssertPlace(double expected, double size, double actual, double ourSize, string what)
        {
            var part = Math.Round(2 * expected / size) / 2;
            AssertClose(expected - (part * size), actual - (part * ourSize), what);
        }
    }

    /// <summary>
    ///     Compares an element that PlantUML draws without a shape (a label, and a hexagon, whose outline Smetana leaves
    ///     out) with ours: the same texts, each at the same offset from the first one; a hexagon has its outline
    ///     and nothing else, a label nothing but its texts and the rules between them.
    /// </summary>
    /// <param name="group">The golden group of the element.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The element id.</param>
    /// <param name="hexagon">Whether the element is a hexagon.</param>
    private static void AssertShapelessElement(XElement group, Scene scene, string id, bool hexagon)
    {
        var items = scene.Items.Where(i => i.Id == id).ToList();
        Assert.Equal((hexagon ? 1 : 0) + group.Elements(Svg + "line").Count(), items.Count(i => i is ScenePath));
        var texts = Texts(items).ToList();
        var expected = group.Elements(Svg + "text").ToList();
        Assert.Equal(expected.Count, texts.Count);
        var first = texts.Single(t => TextOf(t) == expected[0].Value);
        foreach (var text in expected.Skip(1))
        {
            var match = texts.Single(t => TextOf(t) == text.Value);
            AssertClose(Number(text, "x") - Number(expected[0], "x"), match.X - first.X, $"{id} '{text.Value}' x");
            AssertClose(Number(text, "y") - Number(expected[0], "y"), match.Baseline - first.Baseline, $"{id} '{text.Value}' y");
        }
    }

    /// <summary>
    ///     Gets the box of a golden shape: a rectangle's, an ellipse's, or the box of the end points of a line, a polygon,
    ///     or a path.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <returns>The box.</returns>
    private static SceneRect ShapeBounds(XElement shape)
    {
        switch (shape.Name.LocalName)
        {
            case "rect":
                return new SceneRect(Number(shape, "x"), Number(shape, "y"), Number(shape, "width"), Number(shape, "height"));
            case "ellipse":
                var (rx, ry) = (Number(shape, "rx"), Number(shape, "ry"));
                return new SceneRect(Number(shape, "cx") - rx, Number(shape, "cy") - ry, 2 * rx, 2 * ry);
            case "line":
                var (x1, y1, x2, y2) = (Number(shape, "x1"), Number(shape, "y1"), Number(shape, "x2"), Number(shape, "y2"));
                return new SceneRect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1));
            default:
                var points = shape.Name.LocalName == "polygon" ? Points((string)shape.Attribute("points")!) : PathPoints((string)shape.Attribute("d")!);
                var (left, top) = (points.Min(p => p.X), points.Min(p => p.Y));
                return new SceneRect(left, top, points.Max(p => p.X) - left, points.Max(p => p.Y) - top);
        }
    }

    /// <summary>
    ///     Gets the box of the end points of a scene path (as <see cref="ShapeBounds"/> reads a golden path).
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The box.</returns>
    private static SceneRect Bounds(ScenePath path)
    {
        var points = path.Segments.Where(s => s.Kind != SceneSegmentKind.Close).ToList();
        var (left, top) = (points.Min(p => p.X), points.Min(p => p.Y));
        return new SceneRect(left, top, points.Max(p => p.X) - left, points.Max(p => p.Y) - top);
    }
}

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Reference shape tests for the diagrams PlantUML lays out with Graphviz: our drawing of the original class,
///     object, state, use case, component, and deployment fixtures is compared with the SVG that PlantUML (plantuml-mit
///     1.2026.10, Smetana layout) draws for them (the goldens in <c>Fixtures/reference/class</c>, <c>object</c>,
///     <c>state</c>, <c>usecase</c>, <c>component</c>, and <c>deployment</c>; see the README there; the description
///     theories are in the partial file <c>PlantUmlReferenceShapeTests.Description.cs</c>).
/// </summary>
/// <remarks>
///     The library lays these diagrams out with dagre instead of Graphviz, so absolute positions and the picture size
///     differ and are not compared. What is compared is everything local to an element: the set of entities, clusters,
///     and notes; the size of every entity box (within 1.5 pixels or 3 %), its fill, outline color and width; the
///     offset of every text from the box's top-left corner (within 1.5 pixels, matched by content in document order);
///     the number of spots and separator lines; the size, the fill, and the offset of every visibility icon; the offset
///     of every cluster title and stereotype from the cluster's outline, and whether the title of a composite state is
///     bold; the size, the colors, and the texts of every circle and diamond of a class diagram; and, per
///     link, its line style, color, and width, the shapes of its ends (their kind, fill, width, size, and distance from each other, within 0.5 pixels), and its
///     labels.
/// </remarks>
public partial class PlantUmlReferenceShapeTests
{
    /// <summary>The tolerance of an offset, in pixels.</summary>
    private const double Tolerance = 1.5;

    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     Gets the names of the fixtures of a diagram type.
    /// </summary>
    /// <param name="type">The type folder (<c>class</c>, <c>object</c>).</param>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> FixturesOf(string type)
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", type), "*.puml").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>
    ///     Gets the pages of the class and object fixtures as type and name pairs.
    /// </summary>
    /// <returns>The pairs.</returns>
    public static TheoryData<string, string> GraphFixtures()
    {
        var data = new TheoryData<string, string>();
        foreach (var type in new[] { "class", "object" })
        {
            foreach (string name in PlantUmlReferenceMarkTests.PagesOf(type))
            {
                data.Add(type, name);
            }
        }

        return data;
    }

    /// <summary>
    ///     Validates that every class and object fixture has a reference golden and every golden has its fixture.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="minimum">The smallest number of fixtures.</param>
    [Theory]
    [InlineData("class", 12)]
    [InlineData("object", 4)]
    [InlineData("state", 10)]
    [InlineData("usecase", 7)]
    [InlineData("component", 8)]
    [InlineData("deployment", 6)]
    public void PlantUml_Graph_ReferenceGoldens_CoverEveryFixture(string type, int minimum)
    {
        // Arrange
        var fixtures = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", type), "*.puml").Select(Path.GetFileNameWithoutExtension).ToList();
        var goldens = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "reference", type), "*.svg").Select(f => PlantUmlReferenceMarkTests.DiagramOf(Path.GetFileNameWithoutExtension(f))).ToList();

        // Act
        var missing = fixtures.Except(goldens).ToList();
        var orphans = goldens.Except(fixtures).ToList();

        // Assert
        Assert.Empty(missing);
        Assert.Empty(orphans);
        Assert.True(fixtures.Count >= minimum);
    }

    /// <summary>
    ///     Validates that the entities of a fixture are PlantUML's, and that every entity box has
    ///     PlantUML's size, colors, texts, spots, icons, and separators; that an element of another kind of diagram is
    ///     the one PlantUML draws; and that a package without members is PlantUML's small folder or the element with its
    ///     shape.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(GraphFixtures))]
    public void PlantUml_Graph_ReferenceEntities_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, model) = Load(type, name);
        var empty = model.Packages.Where(p => !p.HasMembers).ToList();
        var frames = Groups(golden, "entity").Where(g => empty.Exists(p => p.Id == QualifiedName(g))).ToList();
        var mixed = MixedGroups(golden, model);
        var entities = Groups(golden, "entity").Except(frames).Except(mixed.Keys).Where(g => FirstShape(g)?.Name.LocalName == "rect").ToList();

        // Act
        var boxes = scene.Items.OfType<ScenePath>().Where(p => p.Role == "class").ToList();

        // Assert: the same entities
        Assert.Equal(entities.Select(QualifiedName).Order(StringComparer.Ordinal), boxes.Select(b => b.Id!).Order(StringComparer.Ordinal));
        foreach (var group in entities)
        {
            AssertEntity(group, scene, QualifiedName(group));
        }

        // The elements of other kinds
        Assert.Equal(model.Entities.Count(e => e.Kind is ClassKind.Element or ClassKind.State), mixed.Count);
        foreach (var (group, entity) in mixed)
        {
            if (entity.Kind == ClassKind.State)
            {
                AssertState(group, scene, entity.Id);
            }
            else
            {
                AssertDescriptionElement(group, scene, entity.Id);
            }
        }

        // The packages without members: PlantUML writes the folders without a group, like the notes on members (and also the
        // main frame, which has no line below its name)
        var folders = golden.Descendants(Svg + "path")
            .Where(p => p.Parent!.Attribute("font-family") is not null && p.ElementsAfterSelf().FirstOrDefault()?.Name == Svg + "line")
            .ToList();
        Assert.Equal(empty.Count, frames.Count + folders.Count);
        Assert.All(frames, group => AssertDescriptionElement(group, scene, QualifiedName(group)));
        Assert.All(folders, folder => AssertEmptyPackage(folder, scene, empty.Single(p => p.Title == folder.ElementsAfterSelf(Svg + "text").First().Value).Id));
    }

    /// <summary>
    ///     Gets the groups of the elements of other kinds in a class golden.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="model">The model.</param>
    /// <returns>The groups and their entities.</returns>
    private static Dictionary<XElement, ClassEntity> MixedGroups(XDocument golden, ClassModel model)
    {
        var mixed = model.Entities.Where(e => e.Kind is ClassKind.Element or ClassKind.State).ToDictionary(e => e.Id, StringComparer.Ordinal);
        return Groups(golden, "entity").Where(g => mixed.ContainsKey(QualifiedName(g))).ToDictionary(g => g, g => mixed[QualifiedName(g)]);
    }

    /// <summary>
    ///     Validates that the circles, diamonds and points of a class fixture are PlantUML's: the circle with its colors, its
    ///     name below it, and its stereotypes above it, and the diamonds (PlantUML writes a group for <c>diamond A</c>
    ///     but not for <c>&lt;&gt; A</c>) with their size and colors.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(GraphFixtures))]
    public void PlantUml_Graph_ReferenceCirclesAndDiamonds_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, model) = Load(type, name);
        var frames = model.Packages.Where(p => !p.HasMembers).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var lollipops = model.Entities.Where(e => e.Kind is ClassKind.Lollipop or ClassKind.HalfLollipop).ToDictionary(e => e.Id, StringComparer.Ordinal);
        var circles = Groups(golden, "entity").Except(MixedGroups(golden, model).Keys)
            .Where(g => FirstShape(g) is null && g.Element(Svg + "ellipse") is not null && !lollipops.ContainsKey(QualifiedName(g))).ToList();
        var diamonds = golden.Descendants(Svg + "polygon")
            .Where(p => (string?)p.Parent!.Attribute("class") == "entity" ? FirstShape(p.Parent!) == p && !frames.Contains(QualifiedName(p.Parent!)) : p.Parent!.Attribute("class") is null && p.Parent!.Attribute("data-visibility-modifier") is null)
            .ToList();

        // Act
        var drawnDiamonds = scene.Items.OfType<ScenePath>().Where(p => p.Role == "class-diamond").ToList();

        // Assert
        Assert.Equal(
            circles.Select(QualifiedName).Order(StringComparer.Ordinal),
            model.Entities.Where(e => e.Kind == ClassKind.Circle).Select(e => e.Id).Order(StringComparer.Ordinal));
        foreach (var group in circles)
        {
            AssertCircle(group, scene, QualifiedName(group));
        }

        // The circles on a line
        Assert.All(Groups(golden, "entity").Where(g => lollipops.ContainsKey(QualifiedName(g))), group => AssertLollipop(group, scene, lollipops[QualifiedName(group)]));

        // The points of the association classes, without a group in PlantUML's picture
        var points = golden.Descendants(Svg + "ellipse").Where(e => e.Parent!.Attribute("class") is null && Number(e, "rx") == 2).ToList();
        var drawnPoints = scene.Items.OfType<ScenePath>().Where(p => p.Role == "link-point").ToList();
        Assert.Equal((points.Count, points.Count), (model.Points.Count, drawnPoints.Count));
        Assert.All(points.Zip(drawnPoints), pair =>
        {
            var bounds = Scene.BoundsOf([pair.Second])!.Value;
            AssertClose(4, bounds.Width, $"{pair.Second.Id} width");
            AssertClose(4, bounds.Height, $"{pair.Second.Id} height");
            Assert.Equal((Color((string)pair.First.Attribute("fill")!), Color(StyleOf(pair.First, "stroke")!)), (pair.Second.Fill, pair.Second.Stroke!.Color));
        });

        Assert.Equal(model.Entities.Count(e => e.Kind == ClassKind.Diamond), drawnDiamonds.Count);
        Assert.Equal(diamonds.Count, drawnDiamonds.Count);
        Assert.All(diamonds, polygon => Assert.All(drawnDiamonds, drawn => AssertDiamond(polygon, drawn, name)));
    }

    /// <summary>
    ///     Validates that the clusters of a fixture are PlantUML's, with its outline and colors, and that every title and
    ///     stereotype is where PlantUML puts it relative to the cluster's outline.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(GraphFixtures))]
    public void PlantUml_Graph_ReferenceClusters_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, _) = Load(type, name);

        // Act / Assert
        AssertClusters(golden, scene);
    }

    /// <summary>
    ///     Validates that the links of a fixture have PlantUML's line styles, decorations, and labels: the links are
    ///     matched by their ends, and every decoration polygon is congruent with PlantUML's.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(GraphFixtures))]
    public void PlantUml_Graph_ReferenceLinks_MatchPlantUml(string type, string name)
    {
        // Arrange
        var (golden, scene, model) = Load(type, name);
        var names = Groups(golden, "entity").Concat(Groups(golden, "cluster")).ToDictionary(g => (string)g.Attribute("id")!, QualifiedName, StringComparer.Ordinal);
        var links = Groups(golden, "link").Except(Ties(golden)).ToList();

        // (PlantUML writes no group for a diamond '<> A' and for the folder of a package without members, so a link names
        // an end that no group has; a linked one is the first of its fixture. The points of the association classes have no
        // group either: they are in the order of the statements)
        var points = links.SelectMany(l => new[] { (string)l.Attribute("data-entity-1")!, (string)l.Attribute("data-entity-2")! })
            .Where(id => model.Points.Count > 0 && !names.ContainsKey(id)).Distinct().Order(StringComparer.Ordinal).ToList();
        Assert.Equal(model.Points.Count, points.Count);
        string NameOf(XElement link, string end) => names.GetValueOrDefault((string)link.Attribute(end)!)
            ?? model.Points.ElementAtOrDefault(points.IndexOf((string)link.Attribute(end)!))?.Id
            ?? (model.Entities.Where(e => e.Kind == ClassKind.Diamond).Concat<ClassNode>(model.Packages.Where(p => !p.HasMembers)).First(n => !names.ContainsValue(n.Id)).Id);

        // Act
        var drawn = model.Links.Where(l => scene.Items.Any(i => i.Role == "link" && i.Id == l.Id)).ToList();

        // Assert: one drawn link per golden link, matched by its ends (PlantUML writes an up or left link reversed)
        Assert.Equal(links.Count, drawn.Count);
        var unmatched = drawn.ToList();
        foreach (var link in links)
        {
            var from = NameOf(link, "data-entity-1");
            var to = NameOf(link, "data-entity-2");
            var match = unmatched.FirstOrDefault(l => l.From.Id == from && l.To.Id == to) ?? unmatched.FirstOrDefault(l => l.From.Id == to && l.To.Id == from);
            Assert.True(match is not null, $"no link from {from} to {to}");
            unmatched.Remove(match);
            AssertLink(link, scene, match.Id, match.Direction is LinkDirection.Up or LinkDirection.Left);
        }
    }

    /// <summary>
    ///     Validates that the states, pseudo-states, and composite states of a state fixture are PlantUML's, and
    ///     that each has PlantUML's shape: the size, colors, line, and text offsets of a state box; the header line,
    ///     title offset, and region separators of a composite state; the outline and the texts of a frame; the radii and colors of the start and end circles;
    ///     and the size and colors of a choice diamond.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(StateFixtures))]
    public void PlantUml_State_ReferenceElements_MatchPlantUml(string name)
    {
        // Arrange
        var (golden, scene, model) = LoadState(name);
        var groups = StateGroups(golden).ToList();

        // Act
        var grouped = groups.Where(g => !IsNote(g)).Select(QualifiedName).ToHashSet(StringComparer.Ordinal);

        // Assert: PlantUML's elements are drawn, and the others are those PlantUML draws without a group
        Assert.All(grouped, id => Assert.Contains(model.Elements, e => e.Id == id));
        foreach (var element in model.Elements.Where(e => !grouped.Contains(e.Id)))
        {
            if (HidesOrRemoves(model.Visibility) && !scene.Items.Any(i => i.Id == element.Id))
            {
                continue;
            }

            if (element.Kind >= StateKind.EntryPoint)
            {
                AssertUngroupedState(golden, scene, element);
                continue;
            }

            Assert.True(
                element.Kind is StateKind.History or StateKind.DeepHistory or StateKind.ForkJoin || (model.HideEmptyDescription && element.Kind == StateKind.State && element.Descriptions.Count == 0 && !element.IsComposite),
                $"{element.Id} has no group in PlantUML's picture");
        }

        Assert.Equal(golden.Descendants(Svg + "rect").Count(IsBar), model.Elements.Count(e => e.Kind == StateKind.ForkJoin));
        foreach (var group in groups.Where(g => !IsNote(g)))
        {
            var id = QualifiedName(group);
            var element = model.Elements.Single(e => e.Id == id);
            if (element.IsFrame && element.IsCluster)
            {
                AssertCluster(group, scene, id);
                continue;
            }

            if (element.IsFrame)
            {
                AssertDescriptionElement(group, scene, id);
                continue;
            }

            if (element.IsCluster)
            {
                AssertComposite(group, scene, id, model.Elements.Any(e => e.Border is not null && e.Region!.Owner == element));
                continue;
            }

            switch ((string?)group.Attribute("class"))
            {
                case "start_entity":
                    AssertCircles(group, scene, id, "state-start");
                    break;
                case "end_entity":
                    AssertCircles(group, scene, id, "state-end");
                    break;
                default:
                    if (element.Table is not null)
                    {
                        AssertEntity(group, scene, id);
                    }
                    else if (FirstShape(group)!.Name.LocalName == "polygon")
                    {
                        AssertChoice(group, scene, id);
                    }
                    else
                    {
                        AssertState(group, scene, id);
                    }

                    break;
            }
        }
    }

    /// <summary>
    ///     Validates that the transitions of a state fixture have PlantUML's line styles, arrow heads, and labels: the
    ///     transitions between elements that PlantUML groups are matched by their ends.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(StateFixtures))]
    public void PlantUml_State_ReferenceLinks_MatchPlantUml(string name)
    {
        // Arrange
        var (golden, scene, model) = LoadState(name);
        var names = StateGroups(golden).Where(g => g.Attribute("id") is not null).ToDictionary(g => (string)g.Attribute("id")!, QualifiedName, StringComparer.Ordinal);
        var links = Groups(golden, "link").Except(Ties(golden)).ToList();

        // Act
        var drawn = model.Transitions.Where(t => scene.Items.Any(i => i.Role == "link" && i.Id == t.Id)).ToList();

        // Assert: one drawn transition per golden link; those between grouped elements matched by their ends
        Assert.Equal(links.Count, drawn.Count);
        var unmatched = drawn.ToList();
        foreach (var link in links)
        {
            if (!names.TryGetValue((string)link.Attribute("data-entity-1")!, out var from) || !names.TryGetValue((string)link.Attribute("data-entity-2")!, out var to))
            {
                continue;
            }

            var match = unmatched.FirstOrDefault(t => t.From.Id == from && t.To.Id == to) ?? unmatched.FirstOrDefault(t => t.From.Id == to && t.To.Id == from);
            Assert.True(match is not null, $"no transition from {from} to {to}");
            unmatched.Remove(match);
            AssertLink(link, scene, match.Id, match.Direction is LinkDirection.Up or LinkDirection.Left);
        }
    }

    /// <summary>
    ///     Decides whether a diagram hides or removes elements, so that PlantUML's picture need not have all of them.
    /// </summary>
    /// <param name="visibility">The statements of the diagram.</param>
    /// <returns>True when it does.</returns>
    private static bool HidesOrRemoves(SvekVisibility visibility) => visibility.Hides.Count + visibility.Removes.Count > 0;

    /// <summary>
    ///     Gets the state fixtures.
    /// </summary>
    /// <returns>The names.</returns>
    public static TheoryData<string> StateFixtures() => FixturesOf("state");

    /// <summary>
    ///     Loads a state fixture, its golden, and our scene and model.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    /// <returns>The golden, the scene, and the model.</returns>
    private static (XDocument Golden, Scene Scene, StateModel Model) LoadState(string name)
    {
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", name + ".puml"));
        var golden = PlantUmlReferenceMarkTests.LoadGolden("state", name);
        var document = PlantUmlDocument.Parse(text);
        var scene = document.LayoutScene();
        var model = Assert.IsType<StateModel>(document.Diagram);
        UseOurIds(golden, model.Elements.Select(e => e.Id));
        return (golden, scene, model);
    }

    /// <summary>
    ///     Gets the groups of the elements of a state golden: entities (states, notes, composite states laid out on
    ///     their own), clusters (composite states that transitions cross), and the start and end circles.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <returns>The groups.</returns>
    private static IEnumerable<XElement> StateGroups(XDocument golden) =>
        golden.Descendants(Svg + "g").Where(g => (string?)g.Attribute("class") is "entity" or "cluster" or "start_entity" or "end_entity");

    /// <summary>
    ///     Decides whether a golden group is a note (its second path is the fold).
    /// </summary>
    /// <param name="group">The group.</param>
    /// <returns>True when it is.</returns>
    private static bool IsNote(XElement group) => group.Elements(Svg + "path").Any(IsFold);

    /// <summary>
    ///     Compares a state box with PlantUML's: size, colors, the line under the name, and the text offsets.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The state id.</param>
    private static void AssertState(XElement group, Scene scene, string id)
    {
        var rect = group.Element(Svg + "rect")!;
        var items = scene.Items.Where(i => i.Id == id).ToList();
        var box = items.OfType<ScenePath>().Single(p => p.Role == "state");
        var bounds = Scene.BoundsOf([box])!.Value;
        var (x, y) = (Number(rect, "x"), Number(rect, "y"));
        AssertSize(Number(rect, "width"), bounds.Width, $"{id} width");
        AssertSize(Number(rect, "height"), bounds.Height, $"{id} height");
        Assert.Equal(Color((string)rect.Attribute("fill")!), box.Fill);
        Assert.Equal(Color(StyleOf(rect, "stroke")!), box.Stroke!.Color);
        Assert.Equal(double.Parse(StyleOf(rect, "stroke-width")!, CultureInfo.InvariantCulture), box.Stroke.Width);
        Assert.Equal(group.Elements(Svg + "line").Count(), items.Count(i => i.Role is "state-separator" or "state-rule"));
        if (group.Element(Svg + "line") is { } line)
        {
            var drawn = Scene.BoundsOf([items.First(i => i.Role == "state-separator")])!.Value;
            AssertClose(Number(line, "y1") - y, drawn.Y - bounds.Y, $"{id} line y");
        }

        var texts = Texts(items).ToList();
        foreach (var expected in group.Elements(Svg + "text"))
        {
            var match = texts.FirstOrDefault(t => TextOf(t) == expected.Value);
            Assert.True(match is not null, $"{id}: no text '{expected.Value}'");
            texts.Remove(match);
            AssertClose(Number(expected, "x") - x, match.X - bounds.X, $"{id} '{expected.Value}' x");
            AssertClose(Number(expected, "y") - y, match.Baseline - bounds.Y, $"{id} '{expected.Value}' y");
        }

        Assert.Empty(texts);
    }

    /// <summary>
    ///     Decides whether a golden rectangle is the bar of a fork or a join, which has no group.
    /// </summary>
    /// <param name="rect">The rectangle.</param>
    /// <returns>True when it is.</returns>
    private static bool IsBar(XElement rect) => (Number(rect, "width"), Number(rect, "height")) is (80, 8) or (8, 80);

    /// <summary>
    ///     Compares a point, a pin, an expansion, or a received signal, which PlantUML draws without a group, with
    ///     PlantUML's: every shape with its size, place and colors, and every line of the name with its place.
    /// </summary>
    /// <remarks>
    ///     The shapes of a received signal stand before its name, those of the others after it.
    /// </remarks>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="element">The element.</param>
    private static void AssertUngroupedState(XDocument golden, Scene scene, StateElement element)
    {
        var items = scene.Items.Where(i => i.Id == element.Id).ToList();
        var (drawn, texts) = (items.OfType<ScenePath>().ToList(), Texts(items).ToList());
        var signal = element.Kind == StateKind.ReceivedSignal;
        var first = golden.Descendants(Svg + "text").Single(t => t.Value == TextOf(texts[0]) && (string?)t.Parent!.Attribute("class") != "link"
            && (signal ? t.PreviousNode : t.ElementsAfterSelf().SkipWhile(e => e.Name == Svg + "text").FirstOrDefault()) is XElement { Name.LocalName: "rect" or "ellipse" or "path" } shape
            && StyleOf(shape, "stroke") is not null);
        var expected = first.ElementsAfterSelf().Prepend(first).TakeWhile(e => e.Name == Svg + "text").ToList();
        var shapes = signal
            ? first.ElementsBeforeSelf().TakeLast(2).ToList()
            : expected[^1].ElementsAfterSelf().Take(1).Concat(expected[^1].ElementsAfterSelf().Skip(1).TakeWhile(e => e.Name == Svg + "line")).ToList();
        var (corner, ours) = (ShapeBounds(shapes[0]), Bounds(drawn[0]));

        Assert.Equal(shapes.Count, drawn.Count);
        foreach (var (shape, path) in shapes.Zip(drawn))
        {
            var (box, actual) = (ShapeBounds(shape), Bounds(path));
            AssertClose(box.X - corner.X, actual.X - ours.X, $"{element.Id} shape x");
            AssertClose(box.Y - corner.Y, actual.Y - ours.Y, $"{element.Id} shape y");
            AssertClose(box.Width, actual.Width, $"{element.Id} shape width");
            AssertClose(box.Height, actual.Height, $"{element.Id} shape height");
            Assert.Equal(shape.Attribute("fill") is not { Value: not "none" } fill ? null : Color(fill.Value), path.Fill);
            Assert.Equal(Color(StyleOf(shape, "stroke")!), path.Stroke!.Color);
            Assert.Equal(double.Parse(StyleOf(shape, "stroke-width")!, CultureInfo.InvariantCulture), path.Stroke.Width);
        }

        Assert.Equal(expected.Select(t => t.Value), texts.Select(TextOf));
        foreach (var (text, match) in expected.Zip(texts))
        {
            AssertClose(Number(text, "x") - corner.X, match.X - ours.X, $"{element.Id} '{text.Value}' x");
            AssertClose(Number(text, "y") - corner.Y, match.Baseline - ours.Y, $"{element.Id} '{text.Value}' y");
        }
    }

    /// <summary>
    ///     Compares a composite state with PlantUML's: the header line under the name, the title offset from the middle
    ///     and the top, the outline colors, and the number of region separators.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The composite state id.</param>
    /// <param name="hasPoints">Whether points or pins stand on its border: PlantUML then moves the border, but not the title.</param>
    private static void AssertComposite(XElement group, Scene scene, string id, bool hasPoints)
    {
        var rect = group.Element(Svg + "rect")!;
        var (y, width) = (Number(rect, "y"), Number(rect, "width"));
        var shapes = scene.Items.OfType<ScenePath>().Where(p => p.Role == "cluster" && p.Id == id).ToList();
        var outline = Scene.BoundsOf([shapes[1]])!.Value;

        // PlantUML draws a composite state that transitions cross (a "cluster" group) with its title at the top and the
        // line 5 higher than one laid out on its own; the library draws both like the latter
        var autonomous = (string?)group.Attribute("class") == "entity";
        var header = group.Elements(Svg + "line").First(l => StyleOf(l, "stroke-dasharray") is null);
        AssertClose(Number(header, "y1") - y + (autonomous ? 0 : StateRenderer.Margin), Scene.BoundsOf([shapes[2]])!.Value.Y - outline.Y, $"{id} header line");
        Assert.Equal(Color(StyleOf(rect, "stroke")!), shapes[1].Stroke!.Color);
        Assert.Equal(double.Parse(StyleOf(rect, "stroke-width")!, CultureInfo.InvariantCulture), shapes[1].Stroke!.Width);
        var title = group.Elements(Svg + "text").First();
        var drawn = Texts(scene.Items).Single(t => t.Role == "cluster-title" && t.Id == id);
        Assert.Equal(title.Value, TextOf(drawn));
        Assert.Equal((string?)title.Attribute("font-weight") == "700", drawn.Runs[0].Font.Bold);
        AssertTitleX(Number(title, "x") - Number(rect, "x"), width, drawn, outline, id);
        if (!hasPoints)
        {
            AssertClose(Number(title, "y") - y + (autonomous ? 0 : StateRenderer.Margin), drawn.Baseline - outline.Y, $"{id} title y");
        }

        Assert.Equal(
            group.Elements(Svg + "line").Count(l => StyleOf(l, "stroke-dasharray") is not null),
            scene.Items.Count(i => i.Role == "cluster-separator" && i.Id == id));
    }

    /// <summary>
    ///     Compares the circles of a start or an end with PlantUML's: the same number, radii, and colors.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The id.</param>
    /// <param name="role">The role of the circles.</param>
    private static void AssertCircles(XElement group, Scene scene, string id, string role)
    {
        var expected = group.Elements(Svg + "ellipse").ToList();
        var drawn = scene.Items.OfType<ScenePath>().Where(p => p.Role == role && p.Id == id).ToList();
        Assert.Equal(expected.Count, drawn.Count);
        for (var k = 0; k < expected.Count; k++)
        {
            AssertClose(Number(expected[k], "rx") * 2, Scene.BoundsOf([drawn[k]])!.Value.Width, $"{id} circle {k}");
            var fill = (string)expected[k].Attribute("fill")!;
            Assert.Equal(fill == "none" ? null : Color(fill), drawn[k].Fill);
            Assert.Equal(Color(StyleOf(expected[k], "stroke")!), drawn[k].Stroke!.Color);
        }
    }

    /// <summary>
    ///     Compares a choice diamond with PlantUML's: its size and colors.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The id.</param>
    private static void AssertChoice(XElement group, Scene scene, string id)
    {
        AssertDiamond(group.Element(Svg + "polygon")!, scene.Items.OfType<ScenePath>().Single(p => p.Role == "state-choice" && p.Id == id), id);
    }

    /// <summary>
    ///     Compares a diamond with PlantUML's: its size and colors.
    /// </summary>
    /// <param name="polygon">The golden polygon.</param>
    /// <param name="drawn">Our diamond.</param>
    /// <param name="id">The id.</param>
    private static void AssertDiamond(XElement polygon, ScenePath drawn, string id)
    {
        var points = Points((string)polygon.Attribute("points")!);
        var bounds = Scene.BoundsOf([drawn])!.Value;
        AssertSize(points.Max(p => p.X) - points.Min(p => p.X), bounds.Width, $"{id} width");
        AssertSize(points.Max(p => p.Y) - points.Min(p => p.Y), bounds.Height, $"{id} height");
        Assert.Equal(Color((string)polygon.Attribute("fill")!), drawn.Fill);
        Assert.Equal(Color(StyleOf(polygon, "stroke")!), drawn.Stroke!.Color);
        Assert.Equal(double.Parse(StyleOf(polygon, "stroke-width")!, CultureInfo.InvariantCulture), drawn.Stroke.Width);
    }

    /// <summary>
    ///     Compares a circle of a class diagram with PlantUML's: its radius, its colors, and the offsets of its texts from
    ///     its middle.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The id.</param>
    private static void AssertCircle(XElement group, Scene scene, string id)
    {
        var ellipse = group.Element(Svg + "ellipse")!;
        var drawn = scene.Items.OfType<ScenePath>().Single(p => p.Role == "description" && p.Id == id);
        var bounds = Scene.BoundsOf([drawn])!.Value;
        AssertClose(Number(ellipse, "rx") * 2, bounds.Width, $"{id} width");
        AssertClose(Number(ellipse, "ry") * 2, bounds.Height, $"{id} height");
        Assert.Equal(Color((string)ellipse.Attribute("fill")!), drawn.Fill);
        Assert.Equal(Color(StyleOf(ellipse, "stroke")!), drawn.Stroke!.Color);
        Assert.Equal(double.Parse(StyleOf(ellipse, "stroke-width")!, CultureInfo.InvariantCulture), drawn.Stroke.Width);
        var texts = scene.Items.OfType<SceneText>().Where(t => t.Id == id).ToList();
        var expected = group.Elements(Svg + "text").ToList();
        Assert.Equal(expected.Select(t => t.Value).Order(StringComparer.Ordinal), texts.Select(TextOf).Order(StringComparer.Ordinal));
        foreach (var text in expected)
        {
            var match = texts.Single(t => TextOf(t) == text.Value);
            AssertClose(Number(text, "x") - Number(ellipse, "cx"), match.X - (bounds.X + (bounds.Width / 2)), $"{id} '{text.Value}' x");
            AssertClose(Number(text, "y") - Number(ellipse, "cy"), match.Baseline - (bounds.Y + (bounds.Height / 2)), $"{id} '{text.Value}' y");
            Assert.All(match.Runs, run => Assert.Equal(Color((string)text.Attribute("fill")!), run.Color));
        }
    }

    /// <summary>
    ///     Compares a circle on a line with PlantUML's: its size, its colors, and the offset of its name, which PlantUML
    ///     writes after the group. PlantUML's own layout turns no half circle to its line, and its name is below a circle
    ///     that is above its element; ours is above it.
    /// </summary>
    /// <param name="group">The golden group.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="circle">The circle.</param>
    private static void AssertLollipop(XElement group, Scene scene, ClassEntity circle)
    {
        var drawn = scene.Items.OfType<ScenePath>().Single(p => p.Role == "class-lollipop" && p.Id == circle.Id);
        var bounds = Scene.BoundsOf([drawn])!.Value;
        var (middle, centerY) = (bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
        var shape = group.Elements().Single();
        double x;
        double y;
        if (circle.Kind == ClassKind.HalfLollipop)
        {
            // M61.5,78 A5,5 0 0 0 61.5 68
            var numbers = Regex.Matches((string)shape.Attribute("d")!, @"[\d.]+").Select(m => double.Parse(m.Value, CultureInfo.InvariantCulture)).ToList();
            (x, y) = (numbers[0], (numbers[1] + numbers[^1]) / 2);
            AssertClose(numbers[1] - numbers[^1], Math.Max(bounds.Width, bounds.Height), $"{circle.Id} chord");
            AssertClose(numbers[2], Math.Min(bounds.Width, bounds.Height), $"{circle.Id} depth");
            centerY = circle.LineSide == LinkDirection.Up ? bounds.Bottom : centerY;
            middle = circle.LineSide switch { LinkDirection.Left => bounds.Right, LinkDirection.Right => bounds.X, _ => middle };
        }
        else
        {
            (x, y) = (Number(shape, "cx"), Number(shape, "cy"));
            AssertClose(Number(shape, "rx") * 2, bounds.Width, $"{circle.Id} width");
            AssertClose(Number(shape, "ry") * 2, bounds.Height, $"{circle.Id} height");
        }

        Assert.Equal((Color((string)shape.Attribute("fill")!), Color(StyleOf(shape, "stroke")!)), (drawn.Fill, drawn.Stroke!.Color));
        Assert.Equal(double.Parse(StyleOf(shape, "stroke-width")!, CultureInfo.InvariantCulture), drawn.Stroke.Width);
        var expected = group.ElementsAfterSelf(Svg + "text").First();
        var name = scene.Items.OfType<SceneText>().Single(t => t.Id == circle.Id);
        Assert.Equal(expected.Value, TextOf(name));
        Assert.All(name.Runs, run => Assert.Equal(Color((string)expected.Attribute("fill")!), run.Color));
        AssertClose(Number(expected, "x") - x, name.Box.X - middle, $"{circle.Id} name x");
        if (circle.LineSide == LinkDirection.Down)
        {
            Assert.True(name.Box.Bottom <= bounds.Y, $"{circle.Id} name above");
        }
        else
        {
            AssertClose(Number(expected, "y") - y, name.Baseline - centerY, $"{circle.Id} name y");
        }
    }

    /// <summary>
    ///     Loads a fixture, its golden, and our scene and model.
    /// </summary>
    /// <param name="type">The type folder.</param>
    /// <param name="name">The fixture name.</param>
    /// <returns>The golden, the scene, and the model.</returns>
    private static (XDocument Golden, Scene Scene, ClassModel Model) Load(string type, string name)
    {
        var (golden, scene, diagram) = PlantUmlReferenceMarkTests.Load(type, name);
        var model = Assert.IsType<ClassModel>(diagram);
        RestoreNames(golden, "frame\n");

        // PlantUML names a circle on a line after its element, with a number of its own (Alol2); the numbers go up
        var circles = Groups(golden, "entity").Where(g => IsLollipop(QualifiedName(g))).OrderBy(g => ((string)g.Attribute("id")!).Length).ThenBy(g => (string)g.Attribute("id")!, StringComparer.Ordinal).ToList();
        var ours = model.Entities.Where(e => e.Kind is ClassKind.Lollipop or ClassKind.HalfLollipop).ToList();
        Assert.Equal(ours.Count, circles.Count);
        Assert.All(circles.Zip(ours), pair => pair.First.SetAttributeValue("data-qualified-name", pair.Second.Id));
        UseOurIds(golden, model.Entities.Select(e => e.Id).Concat(model.Packages.Select(p => p.Id)));
        return (golden, scene, model);
    }

    /// <summary>
    ///     Decides whether a name is PlantUML's name of a circle on a line.
    /// </summary>
    /// <param name="name">The qualified name.</param>
    /// <returns>True when it is.</returns>
    private static bool IsLollipop(string name) => Regex.IsMatch(name, @"lol\d+$");

    /// <summary>
    ///     Gives the groups of a golden our ids. PlantUML writes a dot for most characters of a name that are no letters
    ///     (<c>Ready?</c> is <c>Ready.</c>).
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="ids">Our ids.</param>
    private static void UseOurIds(XDocument golden, IEnumerable<string> ids)
    {
        var written = ids.ToLookup(id => string.Concat(id.Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' or ' ' ? c : '.')), StringComparer.Ordinal);
        foreach (var name in golden.Descendants().Attributes("data-qualified-name"))
        {
            name.Value = written[name.Value].FirstOrDefault() ?? name.Value;
        }
    }

    /// <summary>
    ///     Gives the frames without a name in a golden the ids that the library has for them: PlantUML names one by its
    ///     stereotype, with dots for the angles (<c>..screen..</c>), or by a number of its own (<c>..35</c>).
    /// </summary>
    /// <param name="golden">The golden, changed in place.</param>
    /// <param name="prefix">What the library writes before the number of a frame without a name.</param>
    private static void RestoreNames(XDocument golden, string prefix)
    {
        var numbers = new List<string>();
        foreach (var name in golden.Descendants().Attributes("data-qualified-name"))
        {
            name.Value = Regex.Replace(name.Value, @"^\.\.(?:(\d+)|(\w+)\.\.)(?=\.|$)", match =>
            {
                if (match.Groups[2].Success)
                {
                    return $"<<{match.Groups[2].Value}>>";
                }

                if (!numbers.Contains(match.Value))
                {
                    numbers.Add(match.Value);
                }

                return prefix + (numbers.IndexOf(match.Value) + 1).ToString(CultureInfo.InvariantCulture);
            });
        }
    }

    /// <summary>
    ///     Compares the folder of a package without members with PlantUML's, which has no group: its size, colors and
    ///     line, the line under the tab, and the offset of the title and of every stereotype.
    /// </summary>
    /// <param name="folder">The golden outline; its line and its texts follow it.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The package id.</param>
    private static void AssertEmptyPackage(XElement folder, Scene scene, string id)
    {
        var items = scene.Items.Where(i => i.Id == id).ToList();
        var shapes = items.OfType<ScenePath>().ToList();
        Assert.Equal(["class-package", "class-package"], shapes.Select(s => s.Role));
        var (expected, actual) = (ShapeBounds(folder), Bounds(shapes[0]));
        AssertSize(expected.Width, actual.Width, $"{id} width");
        AssertSize(expected.Height, actual.Height, $"{id} height");
        AssertOutline(folder, shapes[0], id);
        Assert.Equal(StyleOf(folder, "stroke-dasharray") is not null, shapes[0].Stroke!.Dash is not null);
        var line = folder.ElementsAfterSelf().First();
        AssertClose(Number(line, "y1") - expected.Y, Bounds(shapes[1]).Y - actual.Y, $"{id} line y");
        AssertClose(Number(line, "x2") - expected.X, Bounds(shapes[1]).X + Bounds(shapes[1]).Width - actual.X, $"{id} line right");
        var texts = Texts(items).ToList();
        foreach (var text in folder.ElementsAfterSelf().Skip(1).TakeWhile(e => e.Name.LocalName == "text"))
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
    ///     Compares one entity box with PlantUML's.
    /// </summary>
    /// <param name="group">The golden group of the entity.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The entity id.</param>
    private static void AssertEntity(XElement group, Scene scene, string id)
    {
        var rect = group.Element(Svg + "rect")!;
        var items = scene.Items.Where(i => i.Id == id).ToList();
        var box = items.OfType<ScenePath>().Single(p => p.Role == "class");
        var bounds = Scene.BoundsOf([box])!.Value;
        var (x, y) = (Number(rect, "x"), Number(rect, "y"));

        // Size and colors
        AssertSize(Number(rect, "width"), bounds.Width, $"{id} width");
        AssertSize(Number(rect, "height"), bounds.Height, $"{id} height");
        Assert.Equal(Color((string)rect.Attribute("fill")!), box.Fill);
        Assert.Equal(Color(StyleOf(rect, "stroke")!), box.Stroke!.Color);
        Assert.Equal(double.Parse(StyleOf(rect, "stroke-width")!, CultureInfo.InvariantCulture), box.Stroke.Width);

        // Every text at its offset from the box, matched by content in order (the spot letter is a path in PlantUML, and
        // an empty text of a JSON table is a blank that Texts leaves out)
        var texts = Texts(items).Where(t => t.Role != "class-spot-text").ToList();
        foreach (var expected in group.Descendants(Svg + "text").Where(t => !string.IsNullOrWhiteSpace(t.Value)))
        {
            var match = texts.FirstOrDefault(t => TextOf(t) == expected.Value);
            Assert.True(match is not null, $"{id}: no text '{expected.Value}'");
            texts.Remove(match);
            AssertClose(Number(expected, "x") - x, match.X - bounds.X, $"{id} '{expected.Value}' x");
            AssertClose(Number(expected, "y") - y, match.Baseline - bounds.Y, $"{id} '{expected.Value}' y");
        }

        Assert.Empty(texts);

        // Every visibility icon at its offset from the box
        var icons = items.OfType<ScenePath>().Where(i => i.Role == "class-icon").ToList();
        var expectedIcons = group.Elements(Svg + "g").Where(g => g.Attribute("data-visibility-modifier") is not null).Select(g => g.Elements().Single()).ToList();
        Assert.Equal(expectedIcons.Count, icons.Count);
        foreach (var (expected, icon) in expectedIcons.Zip(icons))
        {
            var (shape, drawn) = (ShapeBounds(expected), Scene.BoundsOf([icon])!.Value);
            AssertClose(shape.X - x, drawn.X - bounds.X, $"{id} icon x");
            AssertClose(shape.Y - y, drawn.Y - bounds.Y, $"{id} icon y");
            AssertClose(shape.Width, drawn.Width, $"{id} icon width");
            Assert.Equal((string)expected.Attribute("fill")! is var fill and not "none" ? Color(fill) : null, icon.Fill);
        }

        // The same primitives: spots and lines (separators, and the branches and rules of members)
        Assert.Equal(group.Elements(Svg + "ellipse").Count(), items.Count(i => i.Role == "class-spot"));
        Assert.Equal(group.Elements(Svg + "line").Count(HasLength), items.Count(i => i is ScenePath { Segments.Count: 2 }));

        // The rules of a JSON table: each from the same place to the same place
        var rules = items.OfType<ScenePath>().Where(p => p.Role == "json-separator").ToList();
        foreach (var (line, rule) in group.Elements(Svg + "line").Where(HasLength).Zip(rules))
        {
            var drawn = Scene.BoundsOf([rule])!.Value;
            AssertClose(Number(line, "x1") - x, drawn.X - bounds.X, $"{id} rule x");
            AssertClose(Number(line, "y1") - y, drawn.Y - bounds.Y, $"{id} rule y");
            AssertClose(Number(line, "x2") - x, drawn.X + drawn.Width - bounds.X, $"{id} rule right");
            AssertClose(Number(line, "y2") - y, drawn.Y + drawn.Height - bounds.Y, $"{id} rule bottom");
            Assert.Equal(Color(StyleOf(line, "stroke")!), rule.Stroke!.Color);
            Assert.Equal(double.Parse(StyleOf(line, "stroke-width")!, CultureInfo.InvariantCulture), rule.Stroke.Width);
        }

        // The separators, the branches of trees, the tables and the icons at their offsets from the box. Behind the sign of
        // a member with an address, PlantUML draws a box of 20 x 10 in the color of the entity, which nobody sees, and an
        // empty JSON value has lines without a length.
        var parts = PlantUmlReferenceMarkTests.PartsOf(items.Where(i => i.Role != "class-icon")).ConvertAll(p => (p.What, p.Box with { X = p.Box.X - bounds.X, Y = p.Box.Y - bounds.Y }));
        PlantUmlReferenceMarkTests.AssertParts(PlantUmlReferenceMarkTests.PartsOf(group.Elements()).Where(p => p.Box is not ({ Width: 20, Height: 10 } or { Width: 0, Height: 0 })).Select(p => (p.What, p.Box with { X = p.Box.X - x, Y = p.Box.Y - y })).ToList(), parts, Tolerance, id);
        Assert.Empty(parts);
    }

    /// <summary>
    ///     Decides whether a golden line can be seen: PlantUML writes a line from a point to itself for an empty object of
    ///     a JSON table.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True when its ends differ.</returns>
    private static bool HasLength(XElement line) =>
        Number(line, "x1") != Number(line, "x2") || Number(line, "y1") != Number(line, "y2");

    /// <summary>
    ///     Compares one link with PlantUML's: dashed or solid, its color and width, the decorations, and the labels.
    /// </summary>
    /// <param name="link">The golden group of the link.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="id">The id of our link.</param>
    /// <param name="reversed">Whether the link goes up or left: PlantUML draws its ends the other way round.</param>
    private static void AssertLink(XElement link, Scene scene, string id, bool reversed)
    {
        // (the arcs of a socket and the two lines of a cross are paths too)
        var line = link.Elements(Svg + "path").First(p => (string?)p.Attribute("fill") == "none" && (string)p.Attribute("d")! is var d && !d.Contains('A', StringComparison.Ordinal) && d.LastIndexOf('M') == 0);
        var drawnLine = scene.Items.OfType<ScenePath>().Single(p => p.Role == "link" && p.Id == id);
        Assert.Equal(StyleOf(line, "stroke-dasharray"), drawnLine.Stroke?.Dash is { } dash ? string.Join(',', dash) : null);
        Assert.Equal(Color(StyleOf(line, "stroke")!), drawnLine.Stroke!.Color);
        Assert.Equal(double.Parse(StyleOf(line, "stroke-width")!, CultureInfo.InvariantCulture), drawnLine.Stroke.Width);

        // The ends: PlantUML draws the shapes of the first end, then those of the second
        var expected = link.Elements().TakeWhile(e => e != line).SelectMany(EndShapes).ToList();
        var tail = scene.Items.OfType<ScenePath>().Where(p => p.Role == "link-tail" && p.Id == id).Select(EndShapeOf).ToList();
        var head = scene.Items.OfType<ScenePath>().Where(p => p.Role == "link-head" && p.Id == id).Select(EndShapeOf).ToList();
        Assert.True(expected.Count == tail.Count + head.Count, $"{id}: {tail.Count + head.Count} shapes at the ends, PlantUML draws {expected.Count}");
        var (first, second) = reversed ? (head, tail) : (tail, head);
        var difference = EndDifference(expected[..first.Count], first) ?? EndDifference(expected[first.Count..], second);
        Assert.True(difference is null, $"{id}: {difference}");

        // The labels (a note on the link is drawn by the note, not the link)
        var notes = LinkNoteTexts(link).ToHashSet();
        var labels = link.Elements(Svg + "text").Where(t => !notes.Contains(t)).Select(t => t.Value).Order(StringComparer.Ordinal).ToList();
        var drawn = Texts(scene.Items).Where(t => t.Id == id && t.Role.StartsWith("link-", StringComparison.Ordinal)).Select(TextOf);
        Assert.Equal(labels, drawn.Order(StringComparer.Ordinal));
        Assert.Equal(line.ElementsAfterSelf(Svg + "line").Count(IsLevel), scene.Items.Count(i => i is ScenePath && i.Id == id && i.Role is "link-label" or "link-tail-label" or "link-head-label" && Scene.BoundsOf([i]) is { Height: 0, Width: > 0 }));
    }

    /// <summary>
    ///     One shape at an end of a link.
    /// </summary>
    /// <param name="Kind">What it is: a circle, a polygon, a line, or an arc.</param>
    /// <param name="Points">Its corners or ends, or the center of a circle.</param>
    /// <param name="Fill">Its fill; null for a line and an arc, whose fill nobody sees.</param>
    /// <param name="Width">The width of its outline.</param>
    /// <param name="Radius">The radius of a circle.</param>
    private sealed record EndShape(string Kind, List<(double X, double Y)> Points, Rgba32? Fill, double Width, double Radius = 0);

    /// <summary>
    ///     Reads the shapes of a golden element at an end of a link (a cross is one path of two lines).
    /// </summary>
    /// <param name="shape">The golden element.</param>
    /// <returns>The shapes.</returns>
    private static IEnumerable<EndShape> EndShapes(XElement shape)
    {
        var fill = (string?)shape.Attribute("fill") is { } text and not "none" ? Color(text) : (Rgba32?)null;
        var width = double.Parse(StyleOf(shape, "stroke-width")!, CultureInfo.InvariantCulture);
        switch (shape.Name.LocalName)
        {
            case "ellipse":
                return [new EndShape("circle", [(Number(shape, "cx"), Number(shape, "cy"))], fill, width, Number(shape, "rx"))];
            case "line":
                return [new EndShape("line", [(Number(shape, "x1"), Number(shape, "y1")), (Number(shape, "x2"), Number(shape, "y2"))], null, width)];
            case "rect":
                var box = ShapeBounds(shape);
                return [new EndShape("polygon", [(box.X, box.Y), (box.Right, box.Y), (box.Right, box.Bottom), (box.X, box.Bottom)], fill, width)];
            case "polygon":
                return [new EndShape("polygon", Points((string)shape.Attribute("points")!)[..^1], fill, width)];
            default:
                var d = (string)shape.Attribute("d")!;
                return PathPoints(d).Chunk(2).Select(pair => new EndShape(d.Contains('A', StringComparison.Ordinal) ? "arc" : "line", [.. pair], null, width));
        }
    }

    /// <summary>
    ///     Reads one of our shapes at an end of a link.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The shape.</returns>
    private static EndShape EndShapeOf(ScenePath path)
    {
        var points = path.Segments.Where(s => s.Kind != SceneSegmentKind.Close).Select(s => (s.X, s.Y)).ToList();
        var closed = path.Segments[^1].Kind == SceneSegmentKind.Close;
        var width = path.Stroke!.Width;
        if (path.Segments.Any(s => s.Kind == SceneSegmentKind.CubicTo))
        {
            var box = Bounds(path);
            return closed
                ? new EndShape("circle", [(box.X + (box.Width / 2), box.Y + (box.Height / 2))], path.Fill, width, box.Width / 2)
                : new EndShape("arc", [points[0], points[^1]], null, width);
        }

        return new EndShape(closed ? "polygon" : "line", points, path.Fill, width);
    }

    /// <summary>
    ///     Finds the first difference between the shapes at one end of a link in both drawings: their order, kind, fill,
    ///     and width, and within half a pixel their side lengths, radius, and distance from the first shape.
    /// </summary>
    /// <param name="expected">The golden shapes.</param>
    /// <param name="actual">Our shapes, as many.</param>
    /// <returns>The difference, or null.</returns>
    private static string? EndDifference(List<EndShape> expected, List<EndShape> actual)
    {
        static (double X, double Y) Middle(EndShape shape) => (shape.Points.Average(p => p.X), shape.Points.Average(p => p.Y));
        static List<double> Measures(EndShape shape, (double X, double Y) first) =>
            [.. Sides(shape.Points), shape.Radius, Math.Sqrt(Math.Pow(Middle(shape).X - first.X, 2) + Math.Pow(Middle(shape).Y - first.Y, 2))];

        foreach (var (theirs, ours) in expected.Zip(actual))
        {
            var (a, b) = (Measures(theirs, Middle(expected[0])), Measures(ours, Middle(actual[0])));
            if ((theirs.Kind, theirs.Fill, theirs.Width, a.Count) != (ours.Kind, ours.Fill, ours.Width, b.Count) || a.Zip(b).Any(m => Math.Abs(m.First - m.Second) > 0.5))
            {
                return $"{ours.Kind} {ours.Fill} {ours.Width} ({string.Join(", ", b.Select(m => $"{m:0.##}"))}), PlantUML draws {theirs.Kind} {theirs.Fill} {theirs.Width} ({string.Join(", ", a.Select(m => $"{m:0.##}"))})";
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the texts of the note drawn on a golden link: the texts inside the outline before its fold.
    /// </summary>
    /// <param name="link">The golden group of the link.</param>
    /// <returns>The texts of its note.</returns>
    private static IEnumerable<XElement> LinkNoteTexts(XElement link)
    {
        var outline = link.Elements(Svg + "path").FirstOrDefault(IsFold)?.ElementsBeforeSelf().Last();
        if (outline is null)
        {
            return [];
        }

        var points = PathPoints((string)outline.Attribute("d")!);
        var (left, top, right, bottom) = (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
        return link.Elements(Svg + "text").Where(t => Number(t, "x") >= left && Number(t, "x") <= right && Number(t, "y") >= top && Number(t, "y") <= bottom);
    }

    /// <summary>
    ///     Asserts that a cluster title is where PlantUML puts it horizontally: at the same offset from the left of the
    ///     outline (a folder or frame tab), or, for a centered title, at the same offset from the outline's middle (the
    ///     outlines are not as wide in both layouts).
    /// </summary>
    /// <param name="left">PlantUML's offset from the left of the outline.</param>
    /// <param name="width">PlantUML's outline width.</param>
    /// <param name="drawn">Our title.</param>
    /// <param name="outline">Our outline bounds.</param>
    /// <param name="id">The cluster id.</param>
    /// <param name="tolerance">The tolerance.</param>
    private static void AssertTitleX(double left, double width, SceneText drawn, SceneRect outline, string id, double tolerance = Tolerance)
    {
        var fromLeft = Math.Abs(left - (drawn.X - outline.X));
        var fromMiddle = Math.Abs((left - (width / 2)) - (drawn.X - outline.X - (outline.Width / 2)));
        Assert.True(Math.Min(fromLeft, fromMiddle) <= tolerance, $"{id} title x: ours {drawn.X - outline.X:0.###} of {outline.Width:0.###}, PlantUML {left:0.###} of {width:0.###}");
    }

    /// <summary>
    ///     Gets the width of a cluster's outline.
    /// </summary>
    /// <param name="group">The cluster group.</param>
    /// <returns>The width.</returns>
    private static double OutlineWidth(XElement group)
    {
        var shape = FirstShape(group)!;
        if (shape.Name.LocalName == "rect")
        {
            return Number(shape, "width");
        }

        var points = shape.Name.LocalName == "polygon" ? Points((string)shape.Attribute("points")!) : PathPoints((string)shape.Attribute("d")!);
        return points.Max(p => p.X) - points.Min(p => p.X);
    }

    /// <summary>
    ///     Gets the groups of a class in a golden.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="cls">The class attribute.</param>
    /// <returns>The groups.</returns>
    private static IEnumerable<XElement> Groups(XDocument golden, string cls) =>
        golden.Descendants(Svg + "g").Where(g => (string?)g.Attribute("class") == cls);

    /// <summary>
    ///     Gets the first shape of a group.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <returns>The shape, or null.</returns>
    private static XElement? FirstShape(XElement group) => group.Elements().FirstOrDefault(e => e.Name.LocalName is "rect" or "path" or "polygon");

    /// <summary>
    ///     Gets the qualified name of a group.
    /// </summary>
    /// <param name="group">The group.</param>
    /// <returns>The name.</returns>
    private static string QualifiedName(XElement group) => (string)group.Attribute("data-qualified-name")!;

    /// <summary>
    ///     Gets the top-left corner of a cluster's outline.
    /// </summary>
    /// <param name="group">The cluster group.</param>
    /// <returns>The smallest x and y of its outline.</returns>
    private static (double X, double Y) OutlineCorner(XElement group)
    {
        var shape = FirstShape(group)!;
        var points = shape.Name.LocalName switch
        {
            "rect" => [(Number(shape, "x"), Number(shape, "y"))],
            "polygon" => Points((string)shape.Attribute("points")!),
            _ => PathPoints((string)shape.Attribute("d")!),
        };
        return (points.Min(p => p.X), points.Min(p => p.Y));
    }

    /// <summary>
    ///     Reads the end points of the commands of an SVG path (the last pair of every command).
    /// </summary>
    /// <param name="d">The path data.</param>
    /// <returns>The points.</returns>
    internal static List<(double X, double Y)> PathPoints(string d)
    {
        var result = new List<(double X, double Y)>();
        foreach (var command in d.Split(['M', 'L', 'A', 'C', 'Q', 'Z'], StringSplitOptions.RemoveEmptyEntries))
        {
            var numbers = command.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToList();
            if (numbers.Count >= 2)
            {
                result.Add((numbers[^2], numbers[^1]));
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads the points of an SVG polygon.
    /// </summary>
    /// <param name="points">The points attribute.</param>
    /// <returns>The points.</returns>
    private static List<(double X, double Y)> Points(string points)
    {
        var numbers = points.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(n => double.Parse(n, CultureInfo.InvariantCulture)).ToList();
        return Enumerable.Range(0, numbers.Count / 2).Select(k => (numbers[2 * k], numbers[(2 * k) + 1])).ToList();
    }

    /// <summary>
    ///     Gets the sorted side lengths of a closed polygon (a repeated closing point is dropped).
    /// </summary>
    /// <param name="points">The points.</param>
    /// <returns>The side lengths, sorted.</returns>
    private static List<double> Sides(List<(double X, double Y)> points)
    {
        if (points.Count > 1 && Math.Abs(points[0].X - points[^1].X) < 1e-3 && Math.Abs(points[0].Y - points[^1].Y) < 1e-3)
        {
            points = points.Take(points.Count - 1).ToList();
        }

        return points.Select((p, k) => Math.Sqrt(Math.Pow(points[(k + 1) % points.Count].X - p.X, 2) + Math.Pow(points[(k + 1) % points.Count].Y - p.Y, 2)))
            .Order()
            .ToList();
    }

    /// <summary>
    ///     Reads a number attribute.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The attribute.</param>
    /// <returns>The number.</returns>
    private static double Number(XElement element, string name) => double.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    /// <summary>
    ///     Reads a property of the style attribute.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="property">The property.</param>
    /// <returns>The value, or null.</returns>
    private static string? StyleOf(XElement element, string property) =>
        ((string?)element.Attribute("style") ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split(':'))
            .Where(p => p.Length == 2 && p[0].Trim() == property)
            .Select(p => p[1].Trim())
            .FirstOrDefault();

    /// <summary>
    ///     Reads an SVG color (<c>#RGB</c> or <c>#RRGGBB</c>).
    /// </summary>
    /// <param name="text">The color.</param>
    /// <returns>The color.</returns>
    private static Rgba32 Color(string text)
    {
        var hex = text.TrimStart('#');
        if (hex.Length == 3)
        {
            hex = string.Concat(hex.Select(c => new string(c, 2)));
        }

        var value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return new Rgba32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
    }

    /// <summary>
    ///     Gets the texts of a scene as PlantUML writes them: one for every run, without the blanks around it.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The texts, each of one run.</returns>
    internal static IEnumerable<SceneText> Texts(IEnumerable<SceneItem> items)
    {
        foreach (var text in items.OfType<SceneText>())
        {
            var x = text.X;
            foreach (var run in text.Runs)
            {
                var start = x + TextLayout.WidthOf(run.Text[..^run.Text.TrimStart().Length], run.Font);
                x += run.Width;
                if (!string.IsNullOrWhiteSpace(run.Text))
                {
                    yield return text with { X = start, Baseline = text.Baseline - run.Rise, Runs = [run with { Text = run.Text.Trim() }] };
                }
            }
        }
    }

    /// <summary>
    ///     Gets the text of a scene line.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <returns>The text.</returns>
    private static string TextOf(SceneText text) => string.Concat(text.Runs.Select(r => r.Text));

    /// <summary>
    ///     Asserts that an offset is within the tolerance.
    /// </summary>
    /// <param name="expected">PlantUML's offset.</param>
    /// <param name="actual">Our offset.</param>
    /// <param name="what">What is compared.</param>
    private static void AssertClose(double expected, double actual, string what) =>
        Assert.True(Math.Abs(expected - actual) <= Tolerance, $"{what}: ours {actual:0.###}, PlantUML {expected:0.###}");

    /// <summary>
    ///     Asserts that a size is within 1.5 pixels or 3 %.
    /// </summary>
    /// <param name="expected">PlantUML's size.</param>
    /// <param name="actual">Our size.</param>
    /// <param name="what">What is compared.</param>
    private static void AssertSize(double expected, double actual, string what) =>
        Assert.True(Math.Abs(expected - actual) <= Math.Max(Tolerance, expected * 0.03), $"{what}: ours {actual:0.###}, PlantUML {expected:0.###}");
}

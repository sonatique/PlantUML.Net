using System.Globalization;
using System.Xml.Linq;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     Reference layout tests: our layout of the original sequence and activity fixtures is compared with the
///     SVG that PlantUML (plantuml-mit 1.2026.10) draws for them (the goldens in <c>Fixtures/reference/sequence</c> and
///     <c>Fixtures/reference/activity</c>; see the README there).
/// </summary>
/// <remarks>
///     Positions agree within 1.5 pixels and sizes within 3 % (and at least 2 pixels): the diagram size, the anchor of
///     every text (matched by its content, in document order), the main frame and the legend box, the boxes of the
///     participant heads and tails, the life lines with their dotted parts, the activation bars with their colors, the
///     crosses, the lines and heads of the messages, the notes with the lines to their messages, the boxes around
///     participants, and the frames, tabs and fills of the groups and references of a sequence diagram; the action boxes,
///     the circles, and the diamonds and hexagons of an activity diagram.
/// </remarks>
public class PlantUmlReferenceLayoutTests
{
    /// <summary>The tolerance of a position, in pixels.</summary>
    private const double Tolerance = 1.5;

    /// <summary>The SVG namespace.</summary>
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>
    ///     Gets the names of the sequence fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> SequenceFixtures()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "sequence"), "*.puml").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>
    ///     Gets the names of the activity fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> ActivityFixtures()
    {
        var data = new TheoryData<string>();
        foreach (var file in Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity"), "*.puml").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileNameWithoutExtension(file));
        }

        return data;
    }

    /// <summary>
    ///     Validates that every activity fixture has a reference golden and every golden has its fixture.
    /// </summary>
    [Fact]
    public void PlantUml_Activity_ReferenceGoldens_CoverEveryFixture()
    {
        // Arrange
        var fixtures = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity"), "*.puml").Select(Path.GetFileNameWithoutExtension);
        var goldens = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "reference", "activity"), "*.svg").Select(f => PlantUmlReferenceMarkTests.DiagramOf(Path.GetFileNameWithoutExtension(f)));

        // Act
        var missing = fixtures.Except(goldens).ToList();
        var orphans = goldens.Except(fixtures).ToList();

        // Assert
        Assert.Empty(missing);
        Assert.Empty(orphans);
        Assert.True(fixtures.Count() >= 15);
    }

    /// <summary>
    ///     Validates that the layout of an activity fixture matches PlantUML's: size, texts, action boxes, circles,
    ///     diamonds and hexagons.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(ActivityFixtures))]
    public void PlantUml_Activity_ReferenceLayout_MatchesPlantUml(string name)
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", name + ".puml"));
        var golden = PlantUmlReferenceMarkTests.LoadGolden("activity", name);
        var document = PlantUmlDocument.Parse(text);

        // (the line of a split with hidden arrows takes its place, but nobody sees it)
        golden.Descendants(Svg + "line").Where(l => l.Attribute("style")!.Value == "stroke:none;").Remove();

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("activity", document.DiagramType);
        AssertSize(golden, scene.ViewBox);
        AssertTexts(golden, scene);
        AssertLinesAndMarks(golden, scene);
        AssertPageShapes(golden, scene);
        AssertActivityShapes(golden, scene);
    }

    /// <summary>
    ///     Validates the corners of the outlines that stereotypes give to actions: every polygon, square box, bracket and
    ///     thin line of PlantUML's picture is drawn with the same corners.
    /// </summary>
    [Fact]
    public void PlantUml_Activity_ActionShapes_HavePlantUmlsCorners()
    {
        // Arrange
        var golden = PlantUmlReferenceMarkTests.LoadGolden("activity", "31-action-shapes");
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity", "31-action-shapes.puml"));
        double[] Values(XElement e, params string[] names) => [.. names.Select(n => Number(e.Attribute(n)!.Value))];
        var expected = golden.Descendants().Select(e => e.Name.LocalName switch
        {
            "polygon" => e.Attribute("points")!.Value.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(Number).ToArray(),
            "path" when !e.Attribute("d")!.Value.Contains('A', StringComparison.Ordinal) => e.Attribute("d")!.Value.Split([',', ' ', 'M', 'L'], StringSplitOptions.RemoveEmptyEntries).Select(Number).ToArray(),
            "rect" when e.Attribute("rx") is null && Values(e, "x", "y", "width", "height") is [var x, var y, var w, var h] => [x, y, x + w, y, x + w, y + h, x, y + h],
            "line" when e.Attribute("style")!.Value.Contains("stroke-width:0.5", StringComparison.Ordinal) => Values(e, "x1", "y1", "x2", "y2"),
            _ => null,
        }).OfType<double[]>().ToList();

        // Act
        var drawn = PlantUmlDocument.Parse(text).LayoutScene().Items.OfType<ScenePath>()
            .Select(p => p.Segments.Where(s => s.Kind != SceneSegmentKind.Close).SelectMany(s => new[] { s.X, s.Y }).ToList()).ToList();

        // Assert
        Assert.True(expected.Count > 15);
        Assert.All(expected, corners => Assert.Contains(drawn, d => d.Count == corners.Length && d.Zip(corners).All(p => Math.Abs(p.First - p.Second) <= Tolerance)));
    }

    /// <summary>
    ///     Validates that every sequence fixture has a reference golden and every golden has its fixture.
    /// </summary>
    [Fact]
    public void PlantUml_Sequence_ReferenceGoldens_CoverEveryFixture()
    {
        // Arrange
        var fixtures = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "sequence"), "*.puml").Select(Path.GetFileNameWithoutExtension);
        var goldens = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "reference", "sequence"), "*.svg").Select(f => PlantUmlReferenceMarkTests.DiagramOf(Path.GetFileNameWithoutExtension(f)));

        // Act
        var missing = fixtures.Except(goldens).ToList();
        var orphans = goldens.Except(fixtures).ToList();

        // Assert
        Assert.Empty(missing);
        Assert.Empty(orphans);
        Assert.True(fixtures.Count() >= 8);
    }

    /// <summary>
    ///     Validates that the layout of a page of a sequence fixture matches PlantUML's: size, texts, participants, life
    ///     lines, messages and notes.
    /// </summary>
    /// <param name="name">The name of the page.</param>
    [Theory]
    [MemberData(nameof(PlantUmlReferenceMarkTests.PagesOf), "sequence", MemberType = typeof(PlantUmlReferenceMarkTests))]
    public void PlantUml_Sequence_ReferenceLayout_MatchesPlantUml(string name)
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "sequence", PlantUmlReferenceMarkTests.DiagramOf(name) + ".puml"));

        // Act
        var (golden, scene, _) = PlantUmlReferenceMarkTests.Load("sequence", name);

        // Assert
        AssertSize(golden, scene.ViewBox);
        AssertTexts(golden, scene);
        AssertPageShapes(golden, scene);
        AssertParticipants(golden, scene);
        AssertLifelines(golden, scene);
        AssertBars(golden, scene);
        AssertMessageMarks(text, golden, scene);
        AssertGroups(golden, scene);
        AssertLinesAndMarks(golden, scene);
        AssertNotes(golden, scene);
    }

    /// <summary>
    ///     Checks the box of every note with a folded corner, and the dotted lines from the notes above and below a message
    ///     to it. (The other slanted dotted lines are in the groups of their messages.)
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertNotes(XDocument golden, Scene scene)
    {
        var ours = scene.Items.OfType<ScenePath>().Where(p => p.Role == "note").Select(p => Scene.BoundsOf([p])!.Value).ToList();
        foreach (var path in golden.Descendants(Svg + "path"))
        {
            // The outline has five corners: down the left side, along the bottom, and up to the fold of 10 by 10
            var points = path.Attribute("d")!.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(p => p[0] is 'M' or 'L')
                .Select(p => p[1..].Split(','))
                .Where(p => p.Length == 2)
                .Select(p => (X: Number(p[0]), Y: Number(p[1])))
                .ToList();
            if (points.Count != 6 || Math.Abs(points[3].X - points[4].X - 10) > 0.01 || Math.Abs(points[3].Y - points[4].Y - 10) > 0.01)
            {
                continue;
            }

            Assert.True(
                ours.Exists(b => Math.Abs(b.X - points[0].X) <= Tolerance && Math.Abs(b.Right - points[2].X) <= Tolerance
                    && Math.Abs(b.Y - points[0].Y) <= Tolerance && Math.Abs(b.Bottom - points[2].Y) <= Tolerance),
                string.Create(CultureInfo.InvariantCulture, $"no note from ({points[0].X}, {points[0].Y}) to ({points[2].X}, {points[2].Y})"));
        }

        var lines = scene.Items.OfType<ScenePath>().Where(p => p.Role == "note-line").Select(p => p.Segments.SelectMany(s => new[] { s.X, s.Y }).ToArray()).ToList();
        foreach (var ends in golden.Root!.Elements(Svg + "g").Elements(Svg + "line").Where(l => Style(l, "stroke-dasharray") == "2,2").DistinctBy(l => l.ToString())
            .Select(l => new[] { "x1", "y1", "x2", "y2" }.Select(n => Number(l.Attribute(n)!.Value)).ToArray()).Where(l => l[0] != l[2] && l[1] != l[3]))
        {
            var match = lines.FindIndex(l => l.Zip(ends).All(p => Math.Abs(p.First - p.Second) <= Tolerance));
            Assert.True(match >= 0, $"no dotted line at {string.Join(' ', ends)}");
            lines.RemoveAt(match);
        }

        Assert.Empty(lines.Select(l => string.Join(' ', l)));
    }

    /// <summary>
    ///     Checks the size of the picture.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="size">The view box.</param>
    private static void AssertSize(XDocument golden, SceneRect size)
    {
        var root = golden.Root!;
        var width = Number(root.Attribute("width")!.Value.Replace("px", string.Empty, StringComparison.Ordinal));
        var height = Number(root.Attribute("height")!.Value.Replace("px", string.Empty, StringComparison.Ordinal));
        Assert.InRange(size.Width, width - Math.Max(2, width * 0.03), width + Math.Max(2, width * 0.03));
        Assert.InRange(size.Height, height - Math.Max(2, height * 0.03), height + Math.Max(2, height * 0.03));
    }

    /// <summary>
    ///     Checks the main frame, its tab, and the box of the legend: the same shapes, at PlantUML's places.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertPageShapes(XDocument golden, Scene scene)
    {
        const string FrameStyle = "stroke:#181818;stroke-width:1.5;";
        var expected = new List<SceneRect>();
        foreach (var shape in golden.Descendants().Where(e =>
            (e.Name.LocalName is "rect" or "path" && (string?)e.Attribute("style") == FrameStyle)
            || (e.Name.LocalName == "rect" && (string?)e.Attribute("fill") == "#DDD" && (string?)e.Attribute("rx") == "7.5")))
        {
            if (shape.Name.LocalName == "rect")
            {
                expected.Add(new SceneRect(Number(shape.Attribute("x")!.Value), Number(shape.Attribute("y")!.Value), Number(shape.Attribute("width")!.Value), Number(shape.Attribute("height")!.Value)));
                continue;
            }

            // The line of the tab: down its right side, across its corner, and back to the frame
            var corners = shape.Attribute("d")!.Value.Split(' ').Select(c => c[1..].Split(',').Select(Number).ToArray()).ToList();
            expected.Add(new SceneRect(corners[3][0], corners[0][1], corners[0][0] - corners[3][0], corners[3][1] - corners[0][1]));
        }

        // (The frame, its tab and the box of a legend are drawn first; the rules and marks of their texts have the same role)
        var paths = scene.Items.OfType<ScenePath>().ToList();
        var ours = paths.Where(p => p.Role == "main-frame").Take(2).Concat(paths.Where(p => p.Role == "legend").Take(1)).Select(p => Scene.BoundsOf([p])!.Value).ToList();
        Assert.Equal(expected.Count, ours.Count);
        foreach (var box in expected)
        {
            Assert.True(
                ours.Exists(b => Math.Abs(b.X - box.X) <= Tolerance && Math.Abs(b.Y - box.Y) <= Tolerance && Math.Abs(b.Right - box.Right) <= Tolerance && Math.Abs(b.Bottom - box.Bottom) <= Tolerance),
                string.Create(CultureInfo.InvariantCulture, $"no page shape at ({box.X}, {box.Y}) of {box.Width} x {box.Height}"));
        }
    }

    /// <summary>
    ///     Checks the anchor and the font of every text, matched by content in document order.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertTexts(XDocument golden, Scene scene)
    {
        // (PlantUML draws the title of a partition, and the text of an arrow between two rows, twice at the same place)
        var ours = PlantUmlReferenceShapeTests.Texts(scene.Items).ToList();
        foreach (var text in golden.Descendants(Svg + "text").Where(t => t.Value.Trim().Length > 0).DistinctBy(t => t.ToString()))
        {
            var content = text.Value.Trim().Replace('\u00A0', ' ');
            var match = ours.FirstOrDefault(t => t.Text == content);
            Assert.True(match is not null, $"no text '{content}'");
            ours.Remove(match);
            AssertNear(Number(text.Attribute("x")!.Value), match.X, $"x of '{content}'");
            AssertNear(Number(text.Attribute("y")!.Value), match.Baseline, $"baseline of '{content}'");
            var font = match.Runs[0].Font;
            Assert.Equal(
                (content, Number(text.Attribute("font-size")!.Value), text.Attribute("font-weight")?.Value == "700", text.Attribute("font-style")?.Value == "italic"),
                (content, font.Size, font.Bold, font.Italic));
        }

        // PlantUML draws the letter of a connector and of a spot as a shape
        Assert.DoesNotContain(ours, t => t.Role is not ("connector-text" or "class-spot-text"));
    }

    /// <summary>
    ///     Checks that every level line has its line, that the marks of lists and trees (boxes and circles of a few
    ///     pixels) are the same, and that the upright lines, the boxes of cells and the icons are at their places in their
    ///     colors. The two lines of a divider are the edges of a box in our picture, and the lines of a bar that a delay
    ///     cuts are one path (<see cref="AssertBars"/> checks them).
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertLinesAndMarks(XDocument golden, Scene scene)
    {
        // (PlantUML draws the arrow between two rows twice, at the same place)
        var parts = PlantUmlReferenceMarkTests.PartsOf(golden.Descendants().Except(Bars(golden)).Where(e => !e.HasElements).DistinctBy(e => e.ToString()));
        parts.RemoveAll(p => p.What.StartsWith("line", StringComparison.Ordinal) && p.Box.Width > 0);
        PlantUmlReferenceMarkTests.AssertParts(parts, PlantUmlReferenceMarkTests.PartsOf(scene.Items), Tolerance, "picture");
        static bool IsMark(SceneRect box) => box.Width is > 0 and <= 5 && box.Height is > 0 and <= 5;
        static double Of(XElement element, string name) => Number(element.Attribute(name)!.Value);
        var ours = scene.Items.OfType<ScenePath>()
            .Where(p => p.Segments.Count > 0 && (p.Fill is not null || p.Stroke is not null) && p.Role != "activation")
            .Select(p => (p.Role, Box: Scene.BoundsOf([p])!.Value))
            .SelectMany(p => p.Role == "divider" ? new[] { p.Box with { Height = 0 }, p.Box with { Y = p.Box.Bottom, Height = 0 } } : [p.Box])
            .ToList();
        var lines = golden.Descendants(Svg + "line").Except(Bars(golden))
            .Select(l => new SceneRect(Math.Min(Of(l, "x1"), Of(l, "x2")), Math.Min(Of(l, "y1"), Of(l, "y2")), Math.Abs(Of(l, "x2") - Of(l, "x1")), Math.Abs(Of(l, "y2") - Of(l, "y1"))))
            .Where(l => l.Height == 0 && l.Width > 0);
        var marks = golden.Descendants(Svg + "rect").Select(r => new SceneRect(Of(r, "x"), Of(r, "y"), Of(r, "width"), Of(r, "height")))
            .Concat(golden.Descendants(Svg + "ellipse").Select(e => new SceneRect(Of(e, "cx") - Of(e, "rx"), Of(e, "cy") - Of(e, "ry"), 2 * Of(e, "rx"), 2 * Of(e, "ry"))))
            .Concat(parts.Where(p => p.What.StartsWith("fill", StringComparison.Ordinal)).Select(p => p.Box))
            .Where(IsMark)
            .ToList();
        foreach (var box in lines.Concat(marks))
        {
            var index = ours.FindIndex(b => Math.Abs(b.X - box.X) <= Tolerance && Math.Abs(b.Y - box.Y) <= Tolerance && Math.Abs(b.Right - box.Right) <= Tolerance && Math.Abs(b.Bottom - box.Bottom) <= Tolerance);
            Assert.True(index >= 0, string.Create(CultureInfo.InvariantCulture, $"no line or mark at ({box.X}, {box.Y}) of {box.Width} x {box.Height}"));
            ours.RemoveAt(index);
        }

        Assert.DoesNotContain(ours, IsMark);
    }

    /// <summary>
    ///     Checks the box of every participant head and tail drawn as a rectangle.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertParticipants(XDocument golden, Scene scene)
    {
        foreach (var group in Groups(golden, "participant-head").Concat(Groups(golden, "participant-tail")))
        {
            var role = Class(group).Contains("participant-head", StringComparison.Ordinal) ? "participant-head" : "participant-tail";
            var id = group.Attribute("data-qualified-name")?.Value;
            var rect = group.Descendants(Svg + "rect").LastOrDefault();
            if (rect is null || id is null)
            {
                continue;
            }

            var ours = scene.Items.OfType<ScenePath>().Where(p => p.Role == role && p.Id == id).Select(p => Scene.BoundsOf([p])!.Value).ToList();
            Assert.NotEmpty(ours);
            var (x, y) = (Number(rect.Attribute("x")!.Value), Number(rect.Attribute("y")!.Value));
            Assert.Contains(ours, b => Math.Abs(b.X - x) <= Tolerance && Math.Abs(b.Y - y) <= Tolerance);
        }
    }

    /// <summary>
    ///     Checks every part of the life lines: its x, its ends, and whether it is dotted.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertLifelines(XDocument golden, Scene scene)
    {
        foreach (var group in Groups(golden, "participant-lifeline"))
        {
            var id = group.Attribute("data-qualified-name")!.Value;
            var ours = scene.Items.OfType<ScenePath>().Where(p => p.Role == "lifeline" && p.Id == id)
                .Select(p => (Box: Scene.BoundsOf([p])!.Value, Dotted: p.Stroke!.Dash is [1, 4]))
                .ToList();

            // (where a page cuts a life line, PlantUML can leave a part of it without a length)
            foreach (var line in group.Descendants(Svg + "line").Where(l => l.Attribute("y1")!.Value != l.Attribute("y2")!.Value))
            {
                var (x, top, bottom) = (Number(line.Attribute("x1")!.Value), Number(line.Attribute("y1")!.Value), Number(line.Attribute("y2")!.Value));
                var dotted = line.Attribute("style")!.Value.Contains("dasharray:1,4", StringComparison.Ordinal);
                var match = ours.FindIndex(o => o.Dotted == dotted && Math.Abs(o.Box.X - x) <= Tolerance && Math.Abs(o.Box.Y - top) <= Tolerance && Math.Abs(o.Box.Bottom - bottom) <= Tolerance);
                Assert.True(match >= 0, string.Create(CultureInfo.InvariantCulture, $"no part of the life line of {id} from {top} to {bottom} at {x} (dotted: {dotted})"));
                ours.RemoveAt(match);
            }

            Assert.Empty(ours);
        }
    }

    /// <summary>
    ///     Checks the activation bars (place, fill, and the color of their lines, of which one that a delay cuts has only
    ///     some) and the crosses at the ends of life lines: every one of PlantUML's is one of ours, and there are no others.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertBars(XDocument golden, Scene scene)
    {
        var ours = new List<(string Color, List<double> Place)>();
        foreach (var path in scene.Items.OfType<ScenePath>().Where(p => p.Role is "activation" or "destroy"))
        {
            var line = Hex(path.Stroke!.Color);
            if (path.Fill is { } fill)
            {
                var box = Scene.BoundsOf([path])!.Value;
                ours.Add((Hex(fill) + "/" + line, [box.X, box.Y, box.Right, box.Bottom]));
                continue;
            }

            foreach (var (from, to) in path.Segments.Zip(path.Segments.Skip(1)).Where(s => s.Second.Kind == SceneSegmentKind.LineTo))
            {
                ours.Add((line, Ends(from.X, from.Y, to.X, to.Y)));
            }
        }

        // (a cross is two lines of its color outside every group)
        var crosses = golden.Descendants(Svg + "line").Where(l => Style(l, "stroke") == "#A80036");
        foreach (var mark in Bars(golden).Concat(crosses))
        {
            double At(string name) => Number(mark.Attribute(name)!.Value);
            var (color, place) = mark.Name.LocalName == "rect"
                ? (Fill(mark) + "/" + Style(mark, "stroke"), new List<double> { At("x"), At("y"), At("x") + At("width"), At("y") + At("height") })
                : (Style(mark, "stroke"), Ends(At("x1"), At("y1"), At("x2"), At("y2")));
            var match = ours.FindIndex(o => o.Color == color && o.Place.Zip(place).All(p => Math.Abs(p.First - p.Second) <= Tolerance));
            Assert.True(match >= 0, $"no {mark.Name.LocalName} of a bar or a cross in {color} at {string.Join(' ', place.Select(p => p.ToString(CultureInfo.InvariantCulture)))}");
            ours.RemoveAt(match);
        }

        Assert.Empty(ours.Select(o => o.Color + " " + string.Join(' ', o.Place)));

        static List<double> Ends(double x1, double y1, double x2, double y2) => (x1, y1).CompareTo((x2, y2)) <= 0 ? [x1, y1, x2, y2] : [x2, y2, x1, y1];
    }

    /// <summary>
    ///     Checks the lines, the heads, the circles and the crosses of the messages and of the arrows between their rows, and
    ///     the rules and marks in their texts, corner by corner: every one of PlantUML's is one of ours, and there are no others.
    /// </summary>
    /// <param name="text">The text of the fixture.</param>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertMessageMarks(string text, XDocument golden, Scene scene)
    {
        static bool Near((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) <= Tolerance && Math.Abs(a.Y - b.Y) <= Tolerance;
        static List<(double X, double Y)> Corners(SceneRect box) => [(box.X, box.Y), (box.Right, box.Bottom)];
        static bool HasColor(ScenePath path) => path.Fill is not null || path.Stroke is not null;

        // (an icon is a shape after its area, which has no color; AssertLinesAndMarks compares the icons)
        var paths = scene.Items.OfType<ScenePath>().Where(p => p.Role is "message" or "message-head" or "message-text").ToList();
        var ours = paths.Where((p, i) => HasColor(p) && (i == 0 || HasColor(paths[i - 1]))).SelectMany(Marks).ToList();
        var source = text.Split('\n');

        // (an arrow between two rows is a vertical line and two heads outside every group, all of it drawn twice; a page can
        // have a part of it)
        var hasMeasures = text.Contains("<->", StringComparison.Ordinal);
        var measures = golden.Root!.Elements(Svg + "g").Elements(Svg + "line")
            .Where(l => hasMeasures && l.Attribute("x1")!.Value == l.Attribute("x2")!.Value && Style(l, "stroke-width") == "1")
            .SelectMany(l => l.ElementsAfterSelf().TakeWhile(e => e.Name == Svg + "polygon").Take(2).Prepend(l))
            .DistinctBy(e => e.ToString());
        foreach (var mark in Groups(golden, "message").SelectMany(MarksOf).Concat(measures))
        {
            double At(string name) => Number(mark.Attribute(name)!.Value);
            List<(double X, double Y)> corners = mark.Name.LocalName switch
            {
                "line" => [(At("x1"), At("y1")), (At("x2"), At("y2"))],
                "rect" => [(At("x"), At("y")), (At("x") + At("width"), At("y")), (At("x"), At("y") + At("height")), (At("x") + At("width"), At("y") + At("height"))],
                "ellipse" => Corners(new SceneRect(At("cx") - At("rx"), At("cy") - At("ry"), 2 * At("rx"), 2 * At("ry"))),
                _ => mark.Attribute("points")!.Value.Split(',').Select(Number).Chunk(2).Select(p => (p[0], p[1])).ToList(),
            };
            var match = ours.FindIndex(o => o.All(p => corners.Exists(q => Near(p, q))) && corners.All(p => o.Exists(q => Near(p, q))));
            Assert.True(match >= 0, $"no {mark.Name.LocalName} of a message at {string.Join(' ', corners)}");
            ours.RemoveAt(match);
        }

        Assert.Empty(ours.Select(o => string.Join(' ', o)));

        // PlantUML draws the arrows to further receivers right before the group of the message
        IEnumerable<XElement> MarksOf(XElement group)
        {
            var more = source[int.Parse(group.Attribute("data-source-line")!.Value, CultureInfo.InvariantCulture)].Contains(" & ", StringComparison.Ordinal);
            return group.Elements().Concat(more ? group.ElementsBeforeSelf().Reverse().TakeWhile(IsMark) : []).Where(IsMark);
        }

        static bool IsMark(XElement element) => element.Name.LocalName is "line" or "polygon" or "ellipse" or "rect";

        // (an open head and a cross are one path of two lines)
        static IEnumerable<List<(double X, double Y)>> Marks(ScenePath path)
        {
            if (path.Segments.Any(s => s.Kind == SceneSegmentKind.CubicTo))
            {
                return [Corners(Scene.BoundsOf([path])!.Value)];
            }

            var marks = new List<List<(double X, double Y)>>();
            foreach (var segment in path.Segments.Where(s => s.Kind is SceneSegmentKind.MoveTo or SceneSegmentKind.LineTo))
            {
                if (segment.Kind == SceneSegmentKind.MoveTo)
                {
                    marks.Add([]);
                }

                marks[^1].Add((segment.X, segment.Y));
            }

            return marks;
        }
    }

    /// <summary>
    ///     Checks the frames and the header tabs of the groups and references, and the fills of the groups and the boxes
    ///     around participants, with their colors: every one of PlantUML's is one of ours, and there are no others. The
    ///     fills and the boxes are in the same order, because a later one covers the ones before it.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertGroups(XDocument golden, Scene scene)
    {
        // (PlantUML draws every frame twice, the tab of a reference has a thicker line, the boxes come before everything
        // else but a legend at the top and the main frame, and may be missing before a first note without a folded corner,
        // and a divider is a filled box too, 3 pixels high)
        double[] BoxOf(XElement rect) => [.. new[] { "x", "y", "width", "height" }.Select(n => Number(rect.Attribute(n)!.Value))];
        var rects = golden.Root!.Elements(Svg + "g").Elements(Svg + "rect").ToList();
        var frames = rects.Where(r => Fill(r) == "none" && Style(r, "stroke-width") == "1.5").DistinctBy(r => r.ToString()).Select(r => ("frame", BoxOf(r)));
        var tabs = golden.Descendants(Svg + "path").Where(p => Style(p, "stroke-width") is "1.5" or "2" && Fill(p) != "none").Select(p =>
        {
            var points = p.Attribute("d")!.Value.Split(' ').Select(c => c[1..].Split(',').Select(Number).ToArray()).ToList();
            return (Fill(p), new[] { points[0][0], points[0][1], points[1][0] - points[0][0], points[3][1] - points[0][1] });
        });

        // (the boxes behind the cells of tables look like the fill of a partition; AssertLinesAndMarks compares them)
        var cells = scene.Items.OfType<ScenePath>().Where(p => p.Fill is not null && p.Stroke is null && p.Role != "group-fill").Select(Box).ToList();
        var fills = rects.Where(r => Fill(r) != "none" && (Style(r, "stroke") is "none" || Style(r, "stroke") == Fill(r)) && Number(r.Attribute("height")!.Value) > 3)
            .Select(r => (Fill(r), BoxOf(r)))
            .Where(f => !cells.Exists(c => c.Zip(f.Item2).All(p => Math.Abs(p.First - p.Second) <= Tolerance)));
        var boxes = rects.SkipWhile(r => Fill(r) != "none" && Style(r, "stroke-width") != "0.5").TakeWhile(r => Style(r, "stroke") == "#181818" && Style(r, "stroke-width") == "0.5" && Fill(r) != "#FEFFDD").Select(r => (Fill(r), BoxOf(r)));

        AssertSame(boxes, Ours("box"));
        AssertSame(frames.Concat(tabs).OrderBy(b => b.Item2[1]).ThenBy(b => b.Item2[0]).ThenBy(b => b.Item1), Ours("group", "group-header", "reference", "reference-header").OrderBy(b => b.Box[1]).ThenBy(b => b.Box[0]).ThenBy(b => b.Color));
        AssertSame(fills, Ours("group-fill"));

        IEnumerable<(string Color, double[] Box)> Ours(params string[] roles) => scene.Items.OfType<ScenePath>().Where(p => roles.Contains(p.Role))
            .Select(p => (p.Fill is { } fill ? Hex(fill) : "frame", Box(p)));

        static double[] Box(ScenePath path)
        {
            var box = Scene.BoundsOf([path])!.Value;
            return [box.X, box.Y, box.Width, box.Height];
        }

        static void AssertSame(IEnumerable<(string Color, double[] Box)> expected, IEnumerable<(string Color, double[] Box)> actual)
        {
            var (theirs, ours) = (expected.ToList(), actual.ToList());
            Assert.Equal(theirs.Select(t => t.Color), ours.Select(o => o.Color));
            foreach (var (their, our) in theirs.Zip(ours))
            {
                Assert.True(
                    their.Box.Zip(our.Box).All(p => Math.Abs(p.First - p.Second) <= Tolerance),
                    string.Create(CultureInfo.InvariantCulture, $"{their.Color} of a group is at {string.Join(' ', our.Box)}, not {string.Join(' ', their.Box)}"));
            }
        }
    }

    /// <summary>
    ///     Checks the boxes of the actions (rectangles with round corners), the circles, and the diamonds and hexagons
    ///     (polygons of more than four corners) of an activity diagram: each has a drawn shape with the same bounds.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">The scene.</param>
    private static void AssertActivityShapes(XDocument golden, Scene scene)
    {
        var ours = scene.Items.OfType<ScenePath>().Select(p => Scene.BoundsOf([p])!.Value).ToList();
        var expected = new List<SceneRect>();

        // (a rectangle without a fill and a line is the background of the page or of the titles of the lanes)
        foreach (var rect in golden.Descendants(Svg + "rect").Where(r => r.Attribute("style") is { } style && !style.Value.Contains("stroke:none", StringComparison.Ordinal)))
        {
            expected.Add(new SceneRect(Number(rect.Attribute("x")!.Value), Number(rect.Attribute("y")!.Value), Number(rect.Attribute("width")!.Value), Number(rect.Attribute("height")!.Value)));
        }

        foreach (var ellipse in golden.Descendants(Svg + "ellipse"))
        {
            var (cx, cy) = (Number(ellipse.Attribute("cx")!.Value), Number(ellipse.Attribute("cy")!.Value));
            var (rx, ry) = (Number(ellipse.Attribute("rx")!.Value), Number(ellipse.Attribute("ry")!.Value));
            expected.Add(new SceneRect(cx - rx, cy - ry, 2 * rx, 2 * ry));
        }

        // (a path of straight lines is a note, its fold, or the tab of a frame; one of curves is an icon or the letter of a connector)
        var outlines = golden.Descendants(Svg + "polygon").Select(p => p.Attribute("points")!.Value)
            .Concat(golden.Descendants(Svg + "path").Select(p => p.Attribute("d")!.Value).Where(d => d.AsSpan().IndexOfAny('Q', 'C') < 0).Select(d => d.Replace("A0,0 0 0 0 ", string.Empty, StringComparison.Ordinal)));
        foreach (var outline in outlines)
        {
            var numbers = outline.Split([',', ' ', 'M', 'L', 'Z'], StringSplitOptions.RemoveEmptyEntries).Select(Number).ToList();
            var xs = numbers.Where((_, i) => i % 2 == 0).ToList();
            var ys = numbers.Where((_, i) => i % 2 == 1).ToList();
            expected.Add(new SceneRect(xs.Min(), ys.Min(), xs.Max() - xs.Min(), ys.Max() - ys.Min()));
        }

        foreach (var box in expected)
        {
            Assert.True(
                ours.Exists(b => IsNear(b, box)),
                string.Create(CultureInfo.InvariantCulture, $"no shape at ({box.X}, {box.Y}) of {box.Width} x {box.Height}"));
        }

        AssertActivityArrows(golden, scene);
    }

    /// <summary>
    ///     Asserts that every line and every arrow head of PlantUML's picture has one of ours at its place and in its
    ///     color. The arrows of several colors are two pixels apart, which is more than the tolerance.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="scene">Our scene.</param>
    private static void AssertActivityArrows(XDocument golden, Scene scene)
    {
        var ours = scene.Items.OfType<ScenePath>().Where(p => p.Stroke is not null)
            .Select(p => (Box: Scene.BoundsOf([p])!.Value, Color: $"#{p.Stroke!.Color.R:X2}{p.Stroke.Color.G:X2}{p.Stroke.Color.B:X2}")).ToList();
        foreach (var shape in golden.Descendants().Where(e => e.Name == Svg + "line" || e.Name == Svg + "polygon"))
        {
            var numbers = shape.Name == Svg + "line"
                ? new[] { "x1", "y1", "x2", "y2" }.Select(name => Number(shape.Attribute(name)!.Value)).ToList()
                : shape.Attribute("points")!.Value.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(Number).ToList();
            var xs = numbers.Where((_, i) => i % 2 == 0).ToList();
            var ys = numbers.Where((_, i) => i % 2 == 1).ToList();
            var box = new SceneRect(xs.Min(), ys.Min(), xs.Max() - xs.Min(), ys.Max() - ys.Min());
            var style = shape.Attribute("style")!.Value;
            var color = style[(style.IndexOf("stroke:", StringComparison.Ordinal) + 7)..].Split(';')[0].ToUpperInvariant();
            color = color.Length == 4 ? "#" + string.Concat(color[1..].Select(c => new string(c, 2))) : color;
            Assert.True(
                ours.Exists(o => o.Color == color && IsNear(o.Box, box)),
                string.Create(CultureInfo.InvariantCulture, $"no {shape.Name.LocalName} in {color} at ({box.X}, {box.Y}) of {box.Width} x {box.Height}"));
        }
    }

    /// <summary>
    ///     Decides whether two boxes are the same within the tolerance.
    /// </summary>
    /// <param name="a">The first box.</param>
    /// <param name="b">The second box.</param>
    /// <returns>True when each side is.</returns>
    private static bool IsNear(SceneRect a, SceneRect b) =>
        Math.Abs(a.X - b.X) <= Tolerance && Math.Abs(a.Y - b.Y) <= Tolerance && Math.Abs(a.Right - b.Right) <= Tolerance && Math.Abs(a.Bottom - b.Bottom) <= Tolerance;

    /// <summary>
    ///     Gets the rectangles and the lines of the activation bars, which have a group with an empty title.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <returns>The elements.</returns>
    private static IEnumerable<XElement> Bars(XDocument golden) =>
        golden.Descendants(Svg + "title").Where(t => string.IsNullOrWhiteSpace(t.Value)).SelectMany(t => t.ElementsAfterSelf());

    /// <summary>
    ///     Gets the groups of the golden with a class.
    /// </summary>
    /// <param name="golden">The golden.</param>
    /// <param name="name">The class.</param>
    /// <returns>The groups.</returns>
    private static IEnumerable<XElement> Groups(XDocument golden, string name) =>
        golden.Descendants(Svg + "g").Where(g => Class(g).Split(' ').Contains(name, StringComparer.Ordinal));

    /// <summary>
    ///     Gets the class attribute of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The class, or empty.</returns>
    private static string Class(XElement element) => element.Attribute("class")?.Value ?? string.Empty;

    /// <summary>
    ///     Gets the fill of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The color of six digits, or <c>none</c>.</returns>
    private static string Fill(XElement element) => Long(element.Attribute("fill")?.Value ?? "none");

    /// <summary>
    ///     Gets a value of the style of an element.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The value, a color with six digits, or an empty text.</returns>
    private static string Style(XElement element, string name) =>
        Long(element.Attribute("style")?.Value.Split(';').FirstOrDefault(s => s.StartsWith(name + ":", StringComparison.Ordinal))?[(name.Length + 1)..] ?? string.Empty);

    /// <summary>
    ///     Writes a color of three digits with six.
    /// </summary>
    /// <param name="value">The color, or another value.</param>
    /// <returns>The color with six digits, or the value itself.</returns>
    private static string Long(string value) =>
        value.Length == 4 && value[0] == '#' ? string.Concat("#", string.Concat(value.Skip(1).Select(c => new string(c, 2)))) : value;

    /// <summary>
    ///     Writes a color as PlantUML does.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The color with six digits.</returns>
    private static string Hex(Rgba32 color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    /// <summary>
    ///     Reads a number of the golden.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number.</returns>
    private static double Number(string text) => double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>
    ///     Asserts that a position is within the tolerance of PlantUML's.
    /// </summary>
    /// <param name="expected">PlantUML's value.</param>
    /// <param name="actual">Our value.</param>
    /// <param name="what">What is compared.</param>
    private static void AssertNear(double expected, double actual, string what) =>
        Assert.True(Math.Abs(expected - actual) <= Tolerance, string.Create(CultureInfo.InvariantCulture, $"{what}: expected {expected}, got {actual}"));
}

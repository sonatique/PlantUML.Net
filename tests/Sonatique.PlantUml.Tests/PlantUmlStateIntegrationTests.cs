using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests;

/// <summary>
///     System integration tests for state diagrams: from text to a scene.
/// </summary>
public class PlantUmlStateIntegrationTests
{
    /// <summary>
    ///     Gets the names of the state fixtures.
    /// </summary>
    /// <returns>The names, without extension.</returns>
    public static TheoryData<string> StateFixtures() => PlantUmlReferenceShapeTests.FixturesOf("state");

    /// <summary>
    ///     Validates that a state diagram is painted with PlantUML's default colors: a white background, light grey
    ///     states, and the dark start circle.
    /// </summary>
    [Fact]
    [Trait("Category", "Platform")]
    public void PlantUml_State_DefaultSkin_PaintsPlantUmlColors()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\n[*] --> Idle\nIdle --> Busy : go\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("state", document.DiagramType);
        Assert.Equal(SkinColors.White, scene.Background);
        Assert.Equal(new Rgba32(0xF1, 0xF1, 0xF1, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "state" && p.Id == "Idle").Fill);
        Assert.Equal(new Rgba32(0x22, 0x22, 0x22, 255), scene.Items.OfType<ScenePath>().First(p => p.Role == "state-start").Fill);
    }

    /// <summary>
    ///     Validates that a point on the border of a state is drawn with its name, and a transition to it.
    /// </summary>
    [Fact]
    public void PlantUml_State_EntryPoint_IsDrawn()
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nstate A {\nstate In <<entryPoint>>\nstate B\n}\nIn --> B\n@enduml\n").LayoutScene();

        // Assert
        Assert.Contains(scene.Items, i => i is ScenePath { Role: "state-point", Id: "A.In" });
        Assert.Contains(scene.Items, i => i is SceneText { Role: "border-name", Text: "In" });
    }

    /// <summary>
    ///     Validates that every original state fixture is drawn.
    /// </summary>
    /// <param name="name">The fixture name.</param>
    [Theory]
    [MemberData(nameof(StateFixtures))]
    public void PlantUml_State_Fixtures_AreDrawn(string name)
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", name + ".puml")));

        // Act
        var scene = document.LayoutScene();

        // Assert
        Assert.Equal("state", document.DiagramType);
        Assert.NotEmpty(scene.Items);
    }

    /// <summary>
    ///     Validates the facts of state diagrams: states and pseudo-states, transitions (note links not counted),
    ///     composite states, and the title.
    /// </summary>
    [Fact]
    public void PlantUml_State_Facts_CountStatesTransitionsAndComposites()
    {
        // Act
        var composite = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "04-composite.puml")));
        var concurrent = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "05-concurrent.puml")));
        var notes = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "08-notes.puml")));
        var page = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "13-page.puml")));

        // Assert
        Assert.Equal((9, 9, 2), (composite.NodeCount, composite.EdgeCount, composite.SubgraphCount));
        Assert.Equal((10, 9, 2), (concurrent.NodeCount, concurrent.EdgeCount, concurrent.SubgraphCount));
        Assert.Equal((3, 2, 0), (notes.NodeCount, notes.EdgeCount, notes.SubgraphCount));
        Assert.Equal("Door states", page.Title);
    }

    /// <summary>
    ///     Validates that two layouts of the same document give the same scene, and that the diagram's scale
    ///     is in the scene and leaves its view box alone.
    /// </summary>
    [Fact]
    public void PlantUml_State_Render_IsDeterministicAndScaled()
    {
        // Arrange
        var text = File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "05-concurrent.puml"));
        var document = PlantUmlDocument.Parse(text);
        var scaled = PlantUmlDocument.Parse(text.Replace("@startuml\n", "@startuml\nscale 2\n", StringComparison.Ordinal));

        // Act
        var first = document.LayoutScene();
        var second = document.LayoutScene();
        var larger = scaled.LayoutScene();

        // Assert
        Assert.Equal(PlantUmlTestHelpers.Describe(first), PlantUmlTestHelpers.Describe(second));
        Assert.Equal((1.0, 2.0), (first.Scale, larger.Scale));
        Assert.Equal(first.ViewBox, larger.ViewBox);
    }

    /// <summary>
    ///     Validates that a transition with <c>norank</c> is drawn and moves nothing: B and C stay side by side.
    /// </summary>
    [Fact]
    public void PlantUml_State_NoRank_MovesNothing()
    {
        // Act
        var scene = PlantUmlDocument.Parse("@startuml\nstate A\nA --> B\nA --> C\nB -[norank]-> C : skip\n@enduml\n").LayoutScene();

        // Assert
        double Top(string id) => Scene.BoundsOf(scene.Items.Where(i => i.Role == "state" && i.Id == id))!.Value.Y;
        Assert.Equal(Top("B"), Top("C"), 6);
        Assert.Single(scene.Items, i => i is { Role: "link", Id: "link#3" });
        Assert.Single(scene.Items, i => i is { Role: "link-label", Id: "link#3" });
    }

    /// <summary>
    ///     Validates that a transition to the left that moves nothing keeps its first state at the left, as in PlantUML.
    /// </summary>
    /// <param name="transition">The transition, whose states stand nowhere else.</param>
    [Theory]
    [InlineData("A <-[norank]- B")]
    [InlineData("A <-up[norank]- B")]
    [InlineData("A -[norank]-> B")]
    public void PlantUml_State_TransitionWithoutRankToTheLeft_KeepsTheFirstStateAtTheLeft(string transition)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\nstate C\n{transition}\n@enduml\n").LayoutScene();

        // Assert
        SceneRect Box(string id) => Scene.BoundsOf(scene.Items.Where(i => i.Role == "state" && i.Id == id))!.Value;
        Assert.Equal(Box("A").Y, Box("B").Y, 6);
        Assert.True(Box("A").Right < Box("B").X);
    }

    /// <summary>
    ///     Validates that the cross at the start of a transition stands in a circle on the border of its state, in the
    ///     color of the line, and that the line begins 8 away from the border, as in PlantUML.
    /// </summary>
    /// <param name="transition">The transition from A to B.</param>
    [Theory]
    [InlineData("A x-[#FF0000]-> B")]
    [InlineData("B <-[#FF0000]-x A")]
    public void PlantUml_State_CrossAtTheStart_StandsInACircle(string transition)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\ntop to bottom direction\nstate A\nstate B\n{transition}\n@enduml\n").LayoutScene();

        // Assert
        var parts = scene.Items.Where(i => i.Role == "link-tail").Cast<ScenePath>().ToList();
        Assert.Equal([1.5, 1, 1], parts.Select(p => p.Stroke!.Width));
        Assert.All(parts, p => Assert.Equal(new Rgba32(255, 0, 0, 255), p.Stroke!.Color));
        Assert.Equal(SkinTheme.White, parts[0].Fill);
        static SceneRect BoxOf(IEnumerable<SceneItem> items) => Scene.BoundsOf(items.OfType<ScenePath>().Select(p => p with { Stroke = null }))!.Value;
        var circle = BoxOf([parts[0]]);
        var line = BoxOf(scene.Items.Where(i => i.Role == "link"));
        Assert.Equal((14.0, 14.0), (Math.Round(circle.Width, 3), Math.Round(circle.Height, 3)));
        var state = BoxOf(scene.Items.Where(i => i is { Role: "state", Id: "A" }));
        var center = circle.Y + 7;
        Assert.Equal(0, Math.Min(Math.Abs(state.Bottom - center), Math.Abs(state.Y - center)), 0.5);
        Assert.Equal(8, Math.Max(line.Y - center, center - line.Bottom), 3);
    }

    /// <summary>
    ///     Validates that a diagram with a statement that is not drawn is refused at that statement.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="line">The line of the refusal.</param>
    [Theory]
    [InlineData("[*] --> A\nA -->o C", 3)]
    public void PlantUml_State_UnsupportedStatement_IsRefused(string body, int line)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml\n"));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, 1), (ex.Code, ex.Line, ex.Column));
    }

    /// <summary>
    ///     Validates that a malformed state diagram fails with a located syntax error naming the line and a hint: an
    ///     unclosed composite state, and a transition between two concurrent regions (which PlantUML refuses too).
    /// </summary>
    [Fact]
    public void PlantUml_State_SyntaxErrors_AreLocated()
    {
        // Act
        var unclosed = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\n[*] --> A\nstate A {\n[*] --> B\n@enduml\n"));
        var regions = Assert.Throws<PlantUmlException>(() => PlantUmlDocument.Parse("@startuml\nstate A {\n[*] --> B\n--\n[*] --> C\n}\nC --> D\n@enduml\n"));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, unclosed.Code);
        Assert.Equal(3, unclosed.Line);
        Assert.Contains("}", unclosed.Hint, StringComparison.Ordinal);
        Assert.Equal(PlantUmlDiagnosticCodes.SyntaxError, regions.Code);
        Assert.Equal(7, regions.Line);
        Assert.Contains("concurrent", regions.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that a canceled render stops with an <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PlantUml_State_Render_ObservesCancellation()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "04-composite.puml")));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => document.LayoutScene(cancellationToken: source.Token));
    }

    /// <summary>
    ///     Validates that a composite state with concurrent regions draws its dashed separators: horizontal for
    ///     <c>--</c> and vertical for <c>||</c>, 1.5 wide with dashes of 8 and gaps of 10.
    /// </summary>
    [Fact]
    public void PlantUml_State_ConcurrentRegions_DrawDashedSeparators()
    {
        // Arrange
        var document = PlantUmlDocument.Parse(File.ReadAllText(Path.Join(AppContext.BaseDirectory, "Fixtures", "state", "05-concurrent.puml")));

        // Act
        var scene = document.LayoutScene();
        var model = Assert.IsType<StateModel>(document.Diagram);

        // Assert
        var running = Scene.BoundsOf([scene.Items.OfType<ScenePath>().Single(p => p.Role == "cluster-separator" && p.Id == "Running")])!.Value;
        var panel = Scene.BoundsOf([scene.Items.OfType<ScenePath>().Single(p => p.Role == "cluster-separator" && p.Id == "Panel")])!.Value;
        Assert.Equal(0, running.Height, 6);
        Assert.Equal(0, panel.Width, 6);
        Assert.All(scene.Items.OfType<ScenePath>().Where(p => p.Role == "cluster-separator"), p =>
        {
            Assert.Equal(1.5, p.Stroke!.Width);
            Assert.Equal([8.0, 10.0], p.Stroke.Dash!);
        });
        Assert.Equal((2, 2), (model.Elements.Single(e => e.Id == "Running").Regions.Count, model.Elements.Single(e => e.Id == "Panel").Regions.Count));
    }

    /// <summary>
    ///     Validates that the transition labels keep clear of the lines and the states (the state-labels shape: a label
    ///     on a link into a state beside another, a label between two states of a row, and one inside a composite
    ///     state): every label is at least 3 pixels from every drawn line and arrowhead and at least 8 pixels from every
    ///     state, as PlantUML leaves about 4 and 10 pixels.
    /// </summary>
    [Fact]
    public void PlantUml_State_TransitionLabels_ClearOfLinesAndStates()
    {
        // Arrange
        var document = PlantUmlDocument.Parse("@startuml\n[*] --> Draft\nDraft --> Review : submit\nReview -left-> Rejected : declined\nstate Shipping {\n  [*] -right-> Packed\n  Packed -right-> Moving : picked up\n}\nReview --> Shipping\n@enduml\n");

        // Act
        var scene = document.LayoutScene();

        // Assert
        var labels = scene.Items.OfType<SceneText>().Where(t => t.Role == "link-label").ToList();
        Assert.Equal(["submit", "declined", "picked up"], labels.Select(l => l.Text));
        var lines = scene.Items.OfType<ScenePath>().Where(p => p.Role is "link" or "link-head").Select(PointsAlong).ToList();
        var states = scene.Items.OfType<ScenePath>().Where(p => p.Role == "state").Select(p => Scene.BoundsOf([p])!.Value).ToList();
        foreach (var label in labels)
        {
            var box = label.Box;
            var nearestLine = lines.SelectMany(points => points).Min(p => DistanceTo(box, p));
            Assert.True(nearestLine >= 3, $"'{label.Text}' is {nearestLine} from a line");
            Assert.All(states, state =>
            {
                var gap = Math.Max(Math.Max(state.X - box.Right, box.X - state.Right), Math.Max(state.Y - box.Bottom, box.Y - state.Bottom));
                Assert.True(gap >= 8, $"'{label.Text}' is {gap} from the state at {state}");
            });
        }
    }

    /// <summary>
    ///     Gets points along a path: its ends and 64 points along each of its lines and cubic curves.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The points.</returns>
    private static List<(double X, double Y)> PointsAlong(ScenePath path)
    {
        var points = new List<(double X, double Y)>();
        var (x0, y0) = (0.0, 0.0);
        foreach (var segment in path.Segments.Where(s => s.Kind != SceneSegmentKind.Close))
        {
            for (var k = segment.Kind == SceneSegmentKind.MoveTo ? 64 : 1; k <= 64; k++)
            {
                var t = k / 64.0;
                var u = 1 - t;
                points.Add(segment.Kind == SceneSegmentKind.CubicTo
                    ? ((u * u * u * x0) + (3 * u * u * t * segment.X1) + (3 * u * t * t * segment.X2) + (t * t * t * segment.X),
                       (u * u * u * y0) + (3 * u * u * t * segment.Y1) + (3 * u * t * t * segment.Y2) + (t * t * t * segment.Y))
                    : (x0 + ((segment.X - x0) * t), y0 + ((segment.Y - y0) * t)));
            }

            (x0, y0) = (segment.X, segment.Y);
        }

        return points;
    }

    /// <summary>
    ///     Gets the distance from a rectangle to a point (zero inside it).
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <param name="point">The point.</param>
    /// <returns>The distance.</returns>
    private static double DistanceTo(SceneRect box, (double X, double Y) point)
    {
        var dx = Math.Max(0, Math.Max(box.X - point.X, point.X - box.Right));
        var dy = Math.Max(0, Math.Max(box.Y - point.Y, point.Y - box.Bottom));
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}

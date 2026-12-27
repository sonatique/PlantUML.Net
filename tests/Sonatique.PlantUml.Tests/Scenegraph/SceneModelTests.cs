using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Scenegraph;

/// <summary>
///     Unit tests for the <c>SceneModel</c> unit: the shape builders and the bounds of a scene.
/// </summary>
public class SceneModelTests
{
    /// <summary>
    ///     Validates the bounds of the shape builders: rectangles with and without corners, ellipses, polygons and lines.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_Shapes_HaveTheirBounds()
    {
        // Arrange
        ScenePath Path(IReadOnlyList<SceneSegment> segments) => new(segments) { Role = "shape" };

        // Act
        var rect = Scene.BoundsOf([Path(SceneShapes.Rect(10, 20, 30, 40))]);
        var rounded = Scene.BoundsOf([Path(SceneShapes.Rect(10, 20, 30, 40, 5))]);
        var ellipse = Scene.BoundsOf([Path(SceneShapes.Ellipse(50, 50, 8, 4))]);
        var polygon = Scene.BoundsOf([Path(SceneShapes.Polygon((0, 0), (10, 4), (0, 8)))]);
        var line = Scene.BoundsOf([Path(SceneShapes.Line(5, 7, 25, 7))]);

        // Assert
        Assert.Equal(new SceneRect(10, 20, 30, 40), rect);
        Assert.Equal(new SceneRect(10, 20, 30, 40), rounded);
        Assert.Equal(new SceneRect(42, 46, 16, 8), ellipse);
        Assert.Equal(new SceneRect(0, 0, 10, 8), polygon);
        Assert.Equal(new SceneRect(5, 7, 20, 0), line);
        Assert.Equal(10, SceneShapes.Rect(0, 0, 10, 10, 2).Count);
        Assert.Equal(SceneSegmentKind.Close, SceneShapes.Polygon((0, 0), (1, 1))[^1].Kind);
    }

    /// <summary>
    ///     Validates that the bounds of a scene combine paths and text boxes, and that nothing has no bounds.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_BoundsOf_CombinesPathsAndText()
    {
        // Arrange
        var font = new SceneFont("SansSerif", 14, false, false);
        var items = new SceneItem[]
        {
            new ScenePath(SceneShapes.Rect(0, 0, 10, 10)) { Role = "box" },
            new SceneText(20, 30, [new SceneTextRun("x", font, SkinColors.Black, 8)], new SceneRect(20, 15, 8, 17)) { Role = "label" },
        };

        // Act
        var bounds = Scene.BoundsOf(items);

        // Assert
        Assert.Equal(new SceneRect(0, 0, 28, 32), bounds);
        Assert.Null(Scene.BoundsOf([]));
        Assert.Equal("x", ((SceneText)items[1]).Text);
    }

    /// <summary>
    ///     Validates the page texts: the header right aligned at the top, the title centered below it, the body moved
    ///     below them and centered, and the legend, caption and footer below the body, as PlantUML places them.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_ScenePage_PlacesPageTexts()
    {
        // Arrange
        var body = new Scene(new SceneRect(0, 0, 78.167, 133.57), [new ScenePath(SceneShapes.Rect(10, 10, 20, 20)) { Role = "body" }]);
        var page = new PageTexts
        {
            Header = new PageText("head", TextAlign.Right, default),
            Title = new PageText("My Title", TextAlign.Center, default),
            Legend = new PageText("leg", TextAlign.Center, default),
            Caption = new PageText("cap", TextAlign.Center, default),
            Footer = new PageText("foot", TextAlign.Center, default),
        };
        var text = new TextLayout();

        // Act
        var scene = ScenePage.Decorate(body, page, SkinTheme.Default, text);

        // Assert
        SceneText Text(string role) => scene.Items.OfType<SceneText>().Single(t => t.Role == role);
        Assert.Equal(83.117, scene.ViewBox.Width, 2);
        Assert.Equal(273, Math.Ceiling(scene.ViewBox.Height));
        Assert.Equal(54.871, Text("header").X, 2);
        Assert.Equal(15.381, Text("header").Baseline, 2);
        Assert.Equal(15, Text("title").X, 2);
        Assert.Equal(43.111, Text("title").Baseline, 2);
        Assert.Equal(212.291, Text("legend").Baseline, 2);
        Assert.Equal(248.9, Text("caption").Baseline, 2);
        Assert.Equal(264.357, Text("footer").Baseline, 2);
        var moved = Scene.BoundsOf(scene.Items.Where(i => i.Role == "body"))!.Value;
        Assert.Equal((12.475, 62.188), (Math.Round(moved.X, 3), Math.Round(moved.Y, 3)));
    }

    /// <summary>
    ///     Validates the spacing of an activity diagram's page: 5 pixels more above the header and the title, beside
    ///     the header and the footer, and below the page, and the body counted 5 pixels shorter.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_ScenePage_ActivitySpacing()
    {
        // Arrange
        var body = new Scene(new SceneRect(0, 0, 78.167, 133.57), [new ScenePath(SceneShapes.Rect(10, 10, 20, 20)) { Role = "body" }]);
        var page = new PageTexts
        {
            Header = new PageText("head", TextAlign.Left, default),
            Title = new PageText("My Title", TextAlign.Center, default),
            Legend = new PageText("leg", TextAlign.Center, default),
        };
        var text = new TextLayout();

        // Act
        var sequence = ScenePage.Decorate(body, page, SkinTheme.Default, text);
        var activity = ScenePage.Decorate(body, page, SkinTheme.Default, text, PageMetrics.Activity);

        // Assert
        SceneText Text(Scene scene, string role) => scene.Items.OfType<SceneText>().Single(t => t.Role == role);
        Assert.Equal(5, Text(activity, "header").X - Text(sequence, "header").X, 3);
        Assert.Equal(5, Text(activity, "header").Baseline - Text(sequence, "header").Baseline, 3);
        Assert.Equal(5, Text(activity, "title").Baseline - Text(sequence, "title").Baseline, 3);
        Assert.Equal(0, activity.ViewBox.Height - sequence.ViewBox.Height, 3);
        Assert.Equal(-5, Text(activity, "legend").Baseline - Text(sequence, "legend").Baseline, 3);
    }

    /// <summary>
    ///     Validates the spacing of the page of a graph diagram (class and object diagrams), measured from the
    ///     pictures PlantUML draws: the header at the top, the title 10 below it, the centered texts centered 6 left of
    ///     the middle, a legend on the left 12 from the edge and 6 below the body, and the narrower page margins.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_ScenePage_SvekSpacing()
    {
        // Arrange
        var body = new Scene(new SceneRect(0, 0, 265, 76), [new ScenePath(SceneShapes.Rect(6, 12, 244, 48)) { Role = "body" }]);
        var page = new PageTexts
        {
            Header = new PageText("Head", TextAlign.Right, default),
            Title = new PageText("T", TextAlign.Center, default),
            Legend = new PageText("short", TextAlign.Left, default),
            Caption = new PageText("Cap", TextAlign.Center, default),
            Footer = new PageText("Foot", TextAlign.Center, default),
        };
        var text = new TextLayout();

        // Act
        var scene = ScenePage.Decorate(body, page, SkinTheme.Default, text, PageMetrics.Svek);

        // Assert
        SceneText Text(string role) => scene.Items.OfType<SceneText>().Single(t => t.Role == role);
        Assert.Equal(10.381, Text("header").Baseline, 2);
        Assert.Equal(259, Text("header").X + Text("header").Box.Width, 2);
        Assert.Equal(38.111, Text("title").Baseline, 2);
        Assert.Equal(129.5, Text("title").X + (Text("title").Box.Width / 2), 2);
        Assert.Equal(129.5, Text("caption").X + (Text("caption").Box.Width / 2), 2);
        Assert.Equal(129.5, Text("footer").X + (Text("footer").Box.Width / 2), 2);
        var legend = Scene.BoundsOf(scene.Items.Where(i => i.Role == "legend" && i is ScenePath))!.Value;
        Assert.Equal((12.0, 134.188), (Math.Round(legend.X, 3), Math.Round(legend.Y, 3)));
        var moved = Scene.BoundsOf(scene.Items.Where(i => i.Role == "body"))!.Value;
        Assert.Equal(64.188, moved.Y, 3);
    }

    /// <summary>
    ///     Validates a main frame whose text has several lines, with the numbers of PlantUML's picture: the lines are
    ///     centered in the tab, and a rule has the color of the frame.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_ScenePage_MainFrameOfSeveralLines()
    {
        // Act
        var scene = PlantUmlDocument.Parse("mainframe one\\n----\\ntwo words\nA -> B : hello").LayoutScene();

        // Assert
        var items = scene.Items.Where(i => i.Role == "main-frame").ToList();
        Assert.Equal(new[] { ("one", 32.83, 30.53), ("two words", 13, 58.14) }, items.OfType<SceneText>().Select(t => (t.Text, Math.Round(t.X, 2), Math.Round(t.Baseline, 2))));
        var rule = items.OfType<ScenePath>().Last();
        Assert.Equal((13, 38.61, 63.02), (Math.Round(rule.Segments[0].X, 2), Math.Round(rule.Segments[0].Y, 2), Math.Round(Scene.BoundsOf([rule])!.Value.Width, 2)));
        Assert.Equal(SkinTheme.LineColor, rule.Stroke!.Color);
    }

    /// <summary>
    ///     Validates the size of the frame around a sequence diagram, with the numbers of PlantUML's pictures: what stands
    ///     last at the right and at the bottom decides, and each shape counts in its own way.
    /// </summary>
    /// <param name="body">The statements.</param>
    /// <param name="width">The width of the frame.</param>
    /// <param name="height">Its height.</param>
    [Theory]
    [InlineData("A -> B : a", 82.676, 163.789)]
    [InlineData("A -> B : a\nhide footbox", 82.676, 133.18)]
    [InlineData("actor A\nA -> B : a", 86.338, 254.289)]
    [InlineData("database A\nqueue Bobby\nA -> Bobby : a", 132.696, 237.789)]
    [InlineData("A -> B : a\nB ->] : b", 111.237, 194.141)]
    [InlineData("[<- Bob : y", 79.955, 163.789)]
    [InlineData("participant C\ncontrol Bob\nBob -> C", 89.110, 178.438)]
    [InlineData("A -> B : a\nhnote right of B : b", 118.007, 198.141)]
    [InlineData("A -> B : a\nrnote right of B : b", 91.007, 198.141)]
    [InlineData("loop\nA -> B : a\nend", 117.435, 210.141)]
    [InlineData("{s} A -> B : a\n{s} <-> {s} : a wide text here", 151.112, 167.789)]
    public void PlantUmlSceneModel_ScenePage_MainFrameEndsWithTheLastShape(string body, double width, double height)
    {
        // Act
        var scene = PlantUmlDocument.Parse("mainframe x\n" + body).LayoutScene();

        // Assert
        var frame = Scene.BoundsOf([scene.Items.First(i => i is ScenePath { Role: "main-frame" })])!.Value;
        Assert.Equal(width, frame.Width, 0.01);
        Assert.Equal(height, frame.Height, 0.01);
    }

    /// <summary>
    ///     Validates, with the numbers of PlantUML's pictures, that the page texts stand around the columns of a sequence
    ///     diagram when the text beside an arrow stands out of them, and that the page has room for that text.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="x">Its x.</param>
    /// <param name="width">The width of the page.</param>
    [Theory]
    [InlineData("t", 35.507, 255)]
    [InlineData("a very long title for this small diagram for the page", 15, 400)]
    public void PlantUmlSceneModel_ScenePage_TextThatStandsOutIsNotCounted(string title, double x, double width)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"title {title}\n{{s}} A -> B : a\n{{s}} <-> {{s}} : a long text for a measure that is wide").LayoutScene();

        // Assert
        Assert.Equal(x, scene.Items.OfType<SceneText>().First(t => t.Role == "title").X, 0.01);
        Assert.Equal(width, Scene.WholeSide(scene.ViewBox.Width));
    }

    /// <summary>
    ///     Validates a diagram of page texts alone, with the numbers of PlantUML's picture: the frame and the legend box
    ///     stand around a small empty body.
    /// </summary>
    /// <param name="legend">The first line of the legend.</param>
    /// <param name="frameY">The top of the frame.</param>
    /// <param name="legendY">The top of the legend box.</param>
    [Theory]
    [InlineData("legend", 62.188, 131.406)]
    [InlineData("legend top", 114.797, 64.188)]
    public void PlantUmlSceneModel_ScenePage_PageTextsAlone(string legend, double frameY, double legendY)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"title T\ncaption C\nheader H\nfooter F\n{legend}\nL\nend legend\nmainframe m").LayoutScene();

        // Assert
        SceneText Text(string text) => scene.Items.OfType<SceneText>().Single(t => t.Text == text);
        var shapes = scene.Items.OfType<ScenePath>().Select(p => (p.Role, Box: Scene.BoundsOf([p])!.Value)).ToList();
        SceneRect Box(string role) => shapes.First(s => s.Role == role).Box;
        Assert.Equal(["legend", "main-frame", "main-frame"], shapes.Select(s => s.Role).Order());
        Assert.Equal((48, 212), (Math.Ceiling(scene.ViewBox.Width), Math.Ceiling(scene.ViewBox.Height)));
        Assert.Equal((5.562, frameY, 31.662, 47.219), (Math.Round(Box("main-frame").X, 3), Math.Round(Box("main-frame").Y, 3), Math.Round(Box("main-frame").Width, 3), Math.Round(Box("main-frame").Height, 3)));
        Assert.Equal((12, legendY, 17.786, 27.609), (Math.Round(Box("legend").X, 3), Math.Round(Box("legend").Y, 3), Math.Round(Box("legend").Width, 3), Math.Round(Box("legend").Height, 3)));
        Assert.Equal((8.562, Math.Round(frameY + 15.533, 3)), (Math.Round(Text("m").X, 3), Math.Round(Text("m").Baseline, 3)));
        Assert.Equal((15.838, 187.549), (Math.Round(Text("C").X, 3), Math.Round(Text("C").Baseline, 3)));
        Assert.Equal((17.839, 203.006), (Math.Round(Text("F").X, 3), Math.Round(Text("F").Baseline, 3)));
    }

    /// <summary>
    ///     Validates that the frame takes the font, the colors, and the corners of the settings, but not their font size,
    ///     as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_ScenePage_FrameTakesTheSettings()
    {
        // Act
        var scene = PlantUmlDocument.Parse("skinparam backgroundColor #FFEECC\nskinparam defaultFontSize 20\nskinparam defaultFontColor #FF0000\nskinparam roundCorner 20\nmainframe m\nA -> B").LayoutScene();

        // Assert
        var frame = scene.Items.OfType<ScenePath>().First(p => p.Role == "main-frame");
        var run = scene.Items.OfType<SceneText>().First(t => t.Role == "main-frame").Runs[0];
        Assert.Equal(new Rgba32(0xFF, 0xEE, 0xCC, 0xFF), frame.Fill);
        Assert.Contains(frame.Segments, s => s.Kind == SceneSegmentKind.CubicTo);
        Assert.Equal((14, new Rgba32(0xFF, 0, 0, 0xFF)), (run.Font.Size, run.Color));
    }

    /// <summary>
    ///     Validates that a body without page texts is returned unchanged, and that translation moves paths and texts
    ///     and leaves other items alone.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_ScenePage_NoTextsAndTranslate()
    {
        // Arrange
        var body = new Scene(new SceneRect(0, 0, 50, 50), []);
        var font = new SceneFont("SansSerif", 14, false, false);
        var line = new SceneText(1, 2, [new SceneTextRun("x", font, SkinColors.Black, 8)], new SceneRect(1, -10, 8, 17)) { Role = "t" };
        var path = new ScenePath(SceneShapes.Line(0, 0, 10, 0)) { Role = "p" };

        // Act
        var same = ScenePage.Decorate(body, PageTexts.None, SkinTheme.Default, new TextLayout());
        var movedText = Assert.IsType<SceneText>(ScenePage.Translate(line, 5, 7));
        var movedPath = Assert.IsType<ScenePath>(ScenePage.Translate(path, 5, 7));

        // Assert
        Assert.Same(body, same);
        Assert.Equal((6, 9, 6, -3), (movedText.X, movedText.Baseline, movedText.Box.X, movedText.Box.Y));
        Assert.Equal(new SceneRect(5, 7, 10, 0), Scene.BoundsOf([movedPath]));
        Assert.Same(path, ScenePage.Translate(path, 0, 0));
    }

    /// <summary>
    ///     Validates that pages stand below one another with their left edges in line and 10 pixels between them, each with
    ///     its scale, and that one page stays as it is.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_Stack_PutsPagesBelowOneAnother()
    {
        // Arrange
        var font = new SceneFont("SansSerif", 10, false, false);
        Scene Page(double width, double height) => new(new SceneRect(0, 0, width, height),
        [
            new ScenePath(SceneShapes.Rect(1, 2, 3, 4)) { Role = "box", Stroke = new SceneStroke(SkinColors.Black, 1) { Dash = [2, 3] } },
            new SceneText(5, 6, [new SceneTextRun("x", font, SkinColors.Black, 7) { Rise = 1 }], new SceneRect(5, 0, 7, 8)) { Role = "text" },
        ]) { Background = SkinTheme.White };

        // Act
        var stack = ScenePages.Stack([Page(20.5, 30.2), Page(40, 10) with { Scale = 1.5 }, Page(5, 5)]);

        // Assert
        Assert.Equal(new SceneRect(0, 0, 60, 31 + 10 + 15 + 10 + 5), stack.ViewBox);
        Assert.Equal((1.0, SkinTheme.White), (stack.Scale, stack.Background));
        Assert.Equal([new SceneRect(1, 2, 3, 4), new SceneRect(1.5, 44, 4.5, 6), new SceneRect(1, 68, 3, 4)], stack.Items.OfType<ScenePath>().Select(p => Scene.BoundsOf([p])!.Value));
        var (stroke, text) = (stack.Items.OfType<ScenePath>().ElementAt(1).Stroke!, stack.Items.OfType<SceneText>().ElementAt(1));
        Assert.Equal((1.5, 3.0, 4.5), (stroke.Width, stroke.Dash![0], stroke.Dash[1]));
        Assert.Equal((7.5, 50.0, 15.0, 10.5, 1.5), (text.X, text.Baseline, text.Runs[0].Font.Size, text.Runs[0].Width, text.Runs[0].Rise));
        Assert.Equal(new SceneRect(7.5, 41, 10.5, 12), text.Box);
        var alone = Page(5, 5) with { Scale = 3 };
        Assert.Same(alone, ScenePages.Stack([alone]));
    }

    /// <summary>
    ///     Validates that pages with different backgrounds keep them, and leave the space between them empty.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_Stack_KeepsTheBackgroundOfEachPage()
    {
        // Arrange
        static Scene Page(Rgba32? background) => new(new SceneRect(0, 0, 20, 20), []) { Background = background };

        // Act
        var stack = ScenePages.Stack([Page(SkinTheme.White), Page(null), Page(SkinColors.Black)]);

        // Assert
        Assert.Null(stack.Background);
        Assert.Equal(
            [(new SceneRect(0, 0, 20, 20), SkinTheme.White), (new SceneRect(0, 60, 20, 20), SkinColors.Black)],
            stack.Items.Cast<ScenePath>().Select(p => (Scene.BoundsOf([p])!.Value, p.Fill!.Value)));
    }

    /// <summary>
    ///     Validates how a page break cuts: rectangles and upright lines are on every page they cross, a text is where its
    ///     baseline is, any other shape where it is as a whole, and nothing is lost.
    /// </summary>
    [Fact]
    public void PlantUmlSceneModel_Cut_KeepsEveryItem()
    {
        // Arrange
        static ScenePath Path(string id, IReadOnlyList<SceneSegment> segments) => new(segments) { Role = "x", Id = id };
        SceneItem[] items =
        [
            Path("rect", SceneShapes.Rect(0, 5, 10, 40)),
            Path("line", SceneShapes.Line(3, 5, 3, 45)),
            Path("turn", SceneShapes.Polyline((0, 8), (9, 8), (9, 18), (0, 18))),
            Path("head", SceneShapes.Polygon((0, 8), (4, 9), (0, 10))),
            Path("wide", SceneShapes.Polygon((0, 8), (4, 9), (0, 28))),
            Path("slant", SceneShapes.Line(0, 5, 9, 25)),
            Path("shared", SceneShapes.Line(0, 11, 9, 11)),
            Path("below", SceneShapes.Rect(0, 90, 5, 5)),
            new SceneText(0, 21, [], new SceneRect(0, 9, 5, 15)) { Role = "x", Id = "text" },
        ];

        // Act (the first and the second page have the strip from 10 to 12 in common)
        var pages = ScenePages.Cut(items, [(0, 12), (10, 20), (20, 50)]);

        // Assert
        string Of(int page) => string.Join(' ', pages[page].Select(i => $"{i.Id}:{Scene.BoundsOf([i])!.Value.Y}-{Scene.BoundsOf([i])!.Value.Bottom}"));
        Assert.Equal("rect:5-12 line:5-12 turn:8-12 head:8-10 wide:8-28 slant:5-25 shared:11-11", Of(0));
        Assert.Equal("rect:10-20 line:10-20 turn:10-18 shared:11-11", Of(1));
        Assert.Equal("rect:20-45 line:20-45 below:90-95 text:9-24", Of(2));
    }
}

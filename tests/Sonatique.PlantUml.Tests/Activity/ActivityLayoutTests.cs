using Sonatique.PlantUml.Activity;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Tests.Activity;

/// <summary>
///     Unit tests for the <c>ActivityLayout</c> unit: the placement of the tiles of an activity diagram (PlantUML's
///     "ftile" layout), its compression, its swimlanes, and its work limit.
/// </summary>
public class ActivityLayoutTests
{
    /// <summary>
    ///     Validates that a sequence of actions is stacked on one axis, 20 pixels apart after the compression, at
    ///     PlantUML's coordinates.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Sequence_StacksOnOneAxis()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout("start\n:Open the file;\n:Read the header;\nstop");

        // Assert
        var start = ActivityTestHelpers.Shapes(geometry, "start").Single();
        var boxes = ActivityTestHelpers.Shapes(geometry, "activity");
        Assert.Equal((145, 207), ((int)Math.Ceiling(geometry.Width), (int)Math.Ceiling(geometry.Height)));
        Assert.Equal(70.701, start.X + (start.Width / 2), 2);
        Assert.Equal((26.679, 55.0), (Math.Round(boxes[0].X, 3), Math.Round(boxes[0].Y, 3)));
        Assert.Equal((16.0, 110.094), (Math.Round(boxes[1].X, 3), Math.Round(boxes[1].Y, 3)));
        Assert.Equal(20, boxes[1].Y - (boxes[0].Y + boxes[0].Height), 3);
    }

    /// <summary>
    ///     Validates that the branches of an if are side by side below the diamond, joined again by a merge diamond.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_If_PlacesBranchesSideBySide()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout("start\nif (ok?) then (yes)\n:left;\nelse (no)\n:right;\nendif\nstop");

        // Assert
        var boxes = ActivityTestHelpers.Shapes(geometry, "activity");
        var diamonds = ActivityTestHelpers.Shapes(geometry, "diamond");
        Assert.Equal(2, diamonds.Count);
        Assert.True(boxes[0].X + boxes[0].Width < boxes[1].X);
        Assert.Equal(boxes[0].Y, boxes[1].Y, 3);
        Assert.True(boxes[0].Y > diamonds[0].Y + diamonds[0].Height && diamonds[1].Y > boxes[0].Y + boxes[0].Height);
    }

    /// <summary>
    ///     Validates the while loop: the hexagon above the body, the exit on the left and the loop arrow back, at
    ///     PlantUML's coordinates.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_While_PlacesTheTestAndTheBody()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout(ActivityTestHelpers.Fixture("06-while").Replace("@startuml\n", string.Empty, StringComparison.Ordinal).Replace("@enduml\n", string.Empty, StringComparison.Ordinal));

        // Assert
        var hexagon = ActivityTestHelpers.Shapes(geometry, "diamond").Single();
        var boxes = ActivityTestHelpers.Shapes(geometry, "activity");
        var hexagonBox = ActivityTestHelpers.Box(hexagon);
        Assert.Equal((41.0, 110.094), (Math.Round(hexagonBox.X, 3), Math.Round(hexagonBox.Y, 3)));
        Assert.Equal((42.191, 167.013), (Math.Round(boxes[1].X, 3), Math.Round(boxes[1].Y, 3)));
        Assert.Equal((26.508, 307.782), (Math.Round(boxes[3].X, 3), Math.Round(boxes[3].Y, 3)));
        Assert.Contains(geometry.Shapes, s => s.Role == "arrow-text" && s.Text!.Text == "no" && s.X < hexagonBox.X);
    }

    /// <summary>
    ///     Validates that the branches of a fork are between two bars, and a merge ends on a diamond.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Fork_PlacesBranchesBetweenBars()
    {
        // Act
        var (_, fork) = ActivityTestHelpers.Layout(":a;\nfork\n:b;\nfork again\n:c;\nend fork\n:d;");
        var (_, merge) = ActivityTestHelpers.Layout(":a;\nfork\n:b;\nfork again\n:c;\nend merge\n:d;");

        // Assert
        var bars = ActivityTestHelpers.Shapes(fork, "bar");
        var boxes = ActivityTestHelpers.Shapes(fork, "activity");
        Assert.Equal(2, bars.Count);
        Assert.True(boxes[1].Y > bars[0].Y && boxes[1].Y + boxes[1].Height < bars[1].Y);
        Assert.Equal(boxes[1].Y, boxes[2].Y, 3);
        Assert.Single(ActivityTestHelpers.Shapes(merge, "bar"));
        Assert.Single(ActivityTestHelpers.Shapes(merge, "diamond"));
    }

    /// <summary>
    ///     Validates that the instructions of each swimlane are drawn inside its columns, under its title.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_PlaceInstructionsInTheirColumns()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout("|A|\nstart\n:first;\n|B|\n:second;\n|A|\n:third;\nstop");

        // Assert
        var dividers = ActivityTestHelpers.Shapes(geometry, "lane-divider").Select(d => d.X).Order().ToList();
        var titles = ActivityTestHelpers.Shapes(geometry, "lane-title");
        var boxes = ActivityTestHelpers.Shapes(geometry, "activity").OrderBy(b => b.Y).ToList();
        Assert.Equal(3, dividers.Count);
        Assert.True(boxes[0].X > dividers[0] && boxes[0].X + boxes[0].Width < dividers[1]);
        Assert.True(boxes[1].X > dividers[1] && boxes[1].X + boxes[1].Width < dividers[2]);
        Assert.True(boxes[2].X > dividers[0] && boxes[2].X + boxes[2].Width < dividers[1]);
        Assert.All(titles, t => Assert.True(t.Y < boxes[0].Y));
    }

    /// <summary>
    ///     Validates that notes are drawn beside their action (the pointer touches it), and a partition frames its
    ///     instructions.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_NotesAndGroups_SurroundTheirInstructions()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout("partition Work {\n:a;\nnote right: beside\n}");

        // Assert
        var box = ActivityTestHelpers.Shapes(geometry, "activity").Single();
        var note = ActivityTestHelpers.Shapes(geometry, "note")[0];
        var frame = ActivityTestHelpers.Shapes(geometry, "partition")[0];
        Assert.True(ActivityTestHelpers.Box(note).X >= box.X + box.Width - 1e-6);
        Assert.True(frame.X < box.X && frame.X + frame.Width > box.X + box.Width && frame.Y < box.Y);
    }

    /// <summary>
    ///     Validates that an arrow meets the box of an action, not the point beside it, and that the text alone of an
    ///     icon has no padding.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_ActionShapes_ArrowsIgnoreThePoint()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout(":same; <<output>>\n:same;\n:same; <<icon>>");

        // Assert
        var boxes = ActivityTestHelpers.Shapes(geometry, "activity").Select(ActivityTestHelpers.Box).ToList();
        var texts = ActivityTestHelpers.Shapes(geometry, "activity-text");
        Assert.Equal(2, boxes.Count);
        Assert.Equal((boxes[1].X, boxes[1].Width + 10), (boxes[0].X, boxes[0].Width));
        Assert.All(texts, t => Assert.Equal(boxes[1].X + 10, t.X, 6));
        var arrows = geometry.Shapes.Where(s => s.Role == "arrow").ToList();
        Assert.All(arrows, a => Assert.Equal(boxes[1].X + (boxes[1].Width / 2), a.X, 6));
        Assert.Equal(texts[1].Y - boxes[1].Y - 10, texts[2].Y - arrows.Max(a => a.Y2), 6);
    }

    /// <summary>
    ///     Validates that a rule in the text of an action goes over the whole width with the point, and that the text
    ///     alone of an icon shows none, as in PlantUML.
    /// </summary>
    /// <param name="stereotype">The stereotype.</param>
    /// <param name="rules">The number of rules.</param>
    [Theory]
    [InlineData("output", 1)]
    [InlineData("icon", 0)]
    public void PlantUmlActivityLayout_RuleInAnAction_IsAsWideAsItsShape(string stereotype, int rules)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n:top\n----\nbottom; <<{stereotype}>>\n@enduml\n").LayoutScene();

        // Assert
        var drawn = scene.Items.OfType<ScenePath>().Where(p => p is { Role: "activity-text", Stroke.Color.A: > 0 }).Select(p => Scene.BoundsOf([p])!.Value).ToList();
        Assert.Equal(rules, drawn.Count);
        Assert.All(drawn, r => Assert.Equal(Scene.BoundsOf(scene.Items.Where(i => i.Role == "activity").ToList())!.Value.Width, r.Width, 6));
    }

    /// <summary>
    ///     Validates the frames: a folder has a line below its tab, a rectangle has its title in the middle, a card has a
    ///     line across below it, and the title of a partition has a cut corner.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    /// <param name="shapes">The expected kinds of the shapes of the frame.</param>
    [Theory]
    [InlineData("partition", "Rect Path")]
    [InlineData("group", "Rect Path")]
    [InlineData("package", "Polygon Line")]
    [InlineData("rectangle", "Rect")]
    [InlineData("card", "Rect Line")]
    public void PlantUmlActivityLayout_Frame_HasTheShapesOfItsKeyword(string keyword, string shapes)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout($"{keyword} One {{\n:a wide action;\n}}");

        // Assert
        var frame = ActivityTestHelpers.Shapes(geometry, "partition");
        var box = ActivityTestHelpers.Shapes(geometry, "activity").Single();
        Assert.Equal(shapes, string.Join(' ', frame.Select(s => s.Kind)));
        var bounds = ActivityTestHelpers.Box(frame[0]);
        Assert.True(bounds.X < box.X && bounds.X + bounds.Width > box.X + box.Width && bounds.Y < box.Y && bounds.Y + bounds.Height > box.Y + box.Height);
    }

    /// <summary>
    ///     Validates that notes for which PlantUML has no place are drawn: those of a group or a branch without an
    ///     instruction, the second one before the first instruction, and one there in a diagram with swimlanes.
    /// </summary>
    /// <param name="body">The diagram, with the notes n1, n2 and so on.</param>
    /// <param name="count">The number of notes.</param>
    [Theory]
    [InlineData("start\npartition One {\nnote right: n1\nnote right: n2\n}", 2)]
    [InlineData("note left: n1\nnote right: n2\nstart\n:a;", 2)]
    [InlineData("fork\nnote left: n1\nfork again\n:a;\nnote left: n2\nend fork", 2)]
    [InlineData("split\nnote left: n1\nnote left: n2\nsplit again\n:a;\nend split", 2)]
    [InlineData("repeat\nnote left: n1\nrepeat while (a)", 1)]
    [InlineData("|A|\n|B|\nnote left: n1\nnote right: n2\n:x;", 2)]
    [InlineData("|A|\n|B|\nfloating note left: n1\n:x;", 1)]
    [InlineData("|A|\nnote left: n1", 1)]
    public void PlantUmlActivityLayout_NoteWithoutAnAction_IsDrawn(string body, int count)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout(body);

        // Assert
        Assert.Equal(Enumerable.Range(1, count).Select(i => $"n{i}"), ActivityTestHelpers.Shapes(geometry, "note-text").Select(t => t.Text!.Text).Order());
    }

    /// <summary>
    ///     Validates that the text of an arrow is drawn once: where the parser gives one arrow to two instructions, and
    ///     at the arrows whose text PlantUML loses.
    /// </summary>
    /// <param name="body">The diagram, with the arrow text t.</param>
    [Theory]
    [InlineData("|A|\nstart\n:a;\n-> t;\nstop\n|B|\nstart\n:b;\nstop")]
    [InlineData(":a;\n-> t;\nend\npartition p {\n:b;\n}")]
    [InlineData(":a;\n-> t;\nstop\nnote right: n")]
    [InlineData("while (a)\n:b;\n-> t;\nbreak\n:c;\nendwhile")]
    [InlineData("while (a)\nif (b) then\n-> t;\nbreak\n:c;\nendif\nendwhile")]
    [InlineData("while (a)\n:b;\n-> t;\nbackward :c;\nendwhile")]
    [InlineData("|A|\n|B|\n|A|\nwhile (a)\n|B|\n:b;\n-> t;\nendwhile\n|A|\n:c;")]
    [InlineData("|A|\n|B|\n|A|\nrepeat\n:b;\n|B|\n:c;\nrepeat while (a) -> t;\n:d;")]
    [InlineData("while (a)\n:b;\nendwhile\n-> t;\nstop")]
    [InlineData("switch (a)\ncase (b)\n:c;\n-> t;\nendswitch")]
    [InlineData("|A|\n|B|\n|A|\nswitch (a)\ncase ()\n:c;\n|B|\n:d;\n-> t;\ncase ()\nendswitch")]
    [InlineData("fork\n:a;\n-> t;\nfork again\n:b;\nend merge\n:c;")]
    [InlineData(":a;\n-> t;\n-[#red]->\n:b;")]
    [InlineData("|A|\n|B|\n|A|\nwhile (a)\n|B|\n:b;\n(t) backward :c;\nendwhile")]
    [InlineData("|A|\n|B|\n|A|\nfork\n:a;\n-> t;\nfork again\n|B|\n:b;\nend merge")]
    [InlineData("|A|\n|B|\n|A|\nswitch (a)\ncase (t)\n|B|\n:b;\nendswitch")]
    [InlineData("|A|\n|B|\n|A|\nswitch (a)\ncase (b)\n|B|\n:c;\n-> t;\nendswitch")]
    [InlineData("|A|\n|B|\n|A|\nswitch (a)\ncase (b)\n|B|\n:c;\n-> t;\ncase (d)\n|A|\n:e;\nstop\nendswitch")]
    [InlineData("|A|\n|B|\n|A|\nswitch (a)\ncase (b)\nstop\ncase (d)\n|B|\n:c;\n|A|\n:e;\n-> t;\nendswitch")]
    [InlineData("if (a) then (t)\n-[#green]->\n:b;\nendif")]
    [InlineData("while (a) is (t)\n-[#green]->\n:b;\nendwhile")]
    public void PlantUmlActivityLayout_ArrowText_IsDrawnOnce(string body)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout(body);

        // Assert
        Assert.Single(geometry.Shapes, s => s.Text?.Text == "t");
    }

    /// <summary>
    ///     Validates that the color of an arrow that is not drawn changes nothing, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_ColorWithoutAnArrow_IsIgnored()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout("-[#red]->\nswitch (a)\n-[#red]->\ncase (b)\n:c;\nstop\n-[#red]->\ncase (d)\n:e;\nendswitch\n-[#red]->");

        // Assert
        Assert.Equal(["c", "e"], ActivityTestHelpers.Shapes(geometry, "activity-text").Select(t => t.Text!.Text));
    }

    /// <summary>
    ///     Validates that a branch that ends in another swimlane than its if is drawn with its action or its end, which
    ///     PlantUML loses.
    /// </summary>
    /// <param name="branch">The branch.</param>
    /// <param name="role">The role of its shape.</param>
    [Theory]
    [InlineData(":lost;\nkill", "activity")]
    [InlineData(":lost;\ndetach\nelse (s)\n|C|\n:e;", "activity")]
    [InlineData("stop", "stop")]
    [InlineData("(L)\ndetach", "connector")]
    public void PlantUmlActivityLayout_Swimlanes_BranchThatEndsInAnotherLane_IsDrawn(string branch, string role)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout($"|A|\n:x;\n|C|\nif (p) then (r)\n|A|\n{branch}\nendif");

        // Assert
        var x = BoxOf(geometry, "x");
        Assert.Contains(ActivityTestHelpers.Shapes(geometry, role), s => s.Y > x.Y + x.Height && s.X < x.X + x.Width);
        Assert.Single(geometry.Shapes, s => s.Text?.Text == "r");
    }

    /// <summary>
    ///     Validates that a fork with an empty branch has its bar and its diamond, which PlantUML loses with swimlanes.
    /// </summary>
    /// <param name="branches">The branches.</param>
    [Theory]
    [InlineData("fork again\n:a;")]
    [InlineData(":a;\nfork again")]
    public void PlantUmlActivityLayout_Swimlanes_MergeOfAnEmptyBranch_IsDrawn(string branches)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout($"|A|\n|B|\nfork\n{branches}\nend merge");

        // Assert
        Assert.Single(ActivityTestHelpers.Shapes(geometry, "bar"));
        Assert.Single(ActivityTestHelpers.Shapes(geometry, "diamond"));
    }

    /// <summary>
    ///     Validates that the end after a while in another swimlane, which PlantUML loses, is drawn with the arrow to it.
    /// </summary>
    /// <param name="end">The end.</param>
    [Theory]
    [InlineData("stop")]
    [InlineData("end")]
    public void PlantUmlActivityLayout_Swimlanes_EndAfterAWhile_IsDrawn(string end)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout($"|A|\n|C|\n|A|\nwhile (q) is (yes)\n:x;\nendwhile (no)\n|C|\n{end}");

        // Assert
        var x = BoxOf(geometry, "x");
        var node = ActivityTestHelpers.Box(ActivityTestHelpers.Shapes(geometry, end)[0]);
        Assert.True(node.X > x.X + x.Width);
        Assert.Contains(ActivityTestHelpers.Shapes(geometry, "arrow-head"), h => Math.Abs(h.X - (node.X + (node.Width / 2))) < 1 && Math.Abs(h.Y - node.Y) < 1);
    }

    /// <summary>
    ///     Validates that a note with no place in the drawing, which PlantUML loses, is refused at its line.
    /// </summary>
    /// <param name="body">The diagram.</param>
    /// <param name="line">The line of the note in the source.</param>
    [Theory]
    [InlineData("if (a) then\nnote left: n1\nnote right: n2\n:x;\nendif", 3)]
    [InlineData("if (a) then\n:x;\nelse\n:y;\nendif\nnote left: n1\nnote left: n2", 8)]
    [InlineData("if (a) then\n:x;\nelseif (b) then\nnote left: n1\nendif", 5)]
    [InlineData("|A|\n|B|\nif (a) then\n:x;\nelseif (b) then\n:y;\nendif\nnote left: n1", 9)]
    [InlineData("fork\nfloating note left: n1\nfork again\n:a;\nend fork", 3)]
    [InlineData("note left: n1\nfloating note left: n2\n:a;", 3)]
    public void PlantUmlActivityLayout_NoteWithoutAPlace_IsRefused(string body, int line)
    {
        var exception = Assert.Throws<PlantUmlException>(() => ActivityTestHelpers.Layout(body));
        Assert.Equal((PlantUmlDiagnosticCodes.StatementUnsupported, line, "a note needs an action beside it"), (exception.Code, exception.Line, exception.Message));
    }

    /// <summary>
    ///     Validates the lane without a name that PlantUML adds at the end: a blank of the size of a title stands right
    ///     of the last divider, and a frame around the whole diagram is drawn there again.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_EndWithALaneWithoutAName()
    {
        // Act
        var (_, plain) = ActivityTestHelpers.Layout("|A|\n:a;\n|B|\n:b;");
        var (_, framed) = ActivityTestHelpers.Layout("|A|\npartition One {\n:a;\n|B|\n:b;\n}");

        // Assert
        Assert.Equal(2, ActivityTestHelpers.Shapes(plain, "lane-title").Count);
        Assert.Equal(3, ActivityTestHelpers.Shapes(plain, "lane-divider").Count);
        var frames = ActivityTestHelpers.Shapes(framed, "partition").Where(s => s.Kind == ActivityShapeKind.Rect).ToList();
        Assert.Equal(3, frames.Count);
        Assert.True(frames[2].X > ActivityTestHelpers.Shapes(framed, "lane-divider").Max(d => d.X));
    }

    /// <summary>
    ///     Validates that the way back of a repeat between two swimlanes lies in the frame around the loop, also when a
    ///     note makes the body wider than the test, and that it runs beside the body.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_RepeatInAFrame_KeepsItsWayBackInTheFrame()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout(
            "|A|\npartition One {\nrepeat\n:Read the whole file;\nnote left: a note\n|B|\nrepeat while (Check it) is (yes) not (no)\n}");

        // Assert
        var frame = ActivityTestHelpers.Shapes(geometry, "partition").Where(s => s.Kind == ActivityShapeKind.Rect).ElementAt(1);
        var up = ActivityTestHelpers.Shapes(geometry, "arrow").Where(a => Math.Abs(a.X - a.X2) < 1e-6).MaxBy(a => Math.Abs(a.Y - a.Y2))!;
        Assert.InRange(up.X, frame.X, frame.X + frame.Width);
        Assert.Equal(133.853, frame.Width, 0.5);
    }

    /// <summary>
    ///     Validates that the lower line of a split lies in the swimlane where the last branch ends, not in one that is
    ///     only named after it.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_SplitEndsWhereItsLastBranchEnds()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout("|A|\nsplit\n:a;\n|B|\nend split");

        // Assert
        var middle = ActivityTestHelpers.Shapes(geometry, "lane-divider").Select(d => d.X).Order().ElementAt(1);
        var lines = ActivityTestHelpers.Shapes(geometry, "split");
        Assert.Equal(2, lines.Count);
        Assert.All(lines, l => Assert.True(Math.Max(l.X, l.X2) < middle));
    }

    /// <summary>
    ///     Validates that a layout over the work limit fails with plantuml-limit-exceeded, and a canceled layout stops.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_WorkLimitAndCancellation_StopTheLayout()
    {
        // Arrange
        var model = ActivityTestHelpers.Parse(ActivityTestHelpers.Fixture("08-fork").Replace("@startuml\n", string.Empty, StringComparison.Ordinal).Replace("@enduml\n", string.Empty, StringComparison.Ordinal));
        var limited = new PlantUmlLimits { MaxLayoutWork = 20 };
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var context = new DiagramRenderContext(PlantUmlLimits.Default, new PlantUml.Scenegraph.TextLayout(), canceled.Token);

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => ActivityLayout.Run(model, ActivityTestHelpers.Context(limited)));

        // Assert
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
        Assert.ThrowsAny<OperationCanceledException>(() => ActivityLayout.Run(model, context));
    }

    /// <summary>
    ///     Validates that every activity fixture lays out inside its size.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Fixtures_FitInTheirSize()
    {
        // Arrange
        var files = Directory.GetFiles(Path.Join(AppContext.BaseDirectory, "Fixtures", "activity"), "*.puml");

        // Act
        var geometries = files.Select(f => ActivityLayout.Run((ActivityModel)PlantUmlDocument.Parse(File.ReadAllText(f)).Diagram!, ActivityTestHelpers.Context())).ToList();

        // Assert
        Assert.NotEmpty(geometries);
        Assert.All(geometries, g => Assert.All(g.Shapes.Where(s => s.Kind == ActivityShapeKind.Rect && s.Role == "activity"), s =>
            Assert.True(s.X >= 0 && s.Y >= 0 && s.X + s.Width <= g.Width && s.Y + s.Height <= g.Height)));
    }

    /// <summary>
    ///     Validates that, when the first branch of an elseif chain changes swimlane, the arrows from both hexagons
    ///     reach their branches in the other lane (PlantUML's <c>ConnectionVerticalIn</c> drawn across the lanes).
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_ElseIfBranchInAnotherLane_DrawsArrowsFromTheHexagons()
    {
        // Act
        var geometry = LayoutFixture("22-elseif-lane-change");

        // Assert
        var heads = ActivityTestHelpers.Shapes(geometry, "arrow-head");
        var arrows = ActivityTestHelpers.Shapes(geometry, "arrow");
        foreach (var name in new[] { "Ship", "Wait" })
        {
            var box = BoxOf(geometry, name);
            Assert.Contains(heads, h => Math.Abs(h.X - (box.X + (box.Width / 2))) < 0.5 && Math.Abs(h.Y - box.Y) < 0.5);
        }

        var hexagons = TestHexagons(geometry, BoxOf(geometry, "Ship").Y);
        Assert.Equal(2, hexagons.Count);
        Assert.All(hexagons, hexagon =>
        {
            var (bottomX, bottomY) = (hexagon.X + (hexagon.Width / 2), hexagon.Y + hexagon.Height);
            Assert.Contains(arrows, a => Math.Abs(a.X - bottomX) < 0.5 && Math.Abs(a.Y - bottomY) < 1 && a.Y2 > a.Y);
        });
    }

    /// <summary>
    ///     Validates that the arrow from the last hexagon to an else branch in another swimlane, which PlantUML loses, is
    ///     drawn, and does not run through a hexagon.
    /// </summary>
    /// <param name="lanes">The swimlanes, from left to right.</param>
    /// <param name="chain">The branches between the first and the else branch.</param>
    [Theory]
    [InlineData("|A|\n|B|", "elseif (y) then (t2)\n:b;")]
    [InlineData("|A|\n|B|", "elseif (y) then (t2)\n|B|\n:b;")]
    [InlineData("|B|\n|A|", "elseif (y) then (t2)\n:b;")]
    [InlineData("|B|\n|A|", "elseif (y)\n|B|\n:b;\nelseif (w) then (t4)\n|A|\n:d;")]
    public void PlantUmlActivityLayout_Swimlanes_ElseInAnotherLaneAfterAnElseIf_HasItsArrow(string lanes, string chain)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout($"{lanes}\n|A|\nif (x) then (t1)\n:a;\n{chain}\nelse (t3)\n|B|\n:c;\nendif");

        // Assert
        var box = BoxOf(geometry, "c");
        var arrows = ActivityTestHelpers.Shapes(geometry, "arrow");
        var hexagons = TestHexagons(geometry, box.Y);
        var last = hexagons.MaxBy(h => h.X);
        Assert.Contains(ActivityTestHelpers.Shapes(geometry, "arrow-head"), h => Math.Abs(h.X - (box.X + (box.Width / 2))) < 0.5 && Math.Abs(h.Y - box.Y) < 0.5);
        Assert.Contains(arrows, a => Math.Abs(a.X - (last.X + last.Width)) < 0.5 && Math.Abs(a.Y - (last.Y + (last.Height / 2))) < 0.5 && a.X2 > a.X);
        Assert.DoesNotContain(arrows, a => Math.Abs(a.Y - a.Y2) < 1e-6 && hexagons.Any(h =>
            a.Y > h.Y + 0.5 && a.Y < h.Y + h.Height - 0.5 && Math.Min(a.X, a.X2) < h.X + (h.Width / 2) && Math.Max(a.X, a.X2) > h.X + (h.Width / 2)));
    }

    /// <summary>
    ///     Validates that the line from a break in another swimlane than its loop, which PlantUML loses, goes to the line
    ///     on the left of the loop.
    /// </summary>
    /// <param name="lanes">The swimlanes, from left to right.</param>
    /// <param name="start">The start of the loop.</param>
    /// <param name="end">The end of the loop.</param>
    [Theory]
    [InlineData("|A|\n|B|", "while (q)", "endwhile")]
    [InlineData("|B|\n|A|", "while (q)", "endwhile")]
    [InlineData("|A|\n|B|", "repeat", "repeat while (q)")]
    [InlineData("|B|\n|A|", "repeat", "repeat while (q)")]
    [InlineData("|A|\n|B|", "repeat\nif (v) then\nbreak\nendif", "repeat while (q)")]
    [InlineData("|B|\n|A|", "repeat\nif (v) then\n|B|\n:d;\nbreak\nendif\n|A|", "repeat while (q)")]
    public void PlantUmlActivityLayout_Swimlanes_BreakInAnotherLane_HasItsLine(string lanes, string start, string end)
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout($"{lanes}\n|A|\n:s;\n{start}\n:a;\nif (x) then\n|B|\n:b;\nbreak\nendif\n|A|\n:c;\n{end}\n:z;");

        // Assert
        var box = BoxOf(geometry, "b");
        var arrows = ActivityTestHelpers.Shapes(geometry, "arrow");
        var divider = ActivityTestHelpers.Shapes(geometry, "lane-divider").Select(d => d.X).Order().ElementAt(1);
        var line = Assert.Single(arrows, a => Math.Abs(a.Y - a.Y2) < 1e-6 && Math.Abs(a.X - (box.X + (box.Width / 2))) < 0.5 && a.Y > box.Y + box.Height);
        Assert.True(line.X < divider != line.X2 < divider, $"The line from {line.X} to {line.X2} ends in its own lane.");
        Assert.Contains(arrows, a => Math.Abs(a.X - a.X2) < 1e-6 && Math.Abs(a.X - line.X2) < 0.5 && Math.Min(a.Y, a.Y2) < line.Y + 0.5 && Math.Max(a.Y, a.Y2) > line.Y + 0.5);
    }

    /// <summary>
    ///     Validates that no line of another branch runs beside the arrow to an else branch in another swimlane, so
    ///     that a reader sees which answer leads where.
    /// </summary>
    /// <param name="lanes">The swimlanes, from left to right.</param>
    /// <param name="test">The second test.</param>
    [Theory]
    [InlineData("|A|\n|B|", "y")]
    [InlineData("|B|\n|A|", "y")]
    [InlineData("|B|\n|A|", "y\\ny\\ny\\ny\\ny\\ny\\ny\\ny")]
    public void PlantUmlActivityLayout_Swimlanes_ElseInAnotherLaneAfterAnElseIf_NoLineRunsBesideItsArrow(string lanes, string test)
    {
        // Arrange
        string[] heights = ["", "\n:2;", "\n:2;\n:3;"];
        string[] places = ["A", "B"];
        var bodies =
            from first in places
            from second in places
            from height1 in heights
            from height2 in heights
            from height3 in heights
            from label in new[] { string.Empty, " (no)" }
            select $"{lanes}\n|A|\nif (x) then (t1)\n|{first}|\n:a;{height1}\nelseif ({test}) then (t2)\n|{second}|\n:b;{height2}\nelse{label}\n|B|\n:c;{height3}\nendif";

        // Assert
        Assert.All(bodies, body =>
        {
            var (_, geometry) = ActivityTestHelpers.Layout(body);
            var box = BoxOf(geometry, "c");
            var last = TestHexagons(geometry, box.Y).MaxBy(h => h.X);
            var arrows = ActivityTestHelpers.Shapes(geometry, "arrow");
            var start = arrows.FindIndex(a => Math.Abs(a.X - (last.X + last.Width)) < 0.5 && Math.Abs(a.Y - (last.Y + (last.Height / 2))) < 0.5);
            var line = arrows[start..].TakeWhile((a, i) => i == 0 || (a.X == arrows[start + i - 1].X2 && a.Y == arrows[start + i - 1].Y2)).ToList();
            Assert.Equal((box.X + (box.Width / 2), box.Y), (line[^1].X2, line[^1].Y2), (e, a) => Math.Abs(e.Item1 - a.Item1) < 0.5 && Math.Abs(e.Item2 - a.Item2) < 0.5);
            Assert.DoesNotContain(line, a => arrows.Except(line).Any(b => RunBeside(a, b)));
        });
    }

    /// <summary>
    ///     Validates that the line from a break in another swimlane than its loop runs beside no other line, and stays
    ///     inside the swimlanes.
    /// </summary>
    /// <param name="lanes">The swimlanes, from left to right.</param>
    /// <param name="start">The start of the loop.</param>
    /// <param name="end">The end of the loop.</param>
    [Theory]
    [InlineData("|A|\n|B|", "while (q)", "endwhile")]
    [InlineData("|B|\n|A|", "while (q)", "endwhile")]
    [InlineData("|A|\n|B|", "repeat", "repeat while (q)")]
    [InlineData("|B|\n|A|", "repeat", "repeat while (q)")]
    public void PlantUmlActivityLayout_Swimlanes_BreakInAnotherLane_ItsLineIsAloneAndInsideTheLanes(string lanes, string start, string end)
    {
        // Arrange
        var bodies =
            from before in new[] { string.Empty, ":v;", ":v;\n:w;" }
            from other in new[] { string.Empty, "|A|\n:u;", "|A|\n:u;\n:t;", "|B|\n:u;", "|A|\n:u;\nstop" }
            from breakFirst in new[] { true, false }
            let branch = $"|B|\n{before}\nbreak"
            let branches = breakFirst ? $"{branch}\nelse\n{other}" : $"{other}\nelse\n{branch}"
            select $"{lanes}\n|A|\n:s;\n{start}\n:a;\nif (x) then\n{branches}\nendif\n|A|\n:c;\n{end}\n:z;";

        // Assert
        Assert.All(bodies, body =>
        {
            var (_, geometry) = ActivityTestHelpers.Layout(body);
            var arrows = ActivityTestHelpers.Shapes(geometry, "arrow");
            var dividers = ActivityTestHelpers.Shapes(geometry, "lane-divider").Select(d => d.X).Order().ToList();
            Assert.DoesNotContain(arrows, a => arrows.Any(b => b != a && RunBeside(a, b)));
            Assert.All(arrows, a => Assert.InRange(a.X2, dividers[0], dividers[^1]));
        });
    }

    /// <summary>
    ///     Validates that, when the branches of an elseif chain end in another swimlane, the line that joins them is
    ///     drawn only from the lane where they end (PlantUML's <c>ConnectionHline.getMinmax</c>): no part of it lies
    ///     entirely in the first lane, and it still joins the branches.
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_ElseIfMergeLine_DrawnOnlyInLanesWithOutcomes()
    {
        // Act
        var geometry = LayoutFixture("22-elseif-lane-change");

        // Assert
        var divider = ActivityTestHelpers.Shapes(geometry, "lane-divider").Select(d => d.X).Order().ElementAt(1);
        var (ship, wait) = (BoxOf(geometry, "Ship"), BoxOf(geometry, "Wait"));
        var loop = ActivityTestHelpers.Shapes(geometry, "diamond").Select(ActivityTestHelpers.Box).Single(b => b.Y > ship.Y);
        var lines = ActivityTestHelpers.Shapes(geometry, "arrow")
            .Where(a => Math.Abs(a.Y - a.Y2) < 1e-6 && a.Y > ship.Y + ship.Height && a.Y < loop.Y)
            .ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.True(Math.Max(l.X, l.X2) > divider));
        Assert.Contains(lines, l => Math.Min(l.X, l.X2) <= ship.X + (ship.Width / 2) + 0.5 && Math.Max(l.X, l.X2) >= wait.X + (wait.Width / 2) - 0.5);
    }

    /// <summary>
    ///     Validates that, when the branches of an elseif chain end in three swimlanes, the line that joins them runs
    ///     on without a gap across the dividers of the lanes between them (PlantUML draws each lane's part of the
    ///     <c>ConnectionHline</c> through the whole column of the lane, the divider margins included).
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_ElseIfMergeLineAcrossThreeLanes_HasNoGapAtTheDividers()
    {
        // Act
        var (_, geometry) = ActivityTestHelpers.Layout(
            "|Customer|\nstart\n:Choose item;\nif (in stock?) then (yes)\n  :Pick;\nelseif (on order?) then (yes)\n" +
            "  |Shop|\n  :Wait;\nelse (no)\n  |Bank|\n  :Refund;\nendif\nstop");

        // Assert
        var dividers = ActivityTestHelpers.Shapes(geometry, "lane-divider").Select(d => d.X).Order().ToList();
        var (pick, refund) = (BoxOf(geometry, "Pick"), BoxOf(geometry, "Refund"));
        var bottom = new[] { pick, BoxOf(geometry, "Wait"), refund }.Max(b => b.Y + b.Height);
        var stop = ActivityTestHelpers.Shapes(geometry, "stop").Select(ActivityTestHelpers.Box).MinBy(b => b.Y);
        var segments = ActivityTestHelpers.Shapes(geometry, "arrow")
            .Where(a => Math.Abs(a.Y - a.Y2) < 1e-6 && a.Y > bottom && a.Y < stop.Y)
            .Select(a => (Min: Math.Min(a.X, a.X2), Max: Math.Max(a.X, a.X2), a.Y))
            .ToList();
        var y = segments.Min(s => s.Y);
        var parts = segments.Where(s => Math.Abs(s.Y - y) < 1e-6).OrderBy(s => s.Min).ToList();
        var shown = string.Join(", ", parts.Select(p => $"{p.Min:0.#}-{p.Max:0.#}"));
        Assert.True(dividers.Count >= 3, $"Dividers: {string.Join(", ", dividers)}");
        var end = parts[0].Max;
        foreach (var part in parts.Skip(1))
        {
            Assert.True(part.Min <= end + 0.5, $"The merge line at y={y} has a gap at x={end:0.#}: {shown}; dividers {string.Join(", ", dividers.Select(d => d.ToString("0.#")))}.");
            end = Math.Max(end, part.Max);
        }

        Assert.True(parts[0].Min <= pick.X + (pick.Width / 2) + 0.5 && end >= refund.X + (refund.Width / 2) - 0.5, $"The merge line does not join the branches: {shown}.");
    }

    /// <summary>
    ///     Validates that, when the then branch of an if starts in another swimlane, its arrow first steps out of
    ///     the hexagon and runs below it, not through it (PlantUML's <c>ConnectionHorizontalThenVertical</c> drawn
    ///     across the lanes, merged in the limited way).
    /// </summary>
    [Fact]
    public void PlantUmlActivityLayout_Swimlanes_IfBranchInAnotherLane_LeavesBelowTheHexagon()
    {
        // Act
        var geometry = LayoutFixture("21-if-lane-change");

        // Assert
        var ship = BoxOf(geometry, "Ship");
        var hexagon = TestHexagons(geometry, ship.Y).Single();
        var shipX = ship.X + (ship.Width / 2);
        var horizontal = ActivityTestHelpers.Shapes(geometry, "arrow")
            .Single(a => Math.Abs(a.Y - a.Y2) < 1e-6 && Math.Abs(Math.Max(a.X, a.X2) - shipX) < 0.5 && a.Y < ship.Y);
        Assert.True(horizontal.Y >= hexagon.Y + (0.75 * hexagon.Height) - 0.5, $"The arrow runs at y={horizontal.Y}, through the hexagon.");
        Assert.True(horizontal.Y > hexagon.Y + hexagon.Height);
        Assert.True(Math.Min(horizontal.X, horizontal.X2) < hexagon.X, "The step does not leave the hexagon on its left.");
    }

    /// <summary>
    ///     Lays out an activity fixture.
    /// </summary>
    /// <param name="name">The name of the fixture without extension.</param>
    /// <returns>The geometry.</returns>
    private static ActivityGeometry LayoutFixture(string name) =>
        ActivityLayout.Run((ActivityModel)PlantUmlDocument.Parse(ActivityTestHelpers.Fixture(name)).Diagram!, ActivityTestHelpers.Context());

    /// <summary>
    ///     Decides whether two lines run beside each other so near that a reader takes one for the other.
    /// </summary>
    /// <param name="a">The first line.</param>
    /// <param name="b">The second line.</param>
    /// <returns>True for two parallel lines nearer than 8 pixels over more than 10 pixels.</returns>
    private static bool RunBeside(ActivityShape a, ActivityShape b)
    {
        static bool Near(double a, double a2, double b, double b2, double from, double to, double from2, double to2) =>
            Math.Abs(a - a2) < 1e-6 && Math.Abs(b - b2) < 1e-6 && Math.Abs(a - b) < 8 &&
            Math.Min(Math.Max(from, to), Math.Max(from2, to2)) - Math.Max(Math.Min(from, to), Math.Min(from2, to2)) > 10;

        return Near(a.X, a.X2, b.X, b.X2, a.Y, a.Y2, b.Y, b.Y2) || Near(a.Y, a.Y2, b.Y, b.Y2, a.X, a.X2, b.X, b.X2);
    }

    /// <summary>
    ///     Gets the bounds of the action box that holds a text.
    /// </summary>
    /// <param name="geometry">The geometry.</param>
    /// <param name="text">The text of the action.</param>
    /// <returns>The bounds of the box.</returns>
    private static SceneRect BoxOf(ActivityGeometry geometry, string text)
    {
        var label = ActivityTestHelpers.Shapes(geometry, "activity-text").Single(t => t.Text!.Text == text);
        var box = ActivityTestHelpers.Shapes(geometry, "activity")
            .Single(b => label.X > b.X && label.X < b.X + b.Width && label.Y > b.Y && label.Y < b.Y + b.Height);
        return new SceneRect(box.X, box.Y, box.Width, box.Height);
    }

    /// <summary>
    ///     Gets the bounds of the hexagons above a height, from left to right.
    /// </summary>
    /// <param name="geometry">The geometry.</param>
    /// <param name="belowY">The height the hexagons lie above.</param>
    /// <returns>The bounds.</returns>
    private static List<SceneRect> TestHexagons(ActivityGeometry geometry, double belowY) =>
        ActivityTestHelpers.Shapes(geometry, "diamond")
            .Select(ActivityTestHelpers.Box)
            .Where(b => b.Y + b.Height < belowY)
            .OrderBy(b => b.X)
            .ToList();
}

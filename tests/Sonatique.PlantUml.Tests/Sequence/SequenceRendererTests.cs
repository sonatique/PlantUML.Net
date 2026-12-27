using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Tests.Sequence;

/// <summary>
///     Unit tests for the <c>SequenceRenderer</c> unit: the scene items of participants, life lines, activations,
///     messages and their heads, notes, groups, dividers, boxes, and destroyed life lines.
/// </summary>
public class SequenceRendererTests
{
    /// <summary>
    ///     Validates that every participant kind draws its head and tail with the theme's colors and its id.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Participants_DrawEveryKind()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("actor A\nboundary B\ncontrol C\nentity E\ndatabase D\ncollections L\nqueue Q\nparticipant P\nA -> P");

        // Assert
        foreach (var code in new[] { "A", "B", "C", "E", "D", "L", "Q", "P" })
        {
            Assert.NotEmpty(SequenceTestHelpers.Bounds(scene, "participant-head", code));
            Assert.NotEmpty(SequenceTestHelpers.Bounds(scene, "participant-tail", code));
            Assert.Contains(scene.Items.OfType<SceneText>(), t => t.Role == "participant-head" && t.Id == code);
        }

        var participant = scene.Items.OfType<ScenePath>().First(p => p.Role == "participant-head" && p.Id == "P");
        Assert.Equal(SkinTheme.GreyBlue, participant.Fill);
        Assert.Equal(SkinTheme.LineColor, participant.Stroke!.Color);
        Assert.Equal(0.5, participant.Stroke.Width);
    }

    /// <summary>
    ///     Validates the circled character of every participant kind: a circle of radius 11 at the top left of the texts,
    ///     which start 28 right of its left side, with the outline that PlantUML gives it.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="line">The width of the outline of the circle, or 0 for none.</param>
    [Theory]
    [InlineData("participant", 1)]
    [InlineData("collections", 1)]
    [InlineData("queue", 0.5)]
    [InlineData("actor", 0)]
    [InlineData("boundary", 0)]
    [InlineData("control", 0)]
    [InlineData("entity", 0)]
    [InlineData("database", 0)]
    public void PlantUmlSequenceRenderer_Spot_IsLeftOfTheStereotypes(string kind, double line)
    {
        // Act
        var scene = SequenceTestHelpers.Draw($"hide footbox\n{kind} A <<(C,red) longer than the name>>\n{kind} B <<(D)>>");

        // Assert
        var circles = scene.Items.OfType<ScenePath>().Where(p => p.Role == "class-spot").ToList();
        Assert.All(circles, c => Assert.Equal((22, 22), (Scene.BoundsOf([c])!.Value.Width, Scene.BoundsOf([c])!.Value.Height)));
        Assert.Equal([("A", new Rgba32(255, 0, 0, 255), line), ("B", new Rgba32(0xAD, 0xD1, 0xB2, 255), line)], circles.Select(c => (c.Id!, c.Fill!.Value, c.Stroke?.Width ?? 0)));
        var texts = scene.Items.OfType<SceneText>().Where(t => t.Role is "participant-head" or "class-spot-text").ToList();
        Assert.Equal(["C", "\u00ABlonger than the name\u00BB", "A", "D", "B"], texts.Select(t => t.Text));
        Assert.Equal([true, false], texts.Skip(1).Take(2).Select(t => t.Runs[0].Font.Italic));
        var (first, second) = (Scene.BoundsOf([circles[0]])!.Value, Scene.BoundsOf([circles[1]])!.Value);
        Assert.Equal((first.X + 28, first.Y), (texts[1].X, texts[1].Box.Y));
        Assert.Equal((second.X + 28, second.Y), (texts[4].X, texts[4].Box.Y));
        Assert.Equal(first.X + 11, texts[0].X + (texts[0].Box.Width / 2), 6);
    }

    /// <summary>
    ///     Validates that a rule in the name of a participant with a circle goes from the space before the text to the
    ///     right side of the box, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_RuleBesideASpot_StartsAtTheText()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("hide footbox\nparticipant \"top\\n----\\nbottom\" as A <<(C,red) s>>");

        // Assert
        var paths = scene.Items.OfType<ScenePath>().Where(p => p.Role == "participant-head").Select(p => Scene.BoundsOf([p])!.Value).ToList();
        var (box, rule) = (paths[0], paths.Single(b => b.Height == 0));
        Assert.Equal((box.X + 28, box.Right), (rule.X, rule.Right));
    }

    /// <summary>
    ///     Validates the life lines (dashed 5,5, and dotted in a delay) and the activation boxes (white, outlined).
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_LifelinesAndActivations()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("A -> B ++ : x\n...\nB --> A -- : y");

        // Assert
        var lines = scene.Items.OfType<ScenePath>().Where(p => p.Role == "lifeline").ToList();
        Assert.Contains(lines, l => l.Stroke!.Dash is [5, 5]);
        Assert.Contains(lines, l => l.Stroke!.Dash is [1, 4]);

        // (each of the two parts of the box beside the delay has a fill, and lines on three sides)
        var activation = scene.Items.OfType<ScenePath>().Where(p => p.Role == "activation").ToList();
        Assert.Equal([SkinTheme.White, null, SkinTheme.White, null], activation.Select(a => a.Fill));
        Assert.Equal([SkinTheme.White, SkinTheme.LineColor, SkinTheme.White, SkinTheme.LineColor], activation.Select(a => a.Stroke!.Color));
        Assert.All(activation, a => Assert.Equal(10, Scene.BoundsOf([a])!.Value.Width, 3));
        Assert.Equal([6, 6], activation.Where(a => a.Fill is null).Select(a => a.Segments.Count));
    }

    /// <summary>
    ///     Validates that a created participant has one head, drawn after the life lines and before its message, and that
    ///     the smaller one of a number and a label is at half the height of the other.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_CreatedHeadAndNumber()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("autonumber\nA -> B : one\\ntwo\\nthree\ncreate C\nA -> C : new");

        // Assert
        var heads = SequenceTestHelpers.Texts(scene, "participant-head");
        Assert.Equal(["A", "B", "C"], heads.Select(t => t.Text));
        Assert.Equal(["A", "B", "C"], SequenceTestHelpers.Texts(scene, "participant-tail").Select(t => t.Text));
        Assert.True(heads[2].Baseline > SequenceTestHelpers.Texts(scene, "message-text")[2].Baseline);
        var items = scene.Items.ToList();
        Assert.InRange(items.IndexOf(heads[2]), items.FindLastIndex(i => i.Role == "lifeline"), items.FindLastIndex(i => i.Role == "message"));
        Assert.Equal(SequenceTestHelpers.Texts(scene, "message-text")[1].Baseline, SequenceTestHelpers.Texts(scene, "message-number")[0].Baseline, 3);
    }

    /// <summary>
    ///     Validates the message heads: filled, open, half, cross and circle, on either end, and the dotted body.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Messages_DrawHeadsAndBodies()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("A -> B\nA ->> B\nA -\\ B\nA ->x B\nA ->o B\nA <-> B\nB --> A");

        // Assert
        var heads = scene.Items.OfType<ScenePath>().Where(p => p.Role == "message-head").ToList();
        Assert.Equal(9, heads.Count);
        Assert.Equal(2, heads.Count(h => h.Fill is null));
        var bodies = scene.Items.OfType<ScenePath>().Where(p => p.Role == "message").ToList();
        Assert.Equal(7, bodies.Count);
        Assert.Equal([2, 2], bodies[^1].Stroke!.Dash);
        Assert.All(bodies.Take(6), b => Assert.Null(b.Stroke!.Dash));
    }

    /// <summary>
    ///     Validates that a thick arrow draws its line and its open head with the arrow's width, while its filled and half
    ///     heads keep a 1 pixel outline, as in PlantUML, so that the heads do not grow over the labels.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_ThickArrow_HeadsKeepAThinOutline()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("skinparam sequenceArrowThickness 4\nA -> B\nA -\\ B\nA -/ B\nA ->> B");

        // Assert
        var heads = scene.Items.OfType<ScenePath>().Where(p => p.Role == "message-head").ToList();
        Assert.Equal([1.0, 1.0, 1.0, 4.0], heads.Select(h => h.Stroke!.Width));
        Assert.Equal([true, true, true, false], heads.Select(h => h.Fill is not null));
        var bodies = scene.Items.OfType<ScenePath>().Where(p => p.Role == "message").ToList();
        Assert.All(bodies, b => Assert.Equal(4, b.Stroke!.Width));
    }

    /// <summary>
    ///     Validates that a divider and a group whose line is transparent have no line, not a black one.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_TransparentLine_IsNotDrawn()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("skinparam sequenceDividerBorderColor transparent\nskinparam sequenceGroupBorderColor transparent\nA -> B\n== d ==\nalt c\nA -> B\nelse e\nA -> B\nend");

        // Assert
        var paths = scene.Items.OfType<ScenePath>().Where(p => p.Role is "divider" or "group" or "group-header" or "group-else").ToList();
        Assert.Contains(paths, p => p.Role == "group-else");
        Assert.DoesNotContain(paths, p => p.Stroke?.Color == SkinTheme.Black);
    }

    /// <summary>
    ///     Validates a self message: three lines and a head pointing back to the life line, and a numbered label.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_SelfMessage_LoopNumberAndLabel()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("autonumber\nA -> A : loop");

        // Assert
        Assert.Equal(3, SequenceTestHelpers.Bounds(scene, "message").Count);
        Assert.Single(SequenceTestHelpers.Bounds(scene, "message-head"));
        Assert.Equal("1", Assert.Single(SequenceTestHelpers.Texts(scene, "message-number")).Text);
        Assert.Equal("loop", Assert.Single(SequenceTestHelpers.Texts(scene, "message-text")).Text);
        Assert.True(SequenceTestHelpers.Texts(scene, "message-number")[0].Runs[0].Font.Bold);
    }

    /// <summary>
    ///     Validates the notes: a sheet with a folded corner, a hexagon and a rectangle, with the note color.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Notes_DrawShapes()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("A -> B\nnote over A : n\nhnote over A : h\nrnote over A : r");

        // Assert
        var notes = scene.Items.OfType<ScenePath>().Where(p => p.Role == "note").ToList();
        Assert.Equal(4, notes.Count);
        Assert.All(notes, n => Assert.Equal(SkinTheme.NoteBackground, n.Fill));
        Assert.Equal(7, notes[2].Segments.Count);
        Assert.Equal(3, SequenceTestHelpers.Texts(scene, "note-text").Count);
    }

    /// <summary>
    ///     Validates a group: its header tab, its frame, its texts, and a dashed section line.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Groups_DrawTabFrameAndSections()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("alt #LightYellow yes\nA -> B\nelse no\nA -> B\nend");

        // Assert
        Assert.Single(SequenceTestHelpers.Bounds(scene, "group-header"));
        Assert.Single(SequenceTestHelpers.Bounds(scene, "group"));
        Assert.Single(SequenceTestHelpers.Bounds(scene, "group-fill"));
        var section = scene.Items.OfType<ScenePath>().Single(p => p.Role == "group-else");
        Assert.Equal([2, 2], section.Stroke!.Dash);
        Assert.Equal(["alt", "[yes]", "[no]"], SequenceTestHelpers.Texts(scene, "group-text").Select(t => t.Text));
    }

    /// <summary>
    ///     Validates the fills of groups in groups: the outer one is drawn first, a section without a color has the one of
    ///     its frame, and neighbors of one color are one box.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_GroupFills_OuterFirstAndOnePerColor()
    {
        // Act
        var scene = SequenceTestHelpers.Draw(
            "alt#Gold #Red a\nopt #Lime b\nA -> B\nend\nelse c\nA -> B\nelse #Blue d\nA -> B\nend\nalt e\nA -> B\nelse #Red\nA -> B\nend");

        // Assert
        var fills = scene.Items.OfType<ScenePath>().Where(p => p.Role == "group-fill").ToList();
        Assert.Equal(
            [new Rgba32(255, 0, 0, 255), new(0, 0, 255, 255), new(0, 255, 0, 255), new(255, 0, 0, 255)],
            fills.Select(p => p.Fill!.Value));
        Assert.Single(scene.Items.OfType<ScenePath>(), p => p.Role == "group-header" && p.Fill == new Rgba32(255, 215, 0, 255));
        Assert.Equal(Scene.BoundsOf([fills[0]])!.Value.Bottom, Scene.BoundsOf([fills[1]])!.Value.Y, 3);
    }

    /// <summary>
    ///     Validates that the parameter for the body of groups fills every section without a color of its own, also after a
    ///     section with one, and a partition.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_GroupBodyColor_FillsWhatHasNoColor()
    {
        // Act
        var scene = SequenceTestHelpers.Draw(
            "skinparam sequenceGroupBodyBackgroundColor #Blue\nalt #Red a\nA -> B\nelse b\nA -> B\nelse #Lime c\nA -> B\nend\nloop d\nA -> B\nend\npartition e\nA -> B\nend\npartition #Red f\nA -> B\nelse g\nA -> B\nend");

        // Assert
        Rgba32 red = new(255, 0, 0, 255), blue = new(0, 0, 255, 255), lime = new(0, 255, 0, 255);
        Assert.Equal([red, blue, lime, blue, blue, red], scene.Items.OfType<ScenePath>().Where(p => p.Role == "group-fill").Select(p => p.Fill!.Value));
    }

    /// <summary>
    ///     Validates that the parameters of groups change the sections of a partition, but not its frame and its title.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_GroupParameters_KeepTheFrameOfAPartition()
    {
        // Act
        var scene = SequenceTestHelpers.Draw(
            "skinparam sequenceGroupBorderColor #Red\nskinparam sequenceGroupHeaderFontColor #Red\nskinparam sequenceGroupFontColor #Red\npartition a\nA -> B\nelse b\nA -> B\nend");

        // Assert
        var red = new Rgba32(255, 0, 0, 255);
        Assert.Equal(
            [("group", SkinTheme.Black), ("group-else", red)],
            scene.Items.OfType<ScenePath>().Where(p => p.Role is "group" or "group-else").Select(p => (p.Role!, p.Stroke!.Color)));
        Assert.Equal([("a", SkinTheme.Black), ("[b]", red)], SequenceTestHelpers.Texts(scene, "group-text").Select(t => (t.Text, t.Runs[0].Color)));
    }

    /// <summary>
    ///     Validates a partition: no tab, a frame and a fill from one side of the diagram to the other, also inside another
    ///     group, the title in their middle, and no fill of a section.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Partition_IsAsWideAsTheDiagram()
    {
        // Act
        var scene = SequenceTestHelpers.Draw(
            "participant A\nparticipant B\nparticipant C\nloop\npartition #Red a\\nb\nB -> C\nelse #Blue\nB -> C\nend\nend");

        // Assert
        Assert.Single(SequenceTestHelpers.Bounds(scene, "group-header"));
        var frame = SequenceTestHelpers.Bounds(scene, "group").MaxBy(b => b.Width);
        Assert.Equal(10, frame.X, 3);
        Assert.InRange(frame.Right, scene.ViewBox.Width - 12, scene.ViewBox.Width - 10);
        Assert.Equal(frame, Assert.Single(SequenceTestHelpers.Bounds(scene, "group-fill")));
        var title = SequenceTestHelpers.Texts(scene, "group-text").Single(t => t.Text.StartsWith('a'));
        Assert.Equal("a\\nb", title.Text);
        Assert.True(title.X > frame.X + (frame.Width * 0.3) && title.X < frame.X + (frame.Width / 2));
    }

    /// <summary>
    ///     Validates a divider (with and without text), a box with its title, a delay text, and the cross of a destroyed
    ///     life line in PlantUML's color.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_DividersBoxesDelaysAndDestroy()
    {
        // Act
        var scene = SequenceTestHelpers.Draw("box Team\nparticipant A\nend box\nA -> B\n== Phase ==\n====\n... wait ...\nA -> B !!");

        // Assert
        Assert.Equal(5, SequenceTestHelpers.Bounds(scene, "divider").Count);
        Assert.Equal("Phase ", Assert.Single(SequenceTestHelpers.Texts(scene, "divider-text")).Text);
        Assert.Single(SequenceTestHelpers.Bounds(scene, "box"));
        Assert.Equal("Team", Assert.Single(SequenceTestHelpers.Texts(scene, "box-text")).Text);
        Assert.Equal("wait ", Assert.Single(SequenceTestHelpers.Texts(scene, "delay-text")).Text);
        var destroy = scene.Items.OfType<ScenePath>().Single(p => p.Role == "destroy");
        Assert.Equal(new Rgba32(0xA8, 0x00, 0x36, 255), destroy.Stroke!.Color);
    }

    /// <summary>
    ///     Validates that the scene is moved by the offset of the layout and that its view box is the body size.
    /// </summary>
    [Fact]
    public void PlantUmlSequenceRenderer_Render_MovesByOffsetAndSizesViewBox()
    {
        // Arrange
        var (model, geometry) = SequenceTestHelpers.Layout("A -> B\nnote left of A : a note that sticks out on the left");

        // Act
        var scene = Assert.Single(SequenceRenderer.Render(model, geometry));

        // Assert
        Assert.True(geometry.OffsetX > 0);
        Assert.Equal(new SceneRect(0, 0, geometry.Width, geometry.Height), scene.ViewBox);
        var head = SequenceTestHelpers.Bounds(scene, "participant-head", "A")[0];
        Assert.Equal(geometry.Participants[0].PosB + geometry.OffsetX, head.X, 3);
        Assert.Equal(15, SequenceTestHelpers.Bounds(scene, "note")[0].X, 3);
    }
}

using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Unit tests of the SvekRenderer unit: <see cref="SvekRenderer"/> (the scene, the links with their styles,
///     decorations, and labels, the notes with their pointers) and <see cref="SvekClusterImage"/> (the container
///     symbols).
/// </summary>
public class SvekRendererTests
{
    /// <summary>The text layout of the tests.</summary>
    private static readonly TextLayout Text = new();

    /// <summary>
    ///     Validates the scene of a placed diagram: the margins around the placement, the theme's background, and the
    ///     paint order (clusters, entities, notes, links) with the entity images drawn at their places.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_Render_MarginsBackgroundAndOrder()
    {
        // Arrange
        var package = new SvekCluster("P") { Image = SvekRenderer.ClusterImage(ClusterSymbol.Rectangle, "P", "P", [], SkinTheme.Default, Text, default) };
        var (a, b) = (Entity("A", parent: package), Entity("B"));
        var note = new SvekNote("N", "note") { Target = b };
        var diagram = new SvekDiagram { Entities = [a, b], Clusters = [package], Notes = [note], Links = [new SvekLink("l", a, b)] };
        var placement = Place(diagram);

        // Act
        var scene = SvekRenderer.Render(diagram, placement);

        // Assert
        Assert.Equal(new SceneRect(0, 0, placement.Width + 21, placement.Height + 28), scene.ViewBox);
        Assert.Equal(SkinColors.White, scene.Background);
        var roles = scene.Items.Select(i => i.Role).ToList();
        Assert.True(roles.IndexOf("cluster") < roles.IndexOf("entity"));
        Assert.True(roles.LastIndexOf("entity") < roles.IndexOf("note"));
        Assert.True(roles.LastIndexOf("note-text") < roles.IndexOf("link"));
        var drawnA = Scene.BoundsOf(scene.Items.Where(i => i.Role == "entity" && i.Id == "A"))!.Value;
        var placedA = BoxOf(placement, "A");
        Assert.Equal((placedA.X + 6, placedA.Y + 12), (drawnA.X, drawnA.Y));
    }

    /// <summary>
    ///     Validates the strokes of the line styles: solid 1, dashed (7, 7), dotted (1, 3), bold 2, a thickness, and a
    ///     color.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_LineStyles()
    {
        // Arrange
        var red = new Rgba32(255, 0, 0, 255);
        SceneStroke StrokeOf(SvekLink link) =>
            ((ScenePath)SvekRenderer.DrawLink(new PlacedLink(link, [new(0, 0), new(0, 100)]), SkinTheme.Default, 0, 0).Single(i => i.Role == "link")).Stroke!;
        var (a, b) = (Entity("A"), Entity("B"));

        // Act
        var solid = StrokeOf(new SvekLink("s", a, b));
        var dashed = StrokeOf(new SvekLink("d", a, b) { Style = LinkStyle.Dashed });
        var dotted = StrokeOf(new SvekLink("o", a, b) { Style = LinkStyle.Dotted });
        var bold = StrokeOf(new SvekLink("b", a, b) { Style = LinkStyle.Bold });
        var thick = StrokeOf(new SvekLink("t", a, b) { Thickness = 3, Color = red });

        // Assert
        Assert.Equal((SkinTheme.LineColor, 1.0), (solid.Color, solid.Width));
        Assert.Null(solid.Dash);
        Assert.Equal([7, 7], dashed.Dash!);
        Assert.Equal([1, 3], dotted.Dash!);
        Assert.Equal(2, bold.Width);
        Assert.Equal((red, 3.0), (thick.Color, thick.Width));
    }

    /// <summary>
    ///     Validates the decorations of a link: drawn at each end with their fills, and the line stopping at their
    ///     contact length.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_DecorationsAndShortenedLine()
    {
        // Arrange
        var link = new SvekLink("l", Entity("A"), Entity("B")) { TailDecor = LinkDecor.Composition, HeadDecor = LinkDecor.Arrow };

        // Act
        var items = SvekRenderer.DrawLink(new PlacedLink(link, [new(0, 0), new(0, 100)]), SkinTheme.Default, 0, 0);

        // Assert
        var line = (ScenePath)items.Single(i => i.Role == "link");
        Assert.Equal((0, 12), (line.Segments[0].X, line.Segments[0].Y));
        Assert.Equal(95, line.Segments[^1].Y, 9);
        var tail = (ScenePath)items.Single(i => i.Role == "link-tail");
        var head = (ScenePath)items.Single(i => i.Role == "link-head");
        Assert.Equal(SkinTheme.LineColor, tail.Fill);
        Assert.Equal(SkinTheme.LineColor, head.Fill);
        Assert.Equal(100, Scene.BoundsOf([head])!.Value.Bottom, 9);
        Assert.Equal(0, Scene.BoundsOf([tail])!.Value.Y, 9);
        Assert.All(items, i => Assert.Equal("l", i.Id));
    }

    /// <summary>
    ///     Validates the sign in the middle of a link against the numbers of PlantUML's <c>MiddleCircle</c> (radius 6,
    ///     stroke 1.5) and <c>MiddleCircleCircled</c> (arcs of radius 10 over 90 degrees around the direction of the line;
    ///     with two arcs a disc of radius 10 erases the line first): no reference picture has it, as PlantUML's own layout
    ///     leaves it out.
    /// </summary>
    /// <param name="middle">The sign.</param>
    /// <param name="boxes">
    ///     The fill, the stroke width, and the box of every part on a line from (0, 0) to (0, 100): left, top, right,
    ///     bottom (of an arc, the box of its two ends).
    /// </param>
    [Theory]
    [InlineData("Circle", "#FFFFFF 1.5 -6 44 6 56")]
    [InlineData("CircleLeft", "none 1.5 -7.071 42.929 7.071 42.929|#FFFFFF 1.5 -6 44 6 56")]
    [InlineData("CircleRight", "none 1.5 -7.071 57.071 7.071 57.071|#FFFFFF 1.5 -6 44 6 56")]
    [InlineData("CircleBoth", "#FFFFFF 0 -10 40 10 60|none 1.5 -7.071 57.071 7.071 57.071|none 1.5 -7.071 42.929 7.071 42.929|#FFFFFF 1.5 -6 44 6 56")]
    public void PlantUmlSvekRenderer_DrawLink_MiddleSign_HasPlantUmlNumbers(string middle, string boxes)
    {
        // Arrange
        var link = new SvekLink("l", Entity("A"), Entity("B")) { Middle = Enum.Parse<LinkMiddle>(middle) };

        // Act
        var items = SvekRenderer.DrawLink(new PlacedLink(link, [new(0, 0), new(0, 100)]), SkinTheme.Default, 0, 0);

        // Assert
        var parts = items.OfType<ScenePath>().Where(i => i.Role == "link-middle").ToList();
        Assert.Equal(boxes, string.Join('|', parts.Select(p =>
        {
            Assert.Equal(SkinTheme.LineColor, p.Stroke?.Color ?? SkinTheme.LineColor);
            var points = p.Segments.Where(s => s.Kind != SceneSegmentKind.Close).ToList();
            return FormattableString.Invariant($"{(p.Fill == SkinColors.White ? "#FFFFFF" : "none")} {p.Stroke?.Width ?? 0} {points.Min(s => s.X):0.###} {points.Min(s => s.Y):0.###} {points.Max(s => s.X):0.###} {points.Max(s => s.Y):0.###}");
        })));
    }

    /// <summary>
    ///     Validates that the sign is at the middle of the line as it is drawn, which stops before the sign at its end, and
    ///     turns with it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_MiddleSign_IsOnTheCurve()
    {
        // Arrange
        var straight = new SvekLink("s", Entity("A"), Entity("B")) { Middle = LinkMiddle.CircleRight, HeadDecor = LinkDecor.Extends };
        var curved = new SvekLink("c", Entity("A"), Entity("B")) { Middle = LinkMiddle.Circle };

        // Act
        static SceneRect Bounds(SvekLink link, params SvekPoint[] route) =>
            Scene.BoundsOf([SvekRenderer.DrawLink(new PlacedLink(link, route), SkinTheme.Default, 0, 0).OfType<ScenePath>().Last(i => i.Role == "link-middle") with { Stroke = null }])!.Value;
        var onLine = Bounds(straight, new(0, 0), new(118, 0));
        var onCurve = Bounds(curved, new(0, 0), new(50, 100), new(100, 0));
        var arc = SvekGeometry.MiddleSign(LinkMiddle.CircleRight, [new(0, 0), new(0, 100), new(100, 100)])[0].Segments;
        var middle = SvekGeometry.MiddleSign(LinkMiddle.Circle, [new(0, 0), new(0, 100), new(100, 100)])[0].Segments.Where(s => s.Kind != SceneSegmentKind.Close).ToList();

        // Assert: the middle of 0 to 100, and the top of the curve
        Assert.Equal((44.0, -6.0), (Math.Round(onLine.X, 6), Math.Round(onLine.Y, 6)));
        Assert.Equal((44.0, 44.0), (Math.Round(onCurve.X, 6), Math.Round(onCurve.Y, 6)));

        // Halfway around a corner the line runs at 45 degrees, so the arc of 90 degrees starts right above and ends right
        var (x, y) = ((middle.Min(s => s.X) + middle.Max(s => s.X)) / 2, (middle.Min(s => s.Y) + middle.Max(s => s.Y)) / 2);
        Assert.Equal((10.0, 0.0), (Math.Round(arc[0].X - x, 6), Math.Round(arc[0].Y - y, 6)));
        Assert.Equal((0.0, 10.0), (Math.Round(arc[^1].X - x, 6), Math.Round(arc[^1].Y - y, 6)));
    }

    /// <summary>
    ///     Validates the box of a qualifier against the numbers of PlantUML's <c>Kal</c>: the font, the fill and the line
    ///     of a class, a stroke of 0.5, and the text 2 from the left and 1 from the top. It is drawn at a hidden link too,
    ///     as PlantUML draws it with the entity. No reference picture has it: PlantUML's own layout leaves it out.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_Qualifier_HasPlantUmlNumbers()
    {
        // Arrange
        var theme = SkinTheme.Default;
        var text = SvekLayout.QualifierText("key", theme, Text, default);
        var (width, height) = SvekLayout.QualifierSize(text);
        var link = new SvekLink("l", Entity("A"), Entity("B")) { TailQualifier = "key" };
        var placed = new PlacedLink(link, [new(0, 20), new(0, 100)]) { TailQualifier = new PlacedLabel(text, new SceneRect(10, 20, width, height)) };

        // Act
        var drawn = SvekRenderer.DrawLink(placed, theme, 1, 2);
        var hidden = SvekRenderer.DrawLink(placed with { Drawn = false }, theme, 1, 2);

        // Assert
        Assert.Equal((text.Width + 4, text.Height + 2), (width, height));
        var box = (ScenePath)drawn.Single(i => i.Role == "link-qualifier");
        Assert.Equal(new SceneRect(11, 22, width, height), Scene.BoundsOf([box with { Stroke = null }]));
        Assert.Equal((theme[SkinElement.Class].Fill, theme[SkinElement.Class].Line, 0.5), (box.Fill, box.Stroke!.Color, box.Stroke.Width));
        var label = (SceneText)drawn.Single(i => i.Role == "link-qualifier-text");
        var plain = (SceneText)text.Draw(13, 23, TextAlign.Left, "link-qualifier-text").Single();
        Assert.Equal((plain.X, plain.Baseline, "key", 14.0, SkinColors.Black), (label.X, label.Baseline, label.Text, label.Runs[0].Font.Size, label.Runs[0].Color));
        Assert.All(drawn, i => Assert.Equal("l", i.Id));
        Assert.Equal(["link-qualifier", "link-qualifier-text"], hidden.Select(i => i.Role));
    }

    /// <summary>
    ///     Validates that a link that is not drawn (hidden, a note pointer, without a route) draws nothing.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_NotDrawn_DrawsNothing()
    {
        // Arrange
        var link = new SvekLink("l", Entity("A"), Entity("B"));

        // Act
        var hidden = SvekRenderer.DrawLink(new PlacedLink(link, [new(0, 0), new(0, 10)]) { Drawn = false }, SkinTheme.Default, 0, 0);
        var unrouted = SvekRenderer.DrawLink(new PlacedLink(link, []), SkinTheme.Default, 0, 0);

        // Assert
        Assert.Empty(hidden);
        Assert.Empty(unrouted);
    }

    /// <summary>
    ///     Validates the labels of a link: the middle label after its direction triangle, and the end labels, in the
    ///     font of the link labels.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_LabelsAndTriangle()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var link = new SvekLink("l", a, b) { Label = "uses", LabelArrow = LinkLabelArrow.Forward, TailLabel = "1", HeadLabel = "*" };
        var placed = LinkOf(Place(new SvekDiagram { Entities = [a, b], Links = [link] }), "l");

        // Act
        var items = SvekRenderer.DrawLink(placed, SkinTheme.Default, 0, 0);

        // Assert
        var label = (SceneText)items.Single(i => i.Role == "link-label");
        Assert.Equal(("uses", 13.0), (label.Text, label.Runs[0].Font.Size));
        Assert.Equal(placed.Label!.Box.X + 1 + 13, label.X, 9);
        var triangle = (ScenePath)items.Single(i => i.Role == "link-label-arrow");
        var bounds = Scene.BoundsOf([triangle])!.Value;
        Assert.True(bounds.Bottom > bounds.Y + 4);
        Assert.True(bounds.Right <= label.X);
        Assert.Equal("1", ((SceneText)items.Single(i => i.Role == "link-tail-label")).Text);
        Assert.Equal("*", ((SceneText)items.Single(i => i.Role == "link-head-label")).Text);
    }

    /// <summary>
    ///     Validates that each further color of a link is one more line, 2 right of and 2 below the one before it, with
    ///     the style of the link and without a decoration, and that the label takes the text color.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_SeveralColors()
    {
        // Arrange
        var (red, green, blue) = (new Rgba32(255, 0, 0, 255), new Rgba32(0, 128, 0, 255), new Rgba32(0, 0, 255, 255));
        var (a, b) = (Entity("A"), Entity("B"));
        var link = new SvekLink("l", a, b) { HeadDecor = LinkDecor.Arrow, Style = LinkStyle.Dashed, Color = red, Colors = [green, blue], TextColor = blue, Label = "uses", LabelArrow = LinkLabelArrow.Forward };
        var placed = LinkOf(Place(new SvekDiagram { Entities = [a, b], Links = [link] }), "l");

        // Act
        var items = SvekRenderer.DrawLink(placed, SkinTheme.Default, 0, 0);

        // Assert: the further lines are above the decorations
        Assert.Equal(["link", "link-head", "link", "link"], items.OfType<ScenePath>().Take(4).Select(i => i.Role));
        var lines = items.OfType<ScenePath>().Where(i => i.Role == "link").ToList();
        Assert.Equal([red, green, blue], lines.Select(l => l.Stroke!.Color));
        Assert.All(lines, l => Assert.Equal([7, 7], l.Stroke!.Dash!));
        var boxes = lines.Select(l => Scene.BoundsOf([l with { Stroke = null }])!.Value).ToList();
        Assert.Equal((boxes[0].X + 2, boxes[0].Y + 2), (boxes[1].X, boxes[1].Y));
        Assert.Equal((boxes[0].X + 4, boxes[0].Y + 4), (boxes[2].X, boxes[2].Y));
        Assert.Equal(blue, ((SceneText)items.Single(i => i.Role == "link-label")).Runs[0].Color);
        Assert.Equal(blue, ((ScenePath)items.Single(i => i.Role == "link-label-arrow")).Fill);
    }

    /// <summary>
    ///     Validates that the size of the page counts the lines of the further colors: the loop of a link is its right
    ///     end.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_SeveralColors_WidenThePage()
    {
        // Arrange
        SvekPlacement Loop(params Rgba32[] further)
        {
            var a = Entity("A");
            return Place(new SvekDiagram { Entities = [a], Links = [new SvekLink("l", a, a) { Color = SkinTheme.Black, Colors = further }] });
        }

        // Act
        var (one, three) = (Loop(), Loop(SkinTheme.White, SkinTheme.LineColor));

        // Assert
        Assert.Equal((one.Width + 4, one.Height), (three.Width, three.Height));
    }

    /// <summary>
    ///     Validates the line width of the skin (<c>arrowThickness</c>): a link has it, except a bold one and one with a
    ///     width of its own.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_DrawLink_ArrowThickness()
    {
        // Arrange
        var theme = SkinTheme.Default with { ArrowThickness = 3 };
        double WidthOf(SvekLink link) => ((ScenePath)SvekRenderer.DrawLink(new PlacedLink(link, [new(0, 0), new(0, 100)]), theme, 0, 0).Single(i => i.Role == "link")).Stroke!.Width;
        var (a, b) = (Entity("A"), Entity("B"));

        // Act / Assert
        Assert.Equal(3, WidthOf(new SvekLink("s", a, b)));
        Assert.Equal(3, WidthOf(new SvekLink("d", a, b) { Style = LinkStyle.Dashed }));
        Assert.Equal(2, WidthOf(new SvekLink("b", a, b) { Style = LinkStyle.Bold }));
        Assert.Equal(5, WidthOf(new SvekLink("t", a, b) { Thickness = 5 }));
    }

    /// <summary>
    ///     Validates a visibility character at the start of a label: PlantUML draws its icon, hollow, left of the text.
    /// </summary>
    /// <param name="label">The label as written.</param>
    /// <param name="shown">The text of the label.</param>
    /// <param name="rgb">The color of the icon.</param>
    /// <param name="inset">The space left of the icon.</param>
    [Theory]
    [InlineData("* one", "one", 0x000000, 2)]
    [InlineData("#foo", "foo", 0xB38D22, 1)]
    [InlineData("# foo", "foo", 0xB38D22, 1)]
    [InlineData("- a - b", "a - b", 0xC82930, 2)]
    public void PlantUmlSvekRenderer_DrawLink_LabelWithIcon(string label, string shown, int rgb, double inset)
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        SvekPlacement Labeled(double iconSize) =>
            Place(new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b) { Label = label }], Theme = SkinTheme.Default with { ClassAttributeIconSize = iconSize } });
        var placed = LinkOf(Labeled(10), "l");

        // Act
        var items = SvekRenderer.DrawLink(placed, SkinTheme.Default, 0, 0);
        var plain = SvekRenderer.DrawLink(LinkOf(Labeled(0), "l"), SkinTheme.Default, 0, 0);

        // Assert
        var text = (SceneText)items.Single(i => i.Role == "link-label");
        Assert.Equal((shown, label), (text.Text, ((SceneText)plain.Single(i => i.Role == "link-label")).Text));
        var icon = (ScenePath)items.Single(i => i.Role == "link-label-icon");
        Assert.Equal((null, new Rgba32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255), 1.0), (icon.Fill, icon.Stroke!.Color, icon.Stroke.Width));
        Assert.Equal(placed.Label!.Box.X + 1 + inset, Scene.BoundsOf([icon with { Stroke = null }])!.Value.X, 9);
        Assert.Equal(placed.Label.Box.X + 1 + 12, text.X, 9);
    }

    /// <summary>
    ///     Validates the folder of a package: the header band of its title, the tab as wide as the title plus 6 with its
    ///     slope of 7, and the bold title 4 from the left.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_ClusterImage_Folder_MatchesPlantUml()
    {
        // Arrange
        var image = SvekRenderer.ClusterImage(ClusterSymbol.Folder, "geo", "geo", [], SkinTheme.Default, Text, default);
        var box = new SceneRect(123.5, 50.609, 110, 108);

        // Act
        var items = image.Draw(box);

        // Assert: PlantUML's geo package of the class probe has its tab line at 74.219 and its title at 127.5
        var title = (SceneText)items.Single(i => i.Role == "cluster-title");
        Assert.Equal((127.5, true), (title.X, title.Runs[0].Font.Bold));
        Assert.Equal(67.143, title.Baseline, 1);
        var tabLine = (ScenePath)items.Where(i => i.Role == "cluster").ElementAt(1);
        Assert.Equal(74.219, tabLine.Segments[0].Y, 1);
        Assert.Equal(123.5 + title.Box.Width + 6 + 7, tabLine.Segments[1].X, 9);
        Assert.Equal((SkinTheme.Black, 1.5), (((ScenePath)items[0]).Stroke!.Color, ((ScenePath)items[0]).Stroke!.Width));
        Assert.Equal((Math.Floor(title.Box.Height) + 11, 16.0), (image.HeaderHeight, image.Padding));
    }

    /// <summary>
    ///     Validates that every container symbol draws its outline inside its box with its title, and the padding and
    ///     extra header of the node and database symbols.
    /// </summary>
    /// <param name="symbol">The symbol (a <see cref="ClusterSymbol"/> name).</param>
    [Theory]
    [InlineData("Rectangle")]
    [InlineData("Frame")]
    [InlineData("Node")]
    [InlineData("Database")]
    [InlineData("Cloud")]
    [InlineData("Card")]
    public void PlantUmlSvekRenderer_ClusterImage_EverySymbol_DrawsInsideItsBox(string symbol)
    {
        // Arrange
        var kind = Enum.Parse<ClusterSymbol>(symbol);
        var image = SvekRenderer.ClusterImage(kind, "C", "Title", ["stereo"], SkinTheme.Default, Text, default);
        var box = new SceneRect(10, 20, 160, 120);

        // Act
        var items = image.Draw(box);

        // Assert
        var outline = Scene.BoundsOf(items.Where(i => i.Role == "cluster"))!.Value;
        var slack = kind == ClusterSymbol.Cloud ? 15 : 1e-6;
        Assert.True(Contains(new SceneRect(box.X - slack, box.Y - slack, box.Width + (2 * slack), box.Height + (2 * slack)), outline));
        Assert.Contains(items, i => i is SceneText { Role: "cluster-title", Text: "Title" });
        Assert.Contains(items, i => i is SceneText { Role: "cluster-stereotype", Text: "\u00ABstereo\u00BB" });
        Assert.Equal(kind == ClusterSymbol.Node ? 20 : 16, image.Padding);
        var titleHeight = items.OfType<SceneText>().Sum(t => t.Box.Height);
        var extra = kind switch { ClusterSymbol.Node => 5, ClusterSymbol.Database => 15, _ => 0 };
        Assert.Equal(Math.Floor(titleHeight + extra) + 11, image.HeaderHeight);
    }

    /// <summary>
    ///     Validates the title of a cluster: its lines are centered below each other, or start at the left with <c>\l</c>,
    ///     and the narrowest box is 8 wider than the widest text on both sides, and 60 more for a node.
    /// </summary>
    /// <param name="symbol">The symbol (a <see cref="ClusterSymbol"/> name).</param>
    [Theory]
    [InlineData("Rectangle")]
    [InlineData("Frame")]
    [InlineData("Folder")]
    [InlineData("Node")]
    [InlineData("Database")]
    [InlineData("Cloud")]
    [InlineData("Card")]
    public void PlantUmlSvekRenderer_ClusterImage_Title_IsCenteredAndSetsTheWidth(string symbol)
    {
        // Arrange
        var kind = Enum.Parse<ClusterSymbol>(symbol);
        var image = SvekRenderer.ClusterImage(kind, "C", "A long first line\nb", ["s"], SkinTheme.Default, Text, default);

        var left = SvekRenderer.ClusterImage(kind, "L", "A long first line\\lb\\l", [], SkinTheme.Default, Text, default);

        // Act
        var lines = image.Draw(new SceneRect(0, 0, 300, 200)).OfType<SceneText>().Where(t => t.Role == "cluster-title").ToList();
        var leftLines = left.Draw(new SceneRect(0, 0, 300, 200)).OfType<SceneText>().Where(t => t.Text.Trim().Length > 0).ToList();

        // Assert
        Assert.Equal(2, lines.Count);
        Assert.Equal(2, leftLines.Count);
        Assert.Equal(leftLines[0].X, leftLines[1].X, 6);
        Assert.Equal(lines[0].Box.X + (lines[0].Box.Width / 2), lines[1].Box.X + (lines[1].Box.Width / 2), 6);
        Assert.Equal(Math.Floor(lines[0].Box.Width) + (kind == ClusterSymbol.Node ? 76 : 16), image.MinWidth);
    }

    /// <summary>
    ///     Validates that a cluster image without an outline draws nothing and reserves no space, and that a cloud is
    ///     the same for the same box.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_ClusterImage_NoneAndCloud()
    {
        // Arrange
        var none = SvekRenderer.ClusterImage(ClusterSymbol.None, "R", "Region", [], SkinTheme.Default, Text, default);

        // Act
        var first = SvekRenderer.CloudOutline(0, 0, 150, 120);
        var second = SvekRenderer.CloudOutline(0, 0, 150, 120);
        var small = SvekRenderer.CloudOutline(5, 5, 60, 40);

        // Assert
        Assert.Empty(none.Draw(new SceneRect(0, 0, 50, 50)));
        Assert.Equal((0.0, 0.0, 0.0), (none.HeaderHeight, none.Padding, none.MinWidth));
        Assert.Equal(first, second);
        Assert.True(first.Count > 20);
        Assert.Equal(SceneSegmentKind.Close, small[^1].Kind);
    }

    /// <summary>
    ///     Validates that the stereotypes of a cluster are italic of size 14, as in PlantUML's class and description
    ///     diagrams, and that they make the header higher.
    /// </summary>
    [Fact]
    public void PlantUmlSvekRenderer_ClusterImage_Stereotypes_AreItalicOfSize14()
    {
        // Arrange
        var without = SvekRenderer.ClusterImage(ClusterSymbol.Rectangle, "R", "Title", [], SkinTheme.Default, Text, default);
        var image = SvekRenderer.ClusterImage(ClusterSymbol.Rectangle, "R", "Title", ["s"], SkinTheme.Default, Text, default);

        // Act
        var stereotype = image.Draw(new SceneRect(0, 0, 100, 100)).OfType<SceneText>().Single(t => t.Role == "cluster-stereotype");

        // Assert
        Assert.Equal((14.0, true), (stereotype.Runs[0].Font.Size, stereotype.Runs[0].Font.Italic));
        Assert.True(image.HeaderHeight > without.HeaderHeight + 14);
    }

    /// <summary>
    ///     Validates the notes: the folded corner, the text 6 from the left and 5 from the top, and the pointer from each
    ///     side touching its tip.
    /// </summary>
    /// <param name="side">The side of the pointer (a <see cref="NotePosition"/> name), or empty for none.</param>
    [Theory]
    [InlineData("")]
    [InlineData("Left")]
    [InlineData("Right")]
    [InlineData("Top")]
    [InlineData("Bottom")]
    public void PlantUmlSvekRenderer_DrawNote_PointerFromEachSide(string side)
    {
        // Arrange
        var box = new SceneRect(100, 100, 60, 30);
        NotePosition? position = side.Length == 0 ? null : Enum.Parse<NotePosition>(side);
        var (pointerBase, tip) = position switch
        {
            NotePosition.Left => (new SvekPoint(100, 115), new SvekPoint(80, 115)),
            NotePosition.Right => (new SvekPoint(160, 115), new SvekPoint(180, 115)),
            NotePosition.Top => (new SvekPoint(130, 100), new SvekPoint(130, 80)),
            NotePosition.Bottom => (new SvekPoint(130, 130), new SvekPoint(130, 150)),
            _ => (default, default),
        };
        var text = Text.Layout("note", new SceneFont("SansSerif", 13, false, false), SkinColors.Black);
        var placed = new PlacedNote(new SvekNote("N", "note"), text, box) { PointerSide = position, PointerBase = pointerBase, PointerTip = tip };

        // Act
        var items = SvekRenderer.DrawNote(placed, SkinTheme.Default, 0, 0);

        // Assert
        var outline = (ScenePath)items[0];
        Assert.Equal(SkinColors.Note, outline.Fill);
        Assert.Equal(position is null ? 5 : 8, outline.Segments.Count(s => s.Kind != SceneSegmentKind.Close));
        if (position is not null)
        {
            Assert.Contains(outline.Segments, s => Math.Abs(s.X - tip.X) < 1e-9 && Math.Abs(s.Y - tip.Y) < 1e-9);
        }

        var fold = Scene.BoundsOf([items[1]])!.Value;
        Assert.Equal(new SceneRect(150, 100, 10, 10), fold);
        Assert.Equal((0.5, position is null ? 1 : 0.5), (outline.Stroke!.Width, ((ScenePath)items[1]).Stroke!.Width));
        var noteText = (SceneText)items.Single(i => i.Role == "note-text");
        Assert.Equal(106, noteText.X);
    }

    /// <summary>
    ///     Validates the lines in the text of a note with a dashed outline: a floating note draws its trees solid and one
    ///     pixel wide, a note on a link and a note with a pointer draw them as the outline, and in all a rule
    ///     <c>____</c> is as wide as the outline.
    /// </summary>
    /// <param name="kind">The kind of the note.</param>
    /// <param name="width">The width of the lines of the tree.</param>
    /// <param name="dash">The dashes of the lines of the tree.</param>
    [Theory]
    [InlineData("floating", 1, "")]
    [InlineData("pointer", 0.5, "7 7")]
    [InlineData("link", 0.5, "7 7")]
    public void PlantUmlSvekRenderer_DrawNote_LinesOfTheText(string kind, double width, string dash)
    {
        // Arrange
        var theme = SkinTheme.Default.With(SkinElement.Note, s => s with { Dash = [7, 7] });
        var note = new SvekNote("N", "a\n|_ b\n____\nc") { Link = kind == "link" ? new SvekLink("l", Entity("A"), Entity("B")) : null };
        var text = Text.Layout(note.Text, new SceneFont("SansSerif", 13, false, false), SkinColors.Black, 0, default, TextMode.Body);
        var placed = new PlacedNote(note, text, new SceneRect(100, 100, 60, 90));
        if (kind == "pointer")
        {
            placed = placed with { PointerSide = NotePosition.Left, PointerBase = new(100, 115), PointerTip = new(80, 115) };
        }

        // Act
        var lines = SvekRenderer.DrawNote(placed, theme, 0, 0).OfType<ScenePath>().Where(p => p.Role == "note-text").ToList();

        // Assert: only the rule starts left of the text
        var tree = lines.Where(l => l.Segments[0].X >= 106).ToList();
        Assert.NotEmpty(tree);
        Assert.All(tree, l => Assert.Equal((width, dash), (l.Stroke!.Width, string.Join(' ', l.Stroke.Dash ?? []))));
        Assert.Equal(0.5, Assert.Single(lines.Except(tree)).Stroke!.Width);
    }
}

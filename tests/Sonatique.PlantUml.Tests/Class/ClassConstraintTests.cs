using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Tests of the constraints between two links (<c>constraint on links : xor</c>). PlantUML's built-in layout does not
///     draw them, so there is no reference picture: the scene is checked against the numbers of <c>LinkConstraint.drawMe</c>.
/// </summary>
public class ClassConstraintTests
{
    /// <summary>
    ///     Validates the drawing: a black line of width 1 with dashes of 3 and gaps of 3 (<c>UStroke(3, 3, 1)</c>), from one
    ///     link to the other, and the text in the font of the arrows, centered on the middle of the line.
    /// </summary>
    [Fact]
    public void PlantUmlClass_Constraint_HasTheNumbersOfThePlantUmlSource()
    {
        // Act
        var scene = Draw("skinparam ArrowFontColor blue\nskinparam ArrowFontSize 20\nA --> B\nA --> C\nconstraint on links : xor");

        // Assert
        var line = Assert.IsType<ScenePath>(Assert.Single(scene.Items, i => i.Role == "link-constraint"));
        Assert.Equal((SkinTheme.Black, 1.0), (line.Stroke!.Color, line.Stroke.Width));
        Assert.Equal([3.0, 3.0], line.Stroke.Dash!);
        var text = Assert.IsType<SceneText>(Assert.Single(scene.Items, i => i.Role == "link-constraint-text"));
        Assert.Equal("xor", TextOf(text));
        Assert.Equal((new Rgba32(0, 0, 255, 255), 20.0), (text.Runs[0].Color, text.Runs[0].Font.Size));

        var (from, to) = (line.Segments[0], line.Segments[^1]);
        Assert.Equal((from.X + to.X) / 2, text.Box.X + (text.Box.Width / 2), 1.0);
        Assert.InRange((from.Y + to.Y) / 2, text.Box.Y, text.Box.Bottom);

        // (the ends are on the links)
        var links = scene.Items.Where(i => i.Role == "link").Select(l => Scene.BoundsOf([l])!.Value).ToList();
        Assert.InRange(from.X, links[0].X - 0.5, links[0].Right + 0.5);
        Assert.InRange(from.Y, links[0].Y, links[0].Bottom);
        Assert.InRange(to.X, links[1].X - 0.5, links[1].Right + 0.5);
        Assert.InRange(to.Y, links[1].Y, links[1].Bottom);
    }

    /// <summary>
    ///     Validates which links a constraint joins: the two last ones, without those to notes and the invisible one between
    ///     two points; a link that an association class splits later keeps it on its first half.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="first">The index of the first link.</param>
    /// <param name="second">The index of the second link.</param>
    [Theory]
    [InlineData("A --> D\nA --> B\nA --> C\nconstraint on links : xor", 1, 2)]
    [InlineData("A --> B\nA --> C\nnote \"n\" as N\nN .. A\nconstraint on links : xor", 0, 1)]
    [InlineData("A --> B\nA --> C\nconstraint on links : xor\nA --> D", 0, 1)]
    [InlineData("A --> B\n(A, B) .. C\nconstraint on links : xor", 1, 2)]
    [InlineData("A --> C\nA --> B\nconstraint on links : xor\n(A, B) .. D", 0, 1)]
    [InlineData("A -() x\nA -() y\nconstraint on links : xor", 0, 1)]
    public void PlantUmlClass_Constraint_JoinsTheTwoLastLinks(string body, int first, int second)
    {
        // Act
        var model = Parse("class A\nclass B\nclass C\nclass D\n" + body);

        // Assert
        var constraint = Assert.Single(model.Constraints);
        Assert.Same(model.Links[first], constraint.First);
        Assert.Same(model.Links[second], constraint.Second);
        Assert.Single(PlantUmlDocument.Parse($"@startuml\nclass A\nclass B\nclass C\nclass D\n{body}\n@enduml").LayoutScene().Items, i => i.Role == "link-constraint");
    }

    /// <summary>
    ///     Validates the forms of the statement, with a text of several lines, of guillemets, and an empty one.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="texts">The lines of text, joined with a slash.</param>
    [Theory]
    [InlineData("constraint on links : {xor}", "{xor}")]
    [InlineData("constrainton links:a:b", "a:b")]
    [InlineData("CONSTRAINT ON  LINKS : a\\nb", "a/b")]
    [InlineData("constraint on links : <<x>>", "«x»")]
    [InlineData("constraint on links :", "")]
    public void PlantUmlClass_Constraint_IsRead(string statement, string texts)
    {
        // Act
        var scene = Draw("A --> B\nA --> C\n" + statement);

        // Assert
        Assert.Single(scene.Items, i => i.Role == "link-constraint");
        Assert.Equal(texts, string.Join('/', scene.Items.OfType<SceneText>().Where(i => i.Role == "link-constraint-text").Select(TextOf)));
    }

    /// <summary>
    ///     Validates that a constraint is drawn in an object diagram, and that it goes with a link that is hidden or removed.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="count">The number of constraints drawn.</param>
    [Theory]
    [InlineData("object A\nobject B\nA --> B\nB --> A\nconstraint on links : xor", 1)]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links : xor\nhide B", 0)]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links : xor\nremove B", 0)]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links : xor\nhide B\nshow B", 1)]
    public void PlantUmlClass_Constraint_GoesWithItsLinks(string body, int count)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml").LayoutScene();

        // Assert
        Assert.Equal(count, scene.Items.Count(i => i.Role == "link-constraint"));
    }

    /// <summary>
    ///     Validates that the text does not lie on the labels of the links, and that a long one stays in the drawing.
    /// </summary>
    [Fact]
    public void PlantUmlClass_Constraint_AvoidsTheLabelsAndStaysInside()
    {
        // Act
        var scene = Draw("A --> B : one\nA --> C : two\nconstraint on links : a constraint with a text that is longer than the drawing is wide");

        // Assert
        var text = Assert.IsType<SceneText>(Assert.Single(scene.Items, i => i.Role == "link-constraint-text")).Box;
        Assert.InRange(text.X, 0, scene.ViewBox.Width);
        Assert.InRange(text.Right, 0, scene.ViewBox.Width);
        var label = scene.Items.OfType<SceneText>().First(i => i.Role == "link-label").Box;
        Assert.True(text.Bottom <= label.Y + 1 || label.Bottom <= text.Y + 1, $"{text} {label}");
    }

    /// <summary>
    ///     Validates that a constraint that PlantUML does not draw, or of which it loses a part, is refused at its place.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("class A\nA --> B\n constraint on links : xor", 4, 2, "a constraint needs two links before it")]
    [InlineData("class A\nA --> B\nnote \"n\" as N\nN .. A\nconstraint on links : xor", 6, 1, "a constraint needs two links before it")]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links #red : xor", 5, 21, "the color of a constraint is not drawn")]
    [InlineData("class A\nA -[hidden]-> B\nA --> C\nconstraint on links : xor", 5, 1, "a constraint on a hidden link is not drawn")]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links : xor\nconstraint on links : or", 6, 1, "a second constraint on the same link is not drawn")]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links : xor\nA --> D\nconstraint on links : or", 7, 1, "a second constraint on the same link is not drawn")]
    [InlineData("class A\nA --> B\nA --> C\nconstraint on links xor", 5, 1, "'constraint on links xor' is not a class diagram statement")]
    public void PlantUmlClass_Constraint_NotDrawn_IsRefusedAtItsPlace(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that a constraint is looked for in a long line of blanks in time that does not explode.
    /// </summary>
    [Fact]
    public void PlantUmlClass_ConstraintWithManyBlanks_IsReadInTime()
    {
        // Arrange
        var blanks = new string(' ', 40_000);
        var watch = System.Diagnostics.Stopwatch.StartNew();

        // Act / Assert (a slow regular expression allocates nothing, so only the clock shows one; what takes 2 minutes is
        // more than a busy machine)
        Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\nclass A\nconstraint on links{blanks}x\n@enduml"));
        Assert.True(watch.Elapsed < TimeSpan.FromMinutes(2), $"{watch.Elapsed}");
    }

    /// <summary>
    ///     Draws a class diagram with the classes A to D.
    /// </summary>
    /// <param name="body">The statements after the classes.</param>
    /// <returns>The scene.</returns>
    private static Scene Draw(string body) =>
        PlantUmlDocument.Parse($"@startuml\nclass A\nclass B\nclass C\nclass D\n{body}\n@enduml").LayoutScene();
}

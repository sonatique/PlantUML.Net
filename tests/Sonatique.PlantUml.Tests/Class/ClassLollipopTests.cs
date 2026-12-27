using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Tests of the small circles on a line at an element (<c>A -() foo</c>): which statements make one, what it keeps, the
///     side of its line and of its name, and the place of every refusal.
/// </summary>
public class ClassLollipopTests
{
    /// <summary>
    ///     Validates the forms of the statement: the circle at either end, whole or half, a name in quotes that keeps them,
    ///     and the keywords, which say nothing.
    /// </summary>
    /// <param name="statement">The statement after <c>class A</c>.</param>
    /// <param name="name">The text of the circle.</param>
    /// <param name="half">Whether it is a half circle.</param>
    /// <param name="first">Whether it is the first end.</param>
    /// <param name="length">The length of the line.</param>
    [Theory]
    [InlineData("A -() foo", "foo", false, false, 1)]
    [InlineData("foo ()- A", "foo", false, true, 1)]
    [InlineData("foo()-- A", "foo", false, true, 2)]
    [InlineData("A --(( foo", "foo", true, false, 2)]
    [InlineData("foo ))-- A", "foo", true, true, 2)]
    [InlineData("A -.=() foo", "foo", false, false, 3)]
    [InlineData("A --() \"a long name\"", "\"a long name\"", false, false, 2)]
    [InlineData("A --() a.b", "a.b", false, false, 2)]
    [InlineData("A --() $x", "$x", false, false, 2)]
    [InlineData("class A -() interface foo", "foo", false, false, 1)]
    [InlineData("A -()interface foo", "foo", false, false, 1)]
    [InlineData("\"A\" --() foo", "foo", false, false, 2)]
    public void PlantUmlClass_Lollipop_IsRead(string statement, string name, bool half, bool first, int length)
    {
        // Act
        var model = Parse("class A\n" + statement);

        // Assert
        var circle = model.Entities[1];
        var link = Assert.Single(model.Links);
        Assert.Equal((name, half ? ClassKind.HalfLollipop : ClassKind.Lollipop), (circle.Display, circle.Kind));
        Assert.Equal((first ? circle : model.Entities[0], first ? model.Entities[0] : circle), (link.From, link.To));
        Assert.Equal((length, LinkStyle.Solid, LinkDecor.None, LinkDecor.None), (link.Length, link.Style, link.TailDecor, link.HeadDecor));
    }

    /// <summary>
    ///     Validates that the labels of the line are kept, at the arrow or after the colon, and that a direction mark is a
    ///     text, as in PlantUML.
    /// </summary>
    /// <param name="statement">The statement after <c>class A</c>.</param>
    /// <param name="tail">The label at the first end.</param>
    /// <param name="head">The label at the second end.</param>
    /// <param name="label">The label of the line.</param>
    [Theory]
    [InlineData("A \"1\" -() \"2\" foo : lab", "1", "2", "lab")]
    [InlineData("foo \"1\" ()- \"2\" A", "1", "2", null)]
    [InlineData("A -() foo : \"1\" lab \"2\"", "1", "2", "lab")]
    [InlineData("A \"1\" -() foo : lab \"2\"", "1", null, "lab \"2\"")]
    [InlineData("A -() foo : lab >", null, null, "lab >")]
    [InlineData("A -() foo : >", null, null, ">")]
    [InlineData("A -() foo : a <<x>>", null, null, "a «x»")]
    [InlineData("A -() \"foo\" : \"lab\"", null, null, "lab")]
    public void PlantUmlClass_Lollipop_KeepsItsLabels(string statement, string? tail, string? head, string? label)
    {
        // Act
        var link = Assert.Single(Parse("class A\n" + statement).Links);

        // Assert
        Assert.Equal((tail, head, label, LinkLabelArrow.None), (link.TailLabel, link.HeadLabel, link.Label, link.LabelArrow));
    }

    /// <summary>
    ///     Validates PlantUML's rule for many circles: two stand beside the element, and the next ones are a rank away.
    /// </summary>
    [Fact]
    public void PlantUmlClass_ManyLollipops_LeaveTheRow() =>
        Assert.Equal([1, 1, 2, 2, 1], Parse("class A\nclass B\nA -() a\nb ()- A\nA -() c\nd ()- A\nB -() e").Links.Select(l => l.Length));

    /// <summary>
    ///     Validates that each statement makes a new circle, that no other statement finds it by its name, and that it is in
    ///     the group of the statement, or of the element when the name of the element has several parts.
    /// </summary>
    [Fact]
    public void PlantUmlClass_Lollipop_IsNewEachTime()
    {
        // Act
        var model = Parse("package p {\nclass A\n}\nA -() foo\np.A -() foo\ninterface foo\nfoo --> A");

        // Assert
        Assert.Equal(["p", "p"], model.Entities.Where(e => e.Package is not null).Select(e => e.Package!.Id));
        Assert.Equal([ClassKind.Class, ClassKind.Lollipop, ClassKind.Lollipop, ClassKind.Interface], model.Entities.Select(e => e.Kind));
        Assert.Equal("foo", model.Links[2].From.Id);
        Assert.Equal(4, model.Entities.Select(e => e.Id).Distinct().Count());
    }

    /// <summary>
    ///     Validates that the line is at the side of the circle that is nearest to the element, and that the name is at the
    ///     other side of the circle or below it, not on the line; and that the half circle is open away from the line.
    /// </summary>
    /// <param name="direction">The direction statement, or empty.</param>
    /// <param name="statement">The statement after <c>class A</c>.</param>
    /// <param name="dx">The direction from the element to the circle along x.</param>
    /// <param name="dy">The direction from the element to the circle along y.</param>
    [Theory]
    [InlineData("", "A -() name", 1, 0)]
    [InlineData("", "name ()- A", -1, 0)]
    [InlineData("", "A --() name", 0, 1)]
    [InlineData("", "name ()-- A", 0, -1)]
    [InlineData("left to right direction\n", "A -() name", 0, 1)]
    [InlineData("left to right direction\n", "name ()- A", 0, -1)]
    [InlineData("left to right direction\n", "A --() name", 1, 0)]
    [InlineData("left to right direction\n", "name ()-- A", -1, 0)]
    public void PlantUmlClass_Lollipop_NameIsNotOnTheLine(string direction, string statement, int dx, int dy)
    {
        // Act
        var whole = PlantUmlDocument.Parse($"@startuml\n{direction}class A\n{statement}\n@enduml").LayoutScene();
        var half = PlantUmlDocument.Parse($"@startuml\n{direction}class A\n{statement.Replace("()-", "))-", StringComparison.Ordinal).Replace("-()", "-((", StringComparison.Ordinal)}\n@enduml").LayoutScene();

        // Assert
        static SceneRect Bounds(Scene scene, string role) => Scene.BoundsOf([scene.Items.Single(i => i.Role == role)])!.Value;
        var (box, circle, line) = (Bounds(whole, "class"), Bounds(whole, "class-lollipop"), Bounds(whole, "link"));
        var name = whole.Items.OfType<SceneText>().Single(t => t.Role == "class-name" && t.Text == "name").Box;
        Assert.Equal((10, 10), (Math.Round(circle.Width, 3), Math.Round(circle.Height, 3)));
        Assert.Equal(dx, Math.Sign(circle.X + 5 < box.X ? -1 : circle.X + 5 > box.Right ? 1 : 0));
        Assert.Equal(dy, Math.Sign(circle.Y + 5 < box.Y ? -1 : circle.Y + 5 > box.Bottom ? 1 : 0));
        Assert.Equal(circle.X + 5, name.X + (name.Width / 2), 0.01);
        Assert.False(line.X < name.Right && line.Right > name.X && line.Y < name.Bottom && line.Bottom > name.Y, "the line runs through the name");
        Assert.True(dy < 0 ? name.Bottom <= circle.Y : name.Y >= circle.Bottom);

        // The half that the line touches is there
        var arc = Bounds(half, "class-lollipop");
        var end = Bounds(half, "link");
        Assert.Equal(dx != 0 ? (5, 10) : (10, 5), (Math.Round(arc.Width, 3), Math.Round(arc.Height, 3)));
        Assert.Equal(dx > 0 ? arc.X : dx < 0 ? arc.Right : arc.X + 5, dx > 0 ? end.Right : end.X, 0.5);
        Assert.Equal(dy > 0 ? arc.Y : dy < 0 ? arc.Bottom : arc.Y + 5, dy > 0 ? end.Bottom : end.Y, 0.5);
    }

    /// <summary>
    ///     Validates PlantUML's <c>hide</c> and <c>remove</c>: they take the line with the element and leave the circle, whose
    ///     own name they do not find; it has the name of the element with <c>lol</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="circles">The number of circles drawn.</param>
    /// <param name="links">The number of lines drawn.</param>
    [Theory]
    [InlineData("hide A", 1, 0)]
    [InlineData("remove A", 1, 0)]
    [InlineData("remove foo", 1, 1)]
    [InlineData("hide A*", 0, 0)]
    [InlineData("remove @unlinked", 1, 1)]
    public void PlantUmlClass_LollipopOfHiddenElement_Stays(string statement, int circles, int links)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\nclass A\nA -() foo\n{statement}\n@enduml").LayoutScene();

        // Assert
        Assert.Equal((circles, links), (scene.Items.Count(i => i.Role == "class-lollipop"), scene.Items.Count(i => i.Role == "link")));
    }

    /// <summary>
    ///     Validates that a note without a target is at the circle before it, and that one on the link is at its line.
    /// </summary>
    [Fact]
    public void PlantUmlClass_NotesAfterLollipop_FindIt()
    {
        // Act
        var model = Parse("class A\nA -() foo\nnote on link : one\nnote right : two");

        // Assert
        Assert.Same(model.Links[0], model.Notes[0].OnLink);
        Assert.Same(model.Entities[1], model.Notes[1].Target);
    }

    /// <summary>
    ///     Validates that a statement that PlantUML does not draw, or of which it loses a part, is refused at its place.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("class A\n B -() foo", 3, 2, "there is no element 'B'")]
    [InlineData("class A {\nx\n}\nA::x --() foo", 5, 1, "there is no element 'A::x'")]
    [InlineData("class A\nA -() foo <<S>>", 3, 11, "a stereotype is not drawn at a line with a circle")]
    [InlineData("class A\nA <<S>> -() foo", 3, 3, "a stereotype is not drawn at a line with a circle")]
    [InlineData("class A\nA -() foo #red", 3, 1, "the circle '() foo' at the end of a link is not drawn")]
    [InlineData("class A\nA -[#red]-() foo", 3, 1, "the circle '() foo' at the end of a link is not drawn")]
    [InlineData("class A\nA -((foo", 3, 1, "'A -((foo' is not a class diagram statement")]
    [InlineData("class A\nA -() foo\nnote right of foo : x", 4, 1, "the note is on 'foo', but nothing has this name")]
    [InlineData("object A\nobject A -() foo", 3, 1, "'A' is already an element")]
    public void PlantUmlClass_Lollipop_NotDrawn_IsRefusedAtItsPlace(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{body}\n@enduml"));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that the texts that are no circle on a line keep their meaning: a link to a class whose name starts with
    ///     a parenthesis, a link with a half circle at its end, a member, and a link between interfaces of a component
    ///     diagram, where no class has the name.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    [Theory]
    [InlineData("class A\nA -()foo")]
    [InlineData("class A\nA --( foo")]
    [InlineData("class A\nfoo )-- A")]
    [InlineData("class A\nA --(0 foo")]
    [InlineData("class A\nA : x -() y")]
    [InlineData("A -() foo")]
    [InlineData("component A\nA -() foo")]
    [InlineData("[A] --( foo\nA -() bar")]
    public void PlantUmlClass_OtherStatements_AreNoLollipops(string body)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml").LayoutScene();

        // Assert
        Assert.NotEmpty(scene.Items);
        Assert.DoesNotContain(scene.Items, i => i.Role == "class-lollipop");
    }

    /// <summary>
    ///     Validates that a circle is looked for in a long line in time that does not explode.
    /// </summary>
    [Fact]
    public void PlantUmlClass_LongLineWithParentheses_IsReadInTime()
    {
        // Arrange
        var name = string.Join('-', Enumerable.Repeat("a", 20_000));
        var watch = System.Diagnostics.Stopwatch.StartNew();

        // Act / Assert (a slow regular expression allocates nothing, so only the clock shows one; what takes 2 minutes is
        // more than a busy machine)
        Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\nclass A\n{name} ()\n@enduml"));
        Assert.True(watch.Elapsed < TimeSpan.FromMinutes(2), $"{watch.Elapsed}");
    }
}

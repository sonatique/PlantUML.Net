using System.Globalization;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Class.ClassTestHelpers;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Class;

/// <summary>
///     Tests of the association classes (<c>(A, B) .. C</c>): the two halves of the link, the point between them, the line
///     to the class, and the place of every refusal.
/// </summary>
public class ClassAssociationTests
{
    /// <summary>The two elements of most diagrams here.</summary>
    private const string TwoClasses = "class A\nclass B\n";

    /// <summary>
    ///     Validates which links a statement leaves, with their lengths: the last link between the two elements, in any
    ///     direction, or a new one, is in two parts with the point <c>*</c> between them. A dotted line that is only there
    ///     for the places is <c>~</c>.
    /// </summary>
    /// <param name="body">The statements after the two classes.</param>
    /// <param name="links">The links.</param>
    [Theory]
    [InlineData("(A, B) .. C", "A 2 *1|*1 2 B|*1 1 C")]
    [InlineData("A - B\n(A, B) .. C", "A 1 *1|*1 1 B|*1 2 C")]
    [InlineData("A --- B\n(A, B) .. C", "A 3 *1|*1 3 B|*1 1 C")]
    [InlineData("B -- A\n(A, B) .. C", "B 2 *1|*1 2 A|*1 1 C")]
    [InlineData("A -- B\nC .. (A, B)", "A 2 *1|*1 2 B|C 1 *1")]
    [InlineData("A -- B : one\nB -- A : two\n(A, B) .. C", "A 2 B one|B 2 *1 two|*1 2 A|*1 1 C")]
    [InlineData("(A, B) .. C\nA -- B", "A 2 *1|*1 2 B|*1 1 C|A 2 B")]
    [InlineData("A -- A\n(A, A) .. C", "A 2 *1|*1 2 A|*1 2 C")]
    [InlineData("A -- B\n(A, B) ----- C", "A 2 *1|*1 2 B|*1 1 C")]
    [InlineData("A -- B\n(A, B) .. C\n(B, A) .. D", "A 2 *1|*1 2 B|C 1 *1|B 2 *2|*2 2 A|*1 1 *2 ~|*2 1 D")]
    [InlineData("A - B\n(A, B) .. C\n(A, B) .. D", "A 2 *1|*1 2 B|C 1 *1|A 2 *2|*2 2 B|*1 1 *2 ~|*2 1 D")]
    [InlineData("A -- B\nC .. (A, B)\nD .. (A, B)", "A 2 *1|*1 2 B|C 1 *1|A 2 *2|*2 2 B|*1 1 *2 ~|*2 1 D")]
    [InlineData("class C\nA -- B\n(A, B) -- (B, C) : t", "A 2 *1|*1 2 B|B 2 *2|*2 2 C|*1 1 *2 t")]
    [InlineData("(\"A\" , B) .. C", "A 2 *1|*1 2 B|*1 1 C")]
    public void PlantUmlClass_Association_SplitsTheLastLink(string body, string links)
    {
        // Act
        var model = Parse(TwoClasses + body);

        // Assert: the class stands before the point when the line goes to the left
        string Name(ClassNode node) => node is ClassPoint point ? "*" + (model.Points.ToList().IndexOf(point) + 1).ToString(CultureInfo.InvariantCulture) : node.Id;
        var actual = model.Links.Select(l =>
        {
            var (from, to) = l.Direction == LinkDirection.Left ? (l.To, l.From) : (l.From, l.To);
            return $"{Name(from)} {l.Length} {Name(to)}{(l.Style == LinkStyle.Hidden ? " ~" : string.Empty)}{(l.Label is null ? string.Empty : " " + l.Label)}";
        });
        Assert.Equal(links.Split('|').Order(StringComparer.Ordinal), actual.Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Validates that nothing at a link is lost when it becomes two lines: each end keeps its own shape and texts, the
    ///     label and the note are at the first line, and both have the line style and the colors.
    /// </summary>
    [Fact]
    public void PlantUmlClass_Association_KeepsWhatTheLinkHas()
    {
        // Act
        var model = Parse("class A {\nx\n}\nclass B {\ny\n}\nA::x [q1] \"1\"/+r1 *-[#red,dashed,thickness=3]0-> \"2\"/-r2 [q2] B::y #text:blue : lab >\nnote on link : n\n(A, B) \"3\" o.[#green].> \"4\" C : of");

        // Assert
        Assert.Equal(3, model.Links.Count);
        var (first, second, link) = (model.Links[0], model.Links[1], model.Links[2]);
        Assert.Equal((LinkDecor.Composition, "1", "+r1", "q1", "x"), (first.TailDecor, first.TailLabel, first.TailRole, first.TailQualifier, first.FromMember));
        Assert.Equal((LinkDecor.None, null, null, null, null), (first.HeadDecor, first.HeadLabel, first.HeadRole, first.HeadQualifier, first.ToMember));
        Assert.Equal((LinkDecor.None, null, null, null, null), (second.TailDecor, second.TailLabel, second.TailRole, second.TailQualifier, second.FromMember));
        Assert.Equal((LinkDecor.Arrow, "2", "-r2", "q2", "y"), (second.HeadDecor, second.HeadLabel, second.HeadRole, second.HeadQualifier, second.ToMember));
        Assert.Equal(("lab", null), (first.Label, second.Label));
        Assert.NotEqual(LinkLabelArrow.None, first.LabelArrow);
        Assert.Same(first, Assert.Single(model.Notes).OnLink);
        Assert.All([first, second], half => Assert.Equal(
            (LinkStyle.Dashed, 3.0, first.Color, first.TextColor, first.Middle),
            (half.Style, half.Thickness, half.Color, half.TextColor, half.Middle)));
        Assert.NotNull(first.Color);
        Assert.NotNull(first.TextColor);
        Assert.Equal((LinkDecor.Aggregation, LinkDecor.Arrow, LinkStyle.Dashed, "3", "4", "of"), (link.TailDecor, link.HeadDecor, link.Style, link.TailLabel, link.HeadLabel, link.Label));
    }

    /// <summary>
    ///     Validates that a hidden link is drawn when a class hangs on it, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlClass_AssociationOnHiddenLink_DrawsIt() =>
        Assert.All(Parse(TwoClasses + "A -[hidden]- B\n(A, B) .. C").Links.Take(2), l => Assert.Equal(LinkStyle.Solid, l.Style));

    /// <summary>
    ///     Validates that the metadata counts a link with a point as one link, and does not count the point.
    /// </summary>
    /// <param name="body">The statements after the two classes.</param>
    /// <param name="nodes">The number of elements.</param>
    /// <param name="edges">The number of links.</param>
    [Theory]
    [InlineData("A -- B\n(A, B) .. C", 3, 2)]
    [InlineData("A -- B\n(A, B) .. C\n(A, B) .. D", 4, 4)]
    [InlineData("class C\n(A, B) .. (B, C)", 3, 3)]
    public void PlantUmlClass_Association_CountsAsOneLink(string body, int nodes, int edges)
    {
        // Act
        var model = Parse(TwoClasses + body);

        // Assert
        Assert.Equal((nodes, edges), (model.NodeCount, model.EdgeCount));
    }

    /// <summary>
    ///     Validates that an association class that PlantUML does not draw is refused at its statement.
    /// </summary>
    /// <param name="body">The statements after the two classes.</param>
    /// <param name="line">The line of the refusal.</param>
    /// <param name="column">The column of the refusal.</param>
    /// <param name="reason">The reason.</param>
    [Theory]
    [InlineData("(A, X) .. C\nclass C", 4, 1, "there is no element 'X'")]
    [InlineData("  C .. (X, B)\nclass C", 4, 3, "there is no element 'X'")]
    [InlineData("(A::x, B) .. C\nclass C", 4, 1, "there is no element 'A::x'")]
    [InlineData("(A, B) .. C\n(A, B) .. D\n(B, A) .. E", 6, 1, "the link has two association classes already")]
    [InlineData("(A, B) .. C\n(A, B) .. (B, C)", 5, 1, "a link with an association class cannot be joined to another link")]
    [InlineData("(A, B) .. () C", 4, 1, "the circle '() C' at the end of a link is not drawn")]
    [InlineData("(A, B) .. (Pay)", 4, 1, "'(Pay)' is a use case, not an element of a class diagram")]
    public void PlantUmlClass_Association_NotDrawn_IsRefusedAtItsPlace(string body, int line, int column, string reason)
    {
        // Act
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg($"@startuml\n{TwoClasses}{body}\n@enduml"));

        // Assert
        Assert.Equal((line, column, reason), (ex.Line, ex.Column, ex.Message));
    }

    /// <summary>
    ///     Validates that the point is in the middle between the two elements, on a straight line, and that the class is
    ///     beside it when they stand above each other, and below it when they stand side by side.
    /// </summary>
    /// <param name="direction">The direction statement, or empty.</param>
    /// <param name="link">The link between the two elements.</param>
    /// <param name="beside">True when the class stands beside the point.</param>
    [Theory]
    [InlineData("", "A -- B", true)]
    [InlineData("", "A - B", false)]
    [InlineData("left to right direction\n", "A -- B", false)]
    [InlineData("left to right direction\n", "A - B", true)]
    public void PlantUmlClass_Association_PointIsInTheMiddle(string direction, string link, bool beside)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{direction}{TwoClasses}{link}\n(A, B) .. C\n@enduml").LayoutScene();

        // Assert
        (double X, double Y) Middle(string role, string? id)
        {
            var bounds = Scene.BoundsOf([scene.Items.First(i => i.Role == role && (id is null || i.Id == id))])!.Value;
            return (bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));
        }

        var (a, b, c, point) = (Middle("class", "A"), Middle("class", "B"), Middle("class", "C"), Middle("link-point", null));
        Assert.Equal((a.X + b.X) / 2, point.X, 0.6);
        Assert.Equal((a.Y + b.Y) / 2, point.Y, 0.6);
        Assert.Equal(beside, Math.Abs(c.X - point.X) > 20 && Math.Abs(c.Y - point.Y) < 1);
        Assert.Equal(!beside, Math.Abs(c.Y - point.Y) > 20 && Math.Abs(c.X - point.X) < 1);
    }

    /// <summary>
    ///     Validates that every line of an association ends on the outline of its element, comes from outside, and crosses
    ///     no element, also the second one between an element and its point, when the element is wide, high or low.
    /// </summary>
    /// <param name="element">The element, which has the name <c>A</c>.</param>
    /// <param name="links">The links.</param>
    [Theory]
    [InlineData("class \"A person with a very long name\" as A {\na\nb\nc\n}", "A - A\n(A, A) .. C")]
    [InlineData("class \"A person with a very long name\" as A {\na\nb\nc\n}", "A \"1\" -> \"n\" A\n(A, A) .. C")]
    [InlineData("class \"A person with a very long name\" as A {\na\nb\nc\n}", "A [key] -> [k] A\n(A, A) .. C")]
    [InlineData("class \"A person with a very long name\" as A {\na\nb\nc\n}", "A -- A\n(A, A) .. C")]
    [InlineData("class \"A person with a very long name\" as A {\na\nb\nc\n}", "A - B\n(A, B) .> A")]
    [InlineData("class \"A person with a very long name\" as A {\na\nb\nc\n}", "A -- B\n(A, B) .> A")]
    [InlineData("class \"A person with a very long name\" as A {\na\n}", "A - A\n(A, A) .. C")]
    [InlineData("class \"A person with a very long name\" as A", "A - A\n(A, A) .. C")]
    [InlineData("class \"A person with a very long name\" as A {\na\n}", "A [key] -> [k] A\n(A, A) .. C")]
    [InlineData("class A", "A - A\n(A, A) .. C")]
    [InlineData("class A {\nnumber : String\nb\nc\nd\ne\nf\n}", "A - A\n(A, A) .. C")]
    [InlineData("class A {\nnumber : String\nb\nc\nd\ne\nf\n}", "A [key] -> [k] A\n(A, A) .. C")]
    [InlineData("class A {\nnumber : String\nb\nc\nd\ne\nf\n}", "A -- A\n(A, A) .. C")]
    [InlineData("class A {\nnumber : String\nb\nc\nd\ne\nf\n}", "A - B\n(A, B) .> A")]
    [InlineData("class A {\nnumber : String\nb\nc\nd\ne\nf\n}", "A -- B\n(A, B) ..> A")]
    public void PlantUmlClass_Association_EndsOnTheOutlines(string element, string links)
    {
        foreach (var direction in new[] { "top to bottom direction", "left to right direction" })
        {
            // Act
            var placement = Place(Parse($"{direction}\n{element}\n{links}").Lower(ClassTestHelpers.Context()));

            // Assert
            void AssertEnd(SvekNode node, PlacedLabel? qualifier, SvekPoint end, SvekPoint next)
            {
                if (node.Id is not ("A" or "B" or "C"))
                {
                    return;
                }

                var box = placement.Entities.Single(e => ReferenceEquals(e.Entity, node)).Box;
                Assert.True(OnBorder(qualifier?.Box ?? box, end, 0.6), $"{direction}: {end} is not on the border of {node.Id} {box}");
                Assert.False(next.X > box.X && next.X < box.Right && next.Y > box.Y && next.Y < box.Bottom, $"{direction}: the line comes from inside {node.Id}");
            }

            Assert.All(placement.Links, l =>
            {
                var curve = SvekGeometry.Flatten(l.Route, 40);
                Assert.All(placement.Entities, e => Assert.DoesNotContain(curve, p => p.X > e.Box.X + 1 && p.X < e.Box.Right - 1 && p.Y > e.Box.Y + 1 && p.Y < e.Box.Bottom - 1));
                AssertEnd(l.Link.From, l.TailQualifier, l.Route[0], l.Route[1]);
                AssertEnd(l.Link.To, l.HeadQualifier, l.Route[^1], l.Route[^2]);
            });
        }
    }

    /// <summary>
    ///     Validates that <c>hide</c> takes the line to a hidden element and leaves the point, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlClass_AssociationWithHiddenElement_KeepsThePoint()
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{TwoClasses}A -- B\n(A, B) .. C\nhide A\n@enduml").LayoutScene();

        // Assert
        Assert.Equal((1, 2), (scene.Items.Count(i => i.Role == "link-point"), scene.Items.Count(i => i.Role == "link")));
        Assert.Equal(["B", "C"], scene.Items.Where(i => i.Role == "class").Select(i => i.Id));
    }

    /// <summary>
    ///     Validates that <c>(A, B)</c> is a use case where the diagram is no class diagram, also with a text that no class
    ///     has.
    /// </summary>
    /// <param name="body">The diagram body.</param>
    /// <param name="text">The text of the use case.</param>
    [Theory]
    [InlineData("(A, B) .. C", "A, B")]
    [InlineData("actor D\n(A, B) .. D", "A, B")]
    [InlineData("(Buy now, or later) --> (Pay)", "Buy now, or later")]
    [InlineData(":User: --> (Buy, Sell)", "Buy, Sell")]
    public void PlantUml_UseCaseWithComma_IsNoAssociation(string body, string text)
    {
        // Act
        var scene = PlantUmlDocument.Parse($"@startuml\n{body}\n@enduml").LayoutScene();

        // Assert
        Assert.DoesNotContain(scene.Items, i => i.Role == "link-point");
        Assert.Contains(scene.Items.OfType<SceneText>(), t => string.Concat(t.Runs.Select(r => r.Text)) == text);
    }

    /// <summary>
    ///     Validates that the points count as elements for the limit, and that many of them are drawn in time.
    /// </summary>
    [Fact]
    public void PlantUmlClass_ManyAssociations_StayInTheLimits()
    {
        // Arrange
        static string Text(int count) => "@startuml\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => $"class A{i}\nclass B{i}\nA{i} -- B{i}\n(A{i}, B{i}) .. C{i}")) + "\n@enduml";

        // Act / Assert
        Assert.Contains("<svg", PlantUmlDiagram.ToSvg(Text(30)), StringComparison.Ordinal);
        var ex = Assert.Throws<PlantUmlException>(() => PlantUmlDiagram.ToSvg(Text(3000)));
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, ex.Code);
    }
}

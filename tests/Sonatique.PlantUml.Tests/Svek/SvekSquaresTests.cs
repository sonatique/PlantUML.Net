using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Tests.Class;
using Sonatique.PlantUml.Tests.Description;
using Sonatique.PlantUml.Tests.State;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Unit tests for the squares of <see cref="SvekLayout"/>: the rows in which the unlinked elements of a class or a
///     description diagram stand.
/// </summary>
public class SvekSquaresTests
{
    /// <summary>
    ///     Validates the rows against those that PlantUML draws: as many elements in a row as rows, from three elements on;
    ///     links, hidden ones, links to itself and attached notes take an element out of the square.
    /// </summary>
    /// <param name="body">The diagram lines; <c>A,B</c> declares classes.</param>
    /// <param name="expected">The names of each row.</param>
    [Theory]
    [InlineData("A,B", "A B")]
    [InlineData("A,B,C", "A B / C")]
    [InlineData("A,B,C,D", "A B / C D")]
    [InlineData("A,B,C,D,E", "A B C / D E")]
    [InlineData("A,B,C,D,E,F,G,H,I,J", "A B C D / E F G H / I J")]
    [InlineData("A,B,C,D,E,F,G\nA --> B", "A C D E / B F G")]
    [InlineData("A,B,C,D\nA -[hidden]-> B", "A C D / B")]
    [InlineData("A,B,C,D\nA --> A", "A B C / D")]
    [InlineData("A,B,C\nnote right of A : x", "A B C")]
    [InlineData("A,B\nnote \"x\" as N", "A B / N")]
    [InlineData("together {\nA,B\n}\nC,D,E", "A B C / D E")]
    [InlineData("together {\nA,B,C\n}\nD,E,F,G,H,I", "A B C / D E F / G H I")]
    [InlineData("package P {\nA,B,C,D\n}", "A B / C D")]
    [InlineData("package P {\n}\npackage Q {\n}\npackage R {\n}", "P Q R")]
    [InlineData("package P {\nA,B,C\n}\npackage Q {\nD,E,F\n}\npackage R {\nG,H,I\n}", "A B D E / C F / G H / I")]
    public void PlantUmlSvekSquares_ClassDiagram_RowsAsPlantUml(string body, string expected)
    {
        // Act
        var placement = Place(ClassTestHelpers.Parse(Classes(body)).Lower(Context()));

        // Assert
        Assert.Equal(expected, RowsOf(placement));
        AssertApart(placement);
    }

    /// <summary>
    ///     Validates that the rows of a left to right diagram are columns, that a description diagram has squares, and that
    ///     a state diagram has none, as in PlantUML.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSquares_OtherDiagrams_RowsAsPlantUml()
    {
        // Act
        var columns = Place(ClassTestHelpers.Parse("left to right direction\n" + Classes("A,B,C,D,E")).Lower(Context()));
        var elements = Place(DescriptionTestHelpers.Parse("[A]\n(B)\nactor C\nnode D\ncloud E").Lower(Context()));
        var states = Place(StateTestHelpers.Parse("state A\nstate B\nstate C\nstate D").Lower(Context()));

        // Assert
        Assert.Equal("A B C / D E", RowsOf(columns, leftToRight: true));
        Assert.Equal("A B C / D E", RowsOf(elements));
        Assert.Equal("A B C D", RowsOf(states));
    }

    /// <summary>
    ///     Validates that ports are no elements of a square, and that the square stands between them, with every type of
    ///     lines.
    /// </summary>
    /// <param name="lineType">The type of the lines.</param>
    [Theory]
    [InlineData("spline")]
    [InlineData("ortho")]
    [InlineData("polyline")]
    public void PlantUmlSvekSquares_BesidePorts_RowsStandBetweenThem(string lineType)
    {
        // Act
        var placement = Place(DescriptionTestHelpers.Parse($"skinparam linetype {lineType}\ncomponent K {{\nportin p\nportout q\n[A]\n[B]\n[C]\n[D]\n[E]\n}}\n[X] --> p").Lower(Context()));

        // Assert
        Assert.Equal("X / p / A B C / D E / q", RowsOf(placement));
    }

    /// <summary>
    ///     Validates that the rows start at one line, whatever the widths, and that they stay together beside a package that
    ///     is as high as they are.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSquares_WideAndTallNeighbors_RowsStayInLine()
    {
        // Act
        var wide = Place(ClassTestHelpers.Parse(Classes("AVeryLongNameOfAClass,B,C,D\nX --> Y")).Lower(Context()));
        var tall = Place(ClassTestHelpers.Parse(Classes("A,B,C,D\npackage P {\nE,F,G,H\n}\nX --> Y")).Lower(Context()));

        // Assert
        Assert.Equal(BoxOf(wide, "AVeryLongNameOfAClass").X, BoxOf(wide, "C").X, 6);
        Assert.Equal(BoxOf(tall, "A").Bottom + SvekLayout.MinRankSep, BoxOf(tall, "C").Y, 6);
        AssertApart(wide);
        AssertApart(tall);
    }

    /// <summary>
    ///     Validates that <c>together</c> blocks with packages, notes or linked elements in them, and notes on elements,
    ///     stay whole beside the squares.
    /// </summary>
    /// <param name="body">The diagram lines; <c>A,B</c> declares classes.</param>
    [Theory]
    [InlineData("together {\nA,A2\npackage P {\nB,C\nB --> C\n}\n}\nD,E,F")]
    [InlineData("together {\nA,A2\npackage P {\n}\n}\nD,E,F")]
    [InlineData("together {\npackage P {\nnote \"x\" as N\n}\npackage Q {\nnote \"y\" as M\n}\n}\nD,E,F")]
    [InlineData("together {\nA,B\nA --> B\n}\nD,E,F")]
    [InlineData("together {\nA,B\nnote right of A : hi\n}\nC,D,E,F,G\nnote bottom of C : x")]
    [InlineData("left to right direction\npackage P {\nA,B,C,D\n}\nX,Y,Z,U,V,W\nX --> Y\nnote top of Z : x")]
    [InlineData("package P {\nA,B,C,D\n}\nE,F,G,H\nE --> A\npackage Q {\nI,J,K\n}")]
    public void PlantUmlSvekSquares_BlocksAndNotes_StayWhole(string body)
    {
        // Act
        var placement = Place(ClassTestHelpers.Parse(Classes(body)).Lower(Context()));

        // Assert
        AssertApart(placement);
    }

    /// <summary>
    ///     Validates that a thousand unlinked elements are placed within the default limits, in a square.
    /// </summary>
    [Fact]
    public void PlantUmlSvekSquares_ManyElements_StandInASquare()
    {
        // Arrange
        var entities = Enumerable.Range(0, 1000).Select(k => Entity("E" + k)).ToList();
        var links = new List<SvekLink> { new("l", entities[0], entities[1]) };

        // Act
        var placement = Place(new SvekDiagram { Entities = entities, Links = links, SquaresUnlinked = true });

        // Assert
        Assert.Equal(32, RowsOf(placement).Split(" / ").Length);
        AssertApart(placement);
    }

    /// <summary>
    ///     Writes the class declarations of a text.
    /// </summary>
    /// <param name="body">The lines; one of names with commas declares classes.</param>
    /// <returns>The lines of the diagram.</returns>
    private static string Classes(string body) =>
        string.Join('\n', body.Split('\n').Select(l => l.Contains(',', StringComparison.Ordinal) ? "class " + l.Replace(",", "\nclass ", StringComparison.Ordinal) : l));

    /// <summary>
    ///     Gets the names of the elements and the free notes, row by row.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <param name="leftToRight">Whether the rows are columns.</param>
    /// <returns>The rows.</returns>
    private static string RowsOf(SvekPlacement placement, bool leftToRight = false)
    {
        var boxes = placement.Entities.Select(e => (e.Entity.Id, e.Box)).Concat(placement.Notes.Where(n => n.Note.Target is null).Select(n => (n.Note.Id, n.Box)));
        var middles = boxes.Select(b => (b.Id, X: b.Box.X + (b.Box.Width / 2), Y: b.Box.Y + (b.Box.Height / 2)))
            .Select(m => leftToRight ? (m.Id, Along: m.Y, Across: Math.Round(m.X)) : (m.Id, Along: m.X, Across: Math.Round(m.Y)));
        return string.Join(" / ", middles.GroupBy(m => m.Across).OrderBy(g => g.Key).Select(g => string.Join(' ', g.OrderBy(m => m.Along).Select(m => m.Id[(m.Id.LastIndexOf('.') + 1)..]))));
    }

    /// <summary>
    ///     Asserts that no two elements, notes or frames beside each other overlap, and that every frame holds its members.
    /// </summary>
    /// <param name="placement">The placement.</param>
    private static void AssertApart(SvekPlacement placement)
    {
        static bool Overlap(SceneRect a, SceneRect b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
        var frames = placement.Clusters.ToDictionary(c => (SvekNode)c.Cluster, c => c.Box);
        var nodes = placement.Entities.Select(e => (Node: (SvekNode)e.Entity, e.Box)).Concat(placement.Notes.Select(n => (Node: (SvekNode)n.Note, n.Box)))
            .Concat(frames.Select(f => (Node: f.Key, Box: f.Value))).ToList();
        // (a note stands beside its element, whatever frame it is written in)
        static SvekCluster? Around(SvekNode node) => node is SvekNote { Target: { } target } ? target.Parent : node.Parent;
        Assert.DoesNotContain(nodes, a => Around(a.Node) is { } p && (a.Box.X < frames[p].X || a.Box.Y < frames[p].Y || a.Box.Right > frames[p].Right || a.Box.Bottom > frames[p].Bottom));
        Assert.DoesNotContain(nodes.GroupBy(n => Around(n.Node)), g => g.Index().Any(a => g.Skip(a.Index + 1).Any(b => Overlap(a.Item.Box, b.Box))));
    }
}

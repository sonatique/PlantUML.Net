using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Unit tests of the SvekLayout unit: <see cref="SvekLayout"/> (ranks, lengths, hints, links in one rank, clusters
///     laid out on their own and compound clusters, notes, clipping, labels, regions, spacing, limits) and
///     <see cref="PlantUmlLayoutWorkMeter"/>.
/// </summary>
public class SvekLayoutTests
{
    /// <summary>
    ///     Validates that a link of length 2 puts its second end one rank below the first, with a route from the bottom
    ///     border of the first to the top border of the second.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_TopToBottom_SecondEndBelow()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b)] };

        // Act
        var placement = Place(diagram);

        // Assert
        var (boxA, boxB) = (BoxOf(placement, "A"), BoxOf(placement, "B"));
        Assert.True(boxB.Y >= boxA.Bottom + SvekLayout.MinRankSep - 1e-6);
        var route = LinkOf(placement, "l").Route;
        Assert.True(OnBorder(boxA, route[0]) && Math.Abs(route[0].Y - boxA.Bottom) < 1e-6);
        Assert.True(OnBorder(boxB, route[^1]) && Math.Abs(route[^1].Y - boxB.Y) < 1e-6);
        Assert.Equal((0, 0), (Math.Min(boxA.X, boxB.X), boxA.Y));
        Assert.True(placement.Width >= 80 && placement.Height >= boxB.Bottom);
    }

    /// <summary>
    ///     Validates that a left to right diagram puts the second end right of the first.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LeftToRight_SecondEndRight()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b)], RankDir = SvekRankDir.LeftToRight };

        // Act
        var placement = Place(diagram);

        // Assert
        Assert.True(BoxOf(placement, "B").X >= BoxOf(placement, "A").Right + SvekLayout.MinRankSep - 1e-6);
    }

    /// <summary>
    ///     Validates that each character of an arrow body adds a rank: a link of length 3 reaches lower than one of
    ///     length 2.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Length_AddsRanks()
    {
        // Arrange
        var (a, b, c) = (Entity("A"), Entity("B"), Entity("C"));
        var diagram = new SvekDiagram { Entities = [a, b, c], Links = [new SvekLink("l1", a, b) { Length = 3 }, new SvekLink("l2", a, c)] };

        // Act
        var placement = Place(diagram);

        // Assert
        Assert.True(BoxOf(placement, "B").Y > BoxOf(placement, "C").Bottom);
    }

    /// <summary>
    ///     Validates that a link of length 1 keeps both ends in one rank, drawn straight between their borders, with its
    ///     label above the middle of the line.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LengthOne_SameRankStraightWithLabelAbove()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b) { Length = 1, Label = "lbl" }] };

        // Act
        var placement = Place(diagram);

        // Assert
        var (boxA, boxB) = (BoxOf(placement, "A"), BoxOf(placement, "B"));
        Assert.Equal(boxA.Y, boxB.Y, 6);
        var link = LinkOf(placement, "l");
        Assert.Equal(2, link.Route.Count);
        Assert.Equal(link.Route[0].Y, link.Route[1].Y, 6);
        Assert.True(link.Label!.Box.Bottom <= link.Route[0].Y);
        Assert.Equal((link.Route[0].X + link.Route[1].X) / 2, link.Label.Box.X + (link.Label.Box.Width / 2), 6);
    }

    /// <summary>
    ///     Validates the order of a row: a chain of one-rank links written out of order keeps every first end left of
    ///     its second, and a cycle of one-rank links still gives one row without overlaps.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LengthOne_ChainAndCycle_OrderedRows()
    {
        // Arrange: E0-E1-...-E5 written from the last link to the first, and the cycle A-B-C-A
        var chain = Enumerable.Range(0, 6).Select(k => Entity("E" + k)).ToList();
        var (a, b, c) = (Entity("A"), Entity("B"), Entity("C"));
        var links = Enumerable.Range(0, 5).Reverse().Select(k => new SvekLink("e" + k, chain[k], chain[k + 1]) { Length = 1 }).ToList();
        links.AddRange([new SvekLink("ab", a, b) { Length = 1 }, new SvekLink("bc", b, c) { Length = 1 }, new SvekLink("ca", c, a) { Length = 1 }]);
        var diagram = new SvekDiagram { Entities = [.. chain, a, b, c], Links = links };

        // Act
        var placement = Place(diagram);

        // Assert: the chain left to right in one rank, the cycle in one rank without overlaps
        var boxes = chain.Select(e => BoxOf(placement, e.Id)).ToList();
        for (var k = 1; k < boxes.Count; k++)
        {
            Assert.Equal(boxes[0].Y, boxes[k].Y, 6);
            Assert.True(boxes[k].X >= boxes[k - 1].Right + SvekLayout.MinNodeSep - 1e-6);
        }

        string[] ids = ["A", "B", "C"];
        var cycle = ids.Select(id => BoxOf(placement, id)).ToList();
        Assert.All(cycle, box => Assert.Equal(cycle[0].Y, box.Y, 6));
        Assert.True(cycle[0].Right <= cycle[1].X && cycle[1].Right <= cycle[2].X);
    }

    /// <summary>
    ///     Validates that the label of a link drawn in a row leaves room on both sides: at least 8 pixels to each of the
    ///     two units it is between and <see cref="SvekLayout.LabelClearance"/> above the line (PlantUML leaves about 10
    ///     and 4 pixels).
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_RowLabels_ClearOfBothBoxesAndTheLine()
    {
        // Arrange: a wide label between two narrow entities
        var (a, b) = (Entity("A", 40, 40), Entity("B", 40, 40));
        var diagram = new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b) { Length = 1, Label = "a long label here" }] };

        // Act
        var placement = Place(diagram);

        // Assert
        var (boxA, boxB) = (BoxOf(placement, "A"), BoxOf(placement, "B"));
        var link = LinkOf(placement, "l");
        var label = link.Label!.Box;
        Assert.True(label.X - boxA.Right >= 8 && boxB.X - label.Right >= 8, $"label {label} between {boxA} and {boxB}");
        Assert.True(link.Route[0].Y - label.Bottom >= SvekLayout.LabelClearance - 1e-6);
    }

    /// <summary>
    ///     Validates that the label of a link into a unit of a row (the state-labels shape: Draft to Review, with Review
    ///     beside Rejected), which dagre places beside its own route, keeps <see cref="SvekLayout.LabelClearance"/> from
    ///     the drawn curve, which runs to the unit's place in the row, and overlaps no entity.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LabelOfLinkIntoARow_ClearOfTheDrawnCurve()
    {
        // Arrange
        var (start, draft, review, rejected, shipping) = (Entity("Start", 20, 20), Entity("Draft", 50, 50), Entity("Review", 66, 50), Entity("Rejected", 75, 50), Entity("Shipping", 285, 98));
        var diagram = new SvekDiagram
        {
            Entities = [start, draft, review, rejected, shipping],
            Links =
            [
                new SvekLink("start", start, draft),
                new SvekLink("submit", draft, review) { Label = "submit" },
                new SvekLink("declined", review, rejected) { Length = 1, Direction = LinkDirection.Left, Label = "declined" },
                new SvekLink("ship", review, shipping),
            ],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var link = LinkOf(placement, "submit");
        var label = link.Label!.Box;
        var curve = SvekGeometry.Flatten(link.Route, 16);
        var nearest = Enumerable.Range(1, curve.Count - 1).Min(k => RectToSegment(label, curve[k - 1], curve[k]));
        Assert.True(nearest >= SvekLayout.LabelClearance - 0.01, $"label {label} is {nearest} from the curve");
        Assert.All(placement.Entities, e => Assert.False(Overlap(label, e.Box), $"label {label} overlaps {e.Entity.Id}"));
    }

    /// <summary>
    ///     Gets the distance from a rectangle to a segment (zero when they touch or cross), measured at 64 points along
    ///     the segment.
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <returns>The distance.</returns>
    private static double RectToSegment(SceneRect box, SvekPoint a, SvekPoint b) =>
        Enumerable.Range(0, 65).Select(k =>
        {
            var (x, y) = (a.X + ((b.X - a.X) * k / 64), a.Y + ((b.Y - a.Y) * k / 64));
            var dx = Math.Max(0, Math.Max(box.X - x, x - box.Right));
            var dy = Math.Max(0, Math.Max(box.Y - y, y - box.Bottom));
            return Math.Sqrt((dx * dx) + (dy * dy));
        }).Min();

    /// <summary>
    ///     Validates the direction hints: up puts the second end above the first and keeps the route from the first end
    ///     to the second; left and right keep both ends in one rank.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Hints_UpReversesLeftRightSameRank()
    {
        // Arrange
        var (a, b, c, d) = (Entity("A"), Entity("B"), Entity("C"), Entity("D"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c, d],
            Links =
            [
                new SvekLink("up", a, b) { Direction = LinkDirection.Up },
                new SvekLink("left", a, c) { Direction = LinkDirection.Left, Length = 1 },
                new SvekLink("right", a, d) { Direction = LinkDirection.Right, Length = 1 },
            ],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var boxA = BoxOf(placement, "A");
        Assert.True(BoxOf(placement, "B").Bottom < boxA.Y);
        var up = LinkOf(placement, "up").Route;
        Assert.True(OnBorder(boxA, up[0]) && Math.Abs(up[0].Y - boxA.Y) < 1e-6);
        Assert.Equal(boxA.Y, BoxOf(placement, "C").Y, 6);
        Assert.Equal(boxA.Y, BoxOf(placement, "D").Y, 6);
    }

    /// <summary>
    ///     Validates that an up or down link of one character keeps its ends in one rank, as its length says: up puts the
    ///     second end left of the first, down right of it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_UpAndDownOfLengthOne_StayInTheRank()
    {
        // Arrange
        var (a, b, c) = (Entity("A"), Entity("B"), Entity("C"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c],
            Links = [new SvekLink("up", a, b) { Direction = LinkDirection.Up, Length = 1 }, new SvekLink("down", a, c) { Direction = LinkDirection.Down, Length = 1 }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var boxA = BoxOf(placement, "A");
        Assert.Equal((boxA.Y, boxA.Y), (BoxOf(placement, "B").Y, BoxOf(placement, "C").Y));
        Assert.True(BoxOf(placement, "B").Right < boxA.X && boxA.Right < BoxOf(placement, "C").X);
    }

    /// <summary>
    ///     Validates that a link without a rank (<c>norank</c>, Graphviz's <c>constraint=false</c> in PlantUML's
    ///     <c>SvekEdge</c>) moves nothing: the entities are where they are without it, and the link still joins them,
    ///     around what stands between them, and beside another link of the same two.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_NoRank_MovesNothing()
    {
        // Arrange
        var (a, b, c) = (Entity("A"), Entity("B"), Entity("C"));
        SvekLink[] ranked = [new("ab", a, b), new("bc", b, c)];
        SvekLink[] free = [new("ac", a, c) { NoRank = true, Label = "skip" }, new("ba", b, a) { NoRank = true }];

        // Act
        var without = Place(new SvekDiagram { Entities = [a, b, c], Links = ranked });
        var with = Place(new SvekDiagram { Entities = [a, b, c], Links = [.. ranked, .. free] });

        // Assert: the same places against A
        foreach (var id in new[] { "B", "C" })
        {
            Assert.Equal(BoxOf(without, id).Y - BoxOf(without, "A").Y, BoxOf(with, id).Y - BoxOf(with, "A").Y, 6);
            Assert.Equal(BoxOf(without, id).X - BoxOf(without, "A").X, BoxOf(with, id).X - BoxOf(with, "A").X, 6);
        }

        // Around B, from outline to outline, and beside the link that is there already
        var skip = LinkOf(with, "ac");
        Assert.Equal(3, skip.Route.Count);
        Assert.True(OnBorder(BoxOf(with, "A"), skip.Route[0]) && OnBorder(BoxOf(with, "C"), skip.Route[^1]));
        Assert.DoesNotContain(SvekGeometry.Flatten(skip.Route, 16), p => SvekGeometry.Contains(ClipShape.Rectangle, BoxOf(with, "B"), p));
        Assert.Equal(3, LinkOf(with, "ba").Route.Count);
        var label = skip.Label!.Box;
        Assert.DoesNotContain(new[] { "A", "B", "C" }, id => BoxOf(with, id) is var box && label.X < box.Right && box.X < label.Right && label.Y < box.Bottom && box.Y < label.Bottom);
    }

    /// <summary>
    ///     Validates that a link without a rank to a cluster ends at its border, and that its ends are side by side.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_NoRankToACluster_EndsAtItsBorder()
    {
        // Arrange: a link that crosses the border makes the cluster part of the graph
        var package = new SvekCluster("P");
        var (a, b, c) = (Entity("A", parent: package), Entity("B"), Entity("C"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c],
            Clusters = [package],
            Links = [new SvekLink("ac", a, c), new SvekLink("bp", b, package) { NoRank = true }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var box = placement.Clusters.Single().Box;
        var route = LinkOf(placement, "bp").Route;
        Assert.True(OnBorder(box, route[^1]) && OnBorder(BoxOf(placement, "B"), route[0]));
        Assert.True(BoxOf(placement, "B").Y < BoxOf(placement, "C").Y);
    }

    /// <summary>
    ///     Validates the places of the qualifiers of a link against the offsets of PlantUML's <c>Kal</c>: the box is in
    ///     front of the side where the link meets the entity (half a pixel into it above and left of the entity), centered
    ///     on that point, and the line goes from box to box. The layout keeps the room for both.
    /// </summary>
    /// <param name="length">The length of the link.</param>
    /// <param name="direction">The direction.</param>
    /// <param name="leftToRight">Whether the diagram goes from left to right.</param>
    /// <param name="side">The side of the first entity the link leaves from.</param>
    [Theory]
    [InlineData(2, "None", false, "Bottom")]
    [InlineData(2, "Up", false, "Top")]
    [InlineData(1, "Right", false, "Right")]
    [InlineData(1, "Left", false, "Left")]
    [InlineData(2, "None", true, "Right")]
    [InlineData(1, "None", true, "Bottom")]
    public void PlantUmlSvekLayout_Run_Qualifiers_BetweenTheEntityAndTheLine(int length, string direction, bool leftToRight, string side)
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var link = new SvekLink("l", a, b) { Length = length, Direction = Enum.Parse<LinkDirection>(direction), TailQualifier = "key", HeadQualifier = "k" };
        var diagram = new SvekDiagram { Entities = [a, b], Links = [link], RankDir = leftToRight ? SvekRankDir.LeftToRight : SvekRankDir.TopToBottom };

        // Act
        var placement = Place(diagram);

        // Assert
        var placed = LinkOf(placement, "l");
        var opposite = side switch { "Bottom" => "Top", "Top" => "Bottom", "Right" => "Left", _ => "Right" };
        Check(BoxOf(placement, "A"), placed.TailQualifier!.Box, placed.Route[0], side);
        Check(BoxOf(placement, "B"), placed.HeadQualifier!.Box, placed.Route[^1], opposite);
        var (from, to) = (placed.Route[0], placed.Route[^1]);
        var space = length == 1 ? SvekLayout.MinNodeSep : SvekLayout.MinRankSep;
        Assert.True((side is "Top" or "Bottom" ? Math.Abs(to.Y - from.Y) : Math.Abs(to.X - from.X)) >= space - 1e-6);

        static void Check(SceneRect entity, SceneRect box, SvekPoint end, string side)
        {
            var (x, y, endX, endY) = side switch
            {
                "Bottom" => (end.X - (box.Width / 2), entity.Bottom, end.X, entity.Bottom + box.Height),
                "Top" => (end.X - (box.Width / 2), entity.Y - box.Height + 0.5, end.X, entity.Y - box.Height),
                "Right" => (entity.Right, end.Y - (box.Height / 2), entity.Right + box.Width, end.Y),
                _ => (entity.X - box.Width + 0.5, end.Y - (box.Height / 2), entity.X - box.Width, end.Y),
            };
            Assert.Equal((Math.Round(x, 6), Math.Round(y, 6)), (Math.Round(box.X, 6), Math.Round(box.Y, 6)));
            Assert.Equal((Math.Round(endX, 6), Math.Round(endY, 6)), (Math.Round(end.X, 6), Math.Round(end.Y, 6)));
        }
    }

    /// <summary>
    ///     Validates that the qualifiers on one side of an entity are 10 apart (5 on each side in <c>Kal.getX1</c> and
    ///     <c>getX2</c>) and in front of the side as far as they fit, that another link there keeps clear of them, and that
    ///     the labels at the ends do too.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Qualifiers_KeepApart()
    {
        // Arrange
        var (a, b) = (Entity("A", 120), Entity("B"));
        SvekLink[] links =
        [
            new("one", a, b) { TailQualifier = "one", TailLabel = "1" },
            new("two", a, b) { TailQualifier = "two", HeadLabel = "*", HeadQualifier = "k" },
            new("back", b, a),
        ];

        // Act
        var placement = Place(new SvekDiagram { Entities = [a, b], Links = links });

        // Assert
        var box = BoxOf(placement, "A");
        var row = new[] { LinkOf(placement, "one"), LinkOf(placement, "two") }.Select(l => l.TailQualifier!.Box).OrderBy(q => q.X).ToList();
        Assert.True(row[1].X - row[0].Right >= 10 - 1e-6);
        Assert.True(row[0].X >= box.X - 1e-6 && row[1].Right <= box.Right + 1e-6);
        var back = LinkOf(placement, "back").Route[^1];
        Assert.Equal(box.Bottom, back.Y, 6);
        Assert.All(row, q => Assert.True(back.X <= q.X - 5 + 1e-6 || back.X >= q.Right + 5 - 1e-6));
        var qualifiers = placement.Links.SelectMany(l => new[] { l.TailQualifier, l.HeadQualifier }).OfType<PlacedLabel>().ToList();
        Assert.Equal(3, qualifiers.Count);
        foreach (var label in new[] { LinkOf(placement, "one").TailLabel!, LinkOf(placement, "two").HeadLabel! })
        {
            Assert.DoesNotContain(qualifiers, q => Overlap(q.Box, label.Box));
        }
    }

    /// <summary>
    ///     Validates that the line and its end shapes begin at the box of a qualifier where the entity is lower (narrower
    ///     in a left to right diagram) than its row: beside a note, and beside a taller entity.
    /// </summary>
    /// <param name="leftToRight">Whether the diagram goes from left to right.</param>
    /// <param name="note">Whether the neighbor is a note.</param>
    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void PlantUmlSvekLayout_Run_QualifierBesideATallerNeighbor_HidesNoEnd(bool leftToRight, bool note)
    {
        // Arrange: the neighbor is 22 larger, so that the border of the row is behind the qualifier
        var (a, b, c) = (Entity("A"), Entity("B"), leftToRight ? Entity("C", 102) : Entity("C", 80, 62));
        var diagram = new SvekDiagram
        {
            Entities = note ? [a, b] : [a, b, c],
            Notes = note ? [new SvekNote("N", leftToRight ? "a\nnote\nof\nfour lines" : "a wide note\nof three\nlines") { Target = a, Position = leftToRight ? NotePosition.Bottom : NotePosition.Right }] : [],
            Links =
            [
                new SvekLink("out", a, b) { TailDecor = LinkDecor.Composition, TailQualifier = "q" },
                new SvekLink("in", b, a) { HeadDecor = LinkDecor.Extends, HeadQualifier = "q" },
                .. note ? Array.Empty<SvekLink>() : [new SvekLink("row", a, c) { Length = 1 }],
            ],
            RankDir = leftToRight ? SvekRankDir.LeftToRight : SvekRankDir.TopToBottom,
        };

        // Act
        var placement = Place(diagram);

        // Assert
        Assert.Null(SvekLayoutRandomTests.HiddenEnd(LinkOf(placement, "out")));
        Assert.Null(SvekLayoutRandomTests.HiddenEnd(LinkOf(placement, "in")));
    }

    /// <summary>
    ///     Validates that every qualifier has its room where the link has another way: at a link from an entity to itself,
    ///     at a hidden link (which keeps the room and draws nothing), at a floating note (which then has a line, not a
    ///     pointer), at the border of a cluster, and at a link without a rank.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Qualifiers_HaveRoomAtEveryLink()
    {
        // Arrange
        var package = new SvekCluster("P");
        var (a, b, c) = (Entity("A", parent: package), Entity("B"), Entity("C"));
        var note = new SvekNote("N", "note");
        SvekLink Qualified(string id, SvekNode from, SvekNode to) => new(id, from, to) { TailQualifier = "t", HeadQualifier = "h" };
        SvekLink[] links =
        [
            Qualified("self", b, b),
            new("hidden", a, b) { TailQualifier = "t", HeadQualifier = "h", Style = LinkStyle.Hidden },
            Qualified("note", note, b),
            Qualified("cluster", c, package),
            new("free", b, c) { TailQualifier = "t", HeadQualifier = "h", NoRank = true },
        ];

        // Act
        var placement = Place(new SvekDiagram { Entities = [a, b, c], Clusters = [package], Notes = [note], Links = links });
        var alone = Place(new SvekDiagram { Entities = [c], Notes = [note], Links = [Qualified("note", note, c)] });

        // Assert
        var boxes = placement.Links.SelectMany(l => new[] { l.TailQualifier!.Box, l.HeadQualifier!.Box }).ToList();
        Assert.Equal(10, boxes.Count);
        Assert.All(boxes, q => Assert.True(Contains(new SceneRect(0, 0, placement.Width, placement.Height), q)));
        Assert.All(boxes, q => Assert.DoesNotContain(new[] { "A", "B", "C" }, id => Overlap(BoxOf(placement, id), q with { X = q.X + 1, Y = q.Y + 1, Width = q.Width - 2, Height = q.Height - 2 })));
        Assert.False(LinkOf(placement, "hidden").Drawn);
        Assert.True(LinkOf(alone, "note").Drawn);
        Assert.Null(alone.Notes.Single().PointerSide);
    }

    /// <summary>
    ///     Validates that a hidden link is laid out (its ends get ranks) but not drawn.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_HiddenLink_LaidOutNotDrawn()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b) { Style = LinkStyle.Hidden }] };

        // Act
        var placement = Place(diagram);

        // Assert
        Assert.False(LinkOf(placement, "l").Drawn);
        Assert.True(BoxOf(placement, "B").Y > BoxOf(placement, "A").Bottom);
    }

    /// <summary>
    ///     Validates that a link in one rank that would cross another node is drawn as an arc over it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LinkInOneRankAcrossANode_IsAnArc()
    {
        // Arrange: A - B - C in one rank, and A - C
        var (a, b, c) = (Entity("A"), Entity("B"), Entity("C"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c],
            Links = [new SvekLink("ab", a, b) { Length = 1 }, new SvekLink("bc", b, c) { Length = 1 }, new SvekLink("ac", a, c) { Length = 1 }],
        };

        // Act
        var placement = Place(diagram);

        // Assert: the long link has a control point above the middle node
        string[] ids = ["A", "B", "C"];
        var boxes = ids.Select(id => BoxOf(placement, id)).OrderBy(r => r.X).ToList();
        var arc = placement.Links.Where(l => l.Route.Count == 3).ToList();
        var route = Assert.Single(arc).Route;
        Assert.True(route[1].Y < boxes[1].Y);
        Assert.True(placement.Links.Where(l => l.Route.Count == 2).All(l => Math.Abs(l.Route[0].Y - l.Route[1].Y) < 1e-6));
    }

    /// <summary>
    ///     Validates that links drawn in a row between the same two units are kept apart: the first straight, the
    ///     second an arc below, the third an arc above, and the label of an arc at the middle of its curve, beside it and
    ///     clear of it by <see cref="SvekLayout.LabelClearance"/>.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_ParallelLinksInARow_AreSpreadApart()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b],
            Links =
            [
                new SvekLink("first", a, b) { Length = 1 },
                new SvekLink("second", a, b) { Length = 1, Label = "below" },
                new SvekLink("third", b, a) { Length = 1, Direction = LinkDirection.Left },
            ],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var middle = BoxOf(placement, "A").Y + (BoxOf(placement, "A").Height / 2);
        Assert.Equal(2, LinkOf(placement, "first").Route.Count);
        var second = LinkOf(placement, "second");
        var third = LinkOf(placement, "third");
        Assert.True(second.Route[1].Y > middle + SvekLayout.ParallelArcStep - 1e-6);
        Assert.True(third.Route[1].Y < middle - SvekLayout.ParallelArcStep + 1e-6);
        var apex = (second.Route[0].Y + (2 * second.Route[1].Y) + second.Route[2].Y) / 4;
        var label = second.Label!.Box;
        Assert.True(label.Bottom <= apex - SvekLayout.LabelClearance + 1e-6 && label.Bottom >= apex - SvekLayout.LabelClearance - 10, $"label {label} apex {apex}");
    }

    /// <summary>
    ///     Validates that a label with no clear place within 32 pixels (the label of a loop on a small entity, right of
    ///     which stands a large entity of its row) stays where it was placed: right of the loop, at the middle of the
    ///     entity.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LabelWithNoClearPlace_StaysWhereItWasPlaced()
    {
        // Arrange
        var (a, b) = (Entity("A", 40, 40), Entity("B", 200, 200));
        var diagram = new SvekDiagram
        {
            Entities = [a, b],
            Links = [new SvekLink("row", a, b) { Length = 1 }, new SvekLink("loop", a, a) { Label = "loop label" }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var boxA = BoxOf(placement, "A");
        var label = LinkOf(placement, "loop").Label!.Box;
        Assert.Equal(boxA.Right + 18 + 8 + SvekLayout.LabelOffset, label.X, 6);
        Assert.Equal(boxA.Y + (boxA.Height / 2), label.Y + (label.Height / 2), 6);
    }

    /// <summary>
    ///     Validates that the labels of two links between the same two entities, one each way, are not moved onto the
    ///     other link or onto each other: each label keeps off the drawn curve of the other link and the two labels do
    ///     not overlap.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LabelsOfTwoWayLinks_StayOffTheOtherLink()
    {
        // Arrange
        var (start, idle, running) = (Entity("Start", 20, 20), Entity("Idle", 50, 40), Entity("Running", 70, 40));
        var diagram = new SvekDiagram
        {
            Entities = [start, idle, running],
            Links =
            [
                new SvekLink("init", start, idle),
                new SvekLink("start", idle, running) { Label = "start" },
                new SvekLink("stop", running, idle) { Label = "stop" },
            ],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var (go, back) = (LinkOf(placement, "start"), LinkOf(placement, "stop"));
        foreach (var (link, other) in new[] { (go, back), (back, go) })
        {
            var label = link.Label!.Box;
            var curve = SvekGeometry.Flatten(other.Route, 16);
            var nearest = Enumerable.Range(1, curve.Count - 1).Min(k => RectToSegment(label, curve[k - 1], curve[k]));
            Assert.True(nearest > 0, $"label {label} touches the other link");
        }

        Assert.False(Overlap(go.Label!.Box, back.Label!.Box), "the labels overlap");
    }

    /// <summary>
    ///     Validates that the label of a link from a cluster that links cross, which dagre centers inside the cluster,
    ///     is placed beside the part of the route outside the cluster.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LabelOfLinkFromCompoundCluster_StaysOutside()
    {
        // Arrange
        var cluster = new SvekCluster("P") { Image = new TestClusterImage(20, 10, 0) };
        var (inside, outside, target) = (Entity("In", parent: cluster), Entity("Out"), Entity("T"));
        var diagram = new SvekDiagram
        {
            Entities = [inside, outside, target],
            Clusters = [cluster],
            Links = [new SvekLink("cross", outside, inside), new SvekLink("away", cluster, target) { Label = "leave" }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var box = placement.Clusters[0].Box;
        var label = LinkOf(placement, "away").Label!.Box;
        Assert.False(Overlap(box, label));
    }

    /// <summary>
    ///     Validates the notes attached to each side of an entity: left and right ones in its rank, 18 from the entity
    ///     and centered on it, top and bottom ones a rank before and after it, each with a pointer from the side facing
    ///     the entity to the entity's border.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_AttachedNotes_OnEachSideWithPointers()
    {
        // Arrange
        var a = Entity("A");
        var notes = new[] { NotePosition.Left, NotePosition.Right, NotePosition.Top, NotePosition.Bottom }
            .Select(p => new SvekNote("N" + p, p.ToString()) { Target = a, Position = p })
            .ToList();
        var diagram = new SvekDiagram { Entities = [a], Notes = notes };

        // Act
        var placement = Place(diagram);

        // Assert
        var box = BoxOf(placement, "A");
        var placed = placement.Notes.ToDictionary(n => n.Note.Position);
        Assert.Equal(box.X - SvekLayout.NoteGap, placed[NotePosition.Left].Box.Right, 6);
        Assert.Equal(box.Right + SvekLayout.NoteGap, placed[NotePosition.Right].Box.X, 6);
        Assert.True(placed[NotePosition.Top].Box.Bottom <= box.Y - SvekLayout.MinRankSep + 1e-6);
        Assert.True(placed[NotePosition.Bottom].Box.Y >= box.Bottom + SvekLayout.MinRankSep - 1e-6);
        Assert.Equal<NotePosition?>(NotePosition.Right, placed[NotePosition.Left].PointerSide);
        Assert.Equal<NotePosition?>(NotePosition.Left, placed[NotePosition.Right].PointerSide);
        Assert.Equal<NotePosition?>(NotePosition.Bottom, placed[NotePosition.Top].PointerSide);
        Assert.Equal<NotePosition?>(NotePosition.Top, placed[NotePosition.Bottom].PointerSide);
        Assert.All(placed.Values, n => Assert.True(OnBorder(box, n.PointerTip)));
        Assert.All(placed.Values, n => Assert.False(Overlap(n.Box, box)));
    }

    /// <summary>
    ///     Validates that the notes attached above and below linked entities are nodes of their own that the link routes
    ///     keep clear of (no route crosses a note, no note overlaps an entity).
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_AttachedNotes_KeepClearOfLinks()
    {
        // Arrange
        var (reader, sensor) = (Entity("Reader"), Entity("Sensor"));
        var diagram = new SvekDiagram
        {
            Entities = [sensor, reader],
            Notes =
            [
                new SvekNote("N1", "left") { Target = sensor, Position = NotePosition.Left },
                new SvekNote("N2", "right") { Target = reader, Position = NotePosition.Right },
                new SvekNote("N3", "top note") { Target = sensor, Position = NotePosition.Top },
                new SvekNote("N4", "bottom note") { Target = reader, Position = NotePosition.Bottom },
            ],
            Links = [new SvekLink("l1", reader, sensor) { HeadDecor = LinkDecor.Arrow }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var route = LinkOf(placement, "l1").Route;
        var entities = placement.Entities.Select(e => e.Box).ToList();
        foreach (var note in placement.Notes)
        {
            var inner = new SceneRect(note.Box.X + 0.5, note.Box.Y + 0.5, note.Box.Width - 1, note.Box.Height - 1);
            Assert.DoesNotContain(route.Zip(route.Skip(1)), s => SegmentCrosses(s.First, s.Second, inner));
            Assert.DoesNotContain(entities, e => Overlap(e, note.Box));
        }
    }

    /// <summary>
    ///     Validates that in a left to right diagram the notes above and below an entity share its rank (stacked with
    ///     it) and the notes left and right of it are a rank before and after it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_AttachedNotesLeftToRight_KeepTheirSides()
    {
        // Arrange
        var a = Entity("A");
        var notes = new[] { NotePosition.Left, NotePosition.Right, NotePosition.Top, NotePosition.Bottom }
            .Select(p => new SvekNote("N" + p, p.ToString()) { Target = a, Position = p })
            .ToList();
        var diagram = new SvekDiagram { Entities = [a], Notes = notes, RankDir = SvekRankDir.LeftToRight };

        // Act
        var placement = Place(diagram);

        // Assert
        var box = BoxOf(placement, "A");
        var placed = placement.Notes.ToDictionary(n => n.Note.Position, n => n.Box);
        Assert.Equal(box.Y - SvekLayout.NoteGap, placed[NotePosition.Top].Bottom, 6);
        Assert.Equal(box.Bottom + SvekLayout.NoteGap, placed[NotePosition.Bottom].Y, 6);
        Assert.True(placed[NotePosition.Left].Right < box.X);
        Assert.True(placed[NotePosition.Right].X > box.Right);
    }

    /// <summary>
    ///     Decides whether a segment crosses the inside of a rectangle (sampled finely).
    /// </summary>
    /// <param name="a">The start.</param>
    /// <param name="b">The end.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>True when a sample of the segment is inside.</returns>
    private static bool SegmentCrosses(SvekPoint a, SvekPoint b, SceneRect box) =>
        Enumerable.Range(0, 201).Select(k => k / 200.0)
            .Any(t =>
            {
                var (x, y) = (a.X + (t * (b.X - a.X)), a.Y + (t * (b.Y - a.Y)));
                return x > box.X && x < box.Right && y > box.Y && y < box.Bottom;
            });

    /// <summary>
    ///     Validates that a floating note with a single link to an entity points at the entity instead of drawing the
    ///     link, and that a note with two links keeps them.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_FloatingNoteWithOneLink_PointsAtTheEntity()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var (single, shared) = (new SvekNote("N1", "one link"), new SvekNote("N2", "two links"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b],
            Notes = [single, shared],
            Links = [new SvekLink("l1", a, single) { Style = LinkStyle.Dashed }, new SvekLink("l2", shared, a), new SvekLink("l3", shared, b)],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        Assert.False(LinkOf(placement, "l1").Drawn);
        var note = placement.Notes.Single(n => n.Note.Id == "N1");
        Assert.NotNull(note.PointerSide);
        Assert.True(OnBorder(BoxOf(placement, "A"), note.PointerTip));
        Assert.True(OnBorder(note.Box, note.PointerBase));
        Assert.True(LinkOf(placement, "l2").Drawn && LinkOf(placement, "l3").Drawn);
        Assert.Null(placement.Notes.Single(n => n.Note.Id == "N2").PointerSide);
    }

    /// <summary>
    ///     Validates that a note on a link is placed in the label slot of the link, below its label.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_NoteOnLink_BelowTheLabel()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var link = new SvekLink("l", a, b) { Label = "label" };
        var diagram = new SvekDiagram { Entities = [a, b], Links = [link], Notes = [new SvekNote("N", "on link") { Link = link, Position = NotePosition.Bottom }] };

        // Act
        var placement = Place(diagram);

        // Assert
        var label = LinkOf(placement, "l").Label!.Box;
        var note = placement.Notes.Single().Box;
        Assert.Equal(label.Bottom, note.Y, 6);
        Assert.False(Overlap(note, BoxOf(placement, "A")) || Overlap(note, BoxOf(placement, "B")));
    }

    /// <summary>
    ///     Validates that a cluster that no link crosses is laid out on its own: it encloses its members with its padding
    ///     and header, and a link to the cluster ends on its border.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_ClusterWithoutCrossingLinks_LaidOutOnItsOwn()
    {
        // Arrange
        var image = new TestClusterImage(28, 16, 200);
        var package = new SvekCluster("P") { Image = image };
        var (a, b, c) = (Entity("A", parent: package), Entity("B", parent: package), Entity("C"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c],
            Clusters = [package],
            Links = [new SvekLink("inner", a, b), new SvekLink("outer", c, package)],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var box = placement.Clusters.Single().Box;
        var (boxA, boxB) = (BoxOf(placement, "A"), BoxOf(placement, "B"));
        Assert.True(Contains(box, boxA) && Contains(box, boxB));
        Assert.Equal(box.Y + image.HeaderHeight + image.Padding, Math.Min(boxA.Y, boxB.Y), 6);
        Assert.True(box.Width >= 200 - 1e-6);
        Assert.True(OnBorder(box, LinkOf(placement, "outer").Route[^1]));
        Assert.False(Overlap(BoxOf(placement, "C"), box));
    }

    /// <summary>
    ///     Validates that a cluster that links cross is a compound node made tight around its members with its padding,
    ///     with a header band above them, overlapping nothing outside, and that a link to the cluster is cut at its
    ///     border.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_CompoundCluster_HeaderBandAndCutLinks()
    {
        // Arrange
        var image = new TestClusterImage(30, 16, 0);
        var package = new SvekCluster("P") { Image = image };
        var (a, b) = (Entity("A", parent: package), Entity("B", parent: package));
        var (x, y, z) = (Entity("X"), Entity("Y"), Entity("Z"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, x, y, z],
            Clusters = [package],
            Links = [new SvekLink("xa", x, a), new SvekLink("ab", a, b), new SvekLink("by", b, y), new SvekLink("zp", z, package)],
        };

        // Act
        var placement = Place(diagram);

        // Assert: the members inside with the header above them, nothing else inside
        var box = placement.Clusters.Single().Box;
        var members = new[] { BoxOf(placement, "A"), BoxOf(placement, "B") };
        Assert.All(members, m => Assert.True(Contains(box, m)));
        Assert.True(members.Min(m => m.Y) >= box.Y + image.HeaderHeight + image.Padding - 1e-6);
        string[] ids = ["X", "Y", "Z"];
        Assert.All(ids, id => Assert.False(Overlap(BoxOf(placement, id), box)));
        Assert.True(OnBorder(box, LinkOf(placement, "zp").Route[^1], 1e-6));
    }

    /// <summary>
    ///     Validates that nested compound clusters each get their header band and that no two entities overlap.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_NestedCompoundClusters_NoOverlaps()
    {
        // Arrange
        var outer = new SvekCluster("O") { Image = new TestClusterImage(30, 16, 0) };
        var inner = new SvekCluster("O.I") { Parent = outer, Image = new TestClusterImage(20, 16, 0) };
        var (a, b, c, d) = (Entity("A", parent: inner), Entity("B", parent: outer), Entity("C"), Entity("D", parent: inner));
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c, d],
            Clusters = [outer, inner],
            Links = [new SvekLink("ca", c, a), new SvekLink("ab", a, b), new SvekLink("bc", b, c), new SvekLink("ad", a, d) { Length = 1 }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var (outerBox, innerBox) = (placement.Clusters[0].Box, placement.Clusters[1].Box);
        Assert.True(Contains(outerBox, innerBox));
        Assert.True(innerBox.Y >= outerBox.Y + 30 - 1e-6);
        Assert.True(BoxOf(placement, "A").Y >= innerBox.Y + 20 + 16 - 1e-6);
        var boxes = placement.Entities.Select(e => e.Box).ToList();
        for (var i = 0; i < boxes.Count; i++)
        {
            for (var j = i + 1; j < boxes.Count; j++)
            {
                Assert.False(Overlap(boxes[i], boxes[j]));
            }
        }

        Assert.False(Overlap(BoxOf(placement, "C"), outerBox));
    }

    /// <summary>
    ///     Validates a link from an entity to itself and two parallel links: every route has points, starts and ends on
    ///     the borders, and the parallel routes differ.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_SelfAndParallelLinks_AreRouted()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram
        {
            Entities = [a, b],
            Links = [new SvekLink("self", a, a), new SvekLink("p1", a, b) { Label = "one" }, new SvekLink("p2", a, b) { Label = "two" }],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var self = LinkOf(placement, "self").Route;
        Assert.True(self.Count >= 3);
        Assert.True(OnBorder(BoxOf(placement, "A"), self[0]) && OnBorder(BoxOf(placement, "A"), self[^1]));
        Assert.NotEqual(LinkOf(placement, "p1").Route, LinkOf(placement, "p2").Route);
    }

    /// <summary>
    ///     Validates that the routes end on the outline the image gives: an ellipse, and a circle inside a larger box.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_ClipOutlines_RoutesEndOnThem()
    {
        // Arrange: a use case ellipse and an interface circle with its name below
        var ellipse = Entity("U", 120, 40, clip: new SvekClip(ClipShape.Ellipse, new SceneRect(0, 0, 120, 40)));
        var circle = Entity("I", 60, 40, clip: new SvekClip(ClipShape.Ellipse, new SceneRect(22, 0, 16, 16)));
        var a = Entity("A");
        var diagram = new SvekDiagram { Entities = [a, ellipse, circle], Links = [new SvekLink("u", a, ellipse), new SvekLink("i", circle, a)] };

        // Act
        var placement = Place(diagram);

        // Assert
        var u = BoxOf(placement, "U");
        var end = LinkOf(placement, "u").Route[^1];
        Assert.Equal(1, (Math.Pow(end.X - (u.X + 60), 2) / 3600) + (Math.Pow(end.Y - (u.Y + 20), 2) / 400), 6);
        var i = BoxOf(placement, "I");
        var start = LinkOf(placement, "i").Route[0];
        Assert.Equal(8, Math.Sqrt(Math.Pow(start.X - (i.X + 30), 2) + Math.Pow(start.Y - (i.Y + 8), 2)), 6);
    }

    /// <summary>
    ///     Validates the labels: the middle label beside its route with its direction triangle pointing along the link,
    ///     and the end labels near their ends, off the entities.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Labels_PlacedBesideTheRoute()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var link = new SvekLink("l", a, b) { Label = "uses", LabelArrow = LinkLabelArrow.Forward, TailLabel = "1", HeadLabel = "0..*" };
        var diagram = new SvekDiagram { Entities = [a, b], Links = [link] };

        // Act
        var placement = Place(diagram);

        // Assert
        var placed = LinkOf(placement, "l");
        var (boxA, boxB) = (BoxOf(placement, "A"), BoxOf(placement, "B"));
        Assert.Equal(Math.PI / 2, placed.Label!.ArrowAngle ?? double.NaN, 6);
        Assert.True(placed.Label.Box.X >= placed.Route[0].X);
        Assert.False(Overlap(placed.TailLabel!.Box, boxA) || Overlap(placed.TailLabel.Box, boxB));
        Assert.False(Overlap(placed.HeadLabel!.Box, boxA) || Overlap(placed.HeadLabel.Box, boxB));
        Assert.True(placed.TailLabel.Box.Y < placed.HeadLabel.Box.Y);
        Assert.True(placed.TailLabel.Box.Y - boxA.Bottom < 30 && boxB.Y - placed.HeadLabel.Box.Bottom < 30);
    }

    /// <summary>
    ///     Validates the concurrent regions of a cluster: stacked regions with horizontal separators, regions side by
    ///     side with vertical separators, and a link between two regions left unrouted.
    /// </summary>
    /// <param name="arrangement">The arrangement (a <see cref="ClusterConcurrency"/> name).</param>
    [Theory]
    [InlineData("Stacked")]
    [InlineData("SideBySide")]
    public void PlantUmlSvekLayout_Run_ConcurrentRegions_ArrangedWithSeparators(string arrangement)
    {
        // Arrange
        var concurrency = Enum.Parse<ClusterConcurrency>(arrangement);
        var composite = new SvekCluster("S") { Concurrency = concurrency, Image = new TestClusterImage(20, 10, 0) };
        var (r1, r2) = (new SvekCluster("S.1") { Parent = composite }, new SvekCluster("S.2") { Parent = composite });
        var (a, b, c) = (Entity("A", parent: r1), Entity("B", parent: r1), Entity("C", parent: r2));
        var outside = Entity("X");
        var diagram = new SvekDiagram
        {
            Entities = [a, b, c, outside],
            Clusters = [composite, r1, r2],
            Links = [new SvekLink("ab", a, b), new SvekLink("cross", b, c), new SvekLink("in", outside, a)],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var box = placement.Clusters[0].Box;
        var separator = Assert.Single(placement.Clusters[0].Separators);
        var (regionA, regionC) = (placement.Clusters[1].Box, placement.Clusters[2].Box);
        if (concurrency == ClusterConcurrency.Stacked)
        {
            Assert.Equal((box.X + SvekLayout.SeparatorInset, box.Right - SvekLayout.SeparatorInset), (separator.From.X, separator.To.X));
            Assert.Equal(regionA.Bottom, separator.From.Y, 6);
            Assert.True(BoxOf(placement, "C").Y > BoxOf(placement, "B").Bottom);
        }
        else
        {
            Assert.Equal((box.Y + 20 + SvekLayout.SeparatorInset, box.Bottom - SvekLayout.SeparatorInset), (separator.From.Y, separator.To.Y));
            Assert.Equal(regionA.Right, separator.From.X, 6);
            Assert.True(BoxOf(placement, "C").X > BoxOf(placement, "B").Right);
        }

        Assert.True(Contains(box, regionA) && Contains(box, regionC));
        Assert.False(LinkOf(placement, "cross").Drawn);
        Assert.Empty(LinkOf(placement, "cross").Route);
        Assert.True(OnBorder(box, LinkOf(placement, "in").Route[^1]));
    }

    /// <summary>
    ///     Validates that the diagram's space between ranks replaces PlantUML's default.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_RankSep_ChangesTheSpace()
    {
        // Arrange
        var (a, b) = (Entity("A"), Entity("B"));
        var diagram = new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b)], RankSep = 150 };

        // Act
        var placement = Place(diagram);

        // Assert
        Assert.True(BoxOf(placement, "B").Y - BoxOf(placement, "A").Bottom >= 150 - 1e-6);
    }

    /// <summary>
    ///     Validates that an empty diagram has no size.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_EmptyDiagram_HasNoSize()
    {
        // Act
        var placement = Place(new SvekDiagram());

        // Assert
        Assert.Equal((0, 0), (placement.Width, placement.Height));
    }

    /// <summary>
    ///     Validates that the work of a layout is deterministic and counted by the meter.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Work_IsDeterministic()
    {
        // Arrange
        static (long Used, SvekPlacement Placement) Run()
        {
            var entities = Enumerable.Range(0, 6).Select(k => Entity("E" + k)).ToList();
            var links = entities.Skip(1).Select((e, k) => new SvekLink("l" + k, entities[k / 2], e) { Label = "x" }).ToList();
            var meter = new PlantUmlLayoutWorkMeter(PlantUmlLimits.Default.MaxLayoutWork, default, CancellationToken.None);
            var placement = SvekLayout.Run(new SvekDiagram { Entities = entities, Links = links }, Context(), meter);
            return (meter.Used, placement);
        }

        // Act
        var (first, second) = (Run(), Run());

        // Assert
        Assert.True(first.Used > 0);
        Assert.Equal(first.Used, second.Used);
        Assert.Equal(first.Placement.Entities.Select(e => e.Box), second.Placement.Entities.Select(e => e.Box));
    }

    /// <summary>
    ///     Validates that a layout past a small work budget fails with a located limit error.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_SmallBudget_LocatedLimitExceeded()
    {
        // Arrange
        var entities = Enumerable.Range(0, 8).Select(k => Entity("E" + k)).ToList();
        var links = entities.Skip(1).Select((e, k) => new SvekLink("l" + k, entities[k], e)).ToList();
        var location = new PlantUmlLocation(1, 1);
        var diagram = new SvekDiagram { Entities = entities, Links = links, Location = location };
        var limits = new PlantUmlLimits { MaxLayoutWork = 50 };

        // Act
        var ex = Assert.Throws<PlantUmlException>(() => SvekLayout.Run(diagram, Context(limits)));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 1, 1), (ex.Code, ex.Line, ex.Column));
        Assert.Equal("the layout needs more than 50 units of work", ex.Message);
    }

    /// <summary>
    ///     Validates that a canceled call stops the layout.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_Canceled_Throws()
    {
        // Arrange
        using var source = new CancellationTokenSource();
        source.Cancel();
        var context = Context() with { CancellationToken = source.Token };
        var (a, b) = (Entity("A"), Entity("B"));

        // Act / Assert
        Assert.ThrowsAny<OperationCanceledException>(() => SvekLayout.Run(new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b)] }, context));
    }

    /// <summary>
    ///     Validates generated diagrams with entities on the borders of nested clusters, links from inside and outside,
    ///     and notes: every such entity stands with its middle on its side of its cluster, inputs where the ranks begin
    ///     and outputs where they end, with its name beside it; the other members are inside, below the header; no two
    ///     entities overlap; every link ends on the outline of its entities; and one with corners goes straight out of such
    ///     an entity on the right side of the border, and not over its name.
    /// </summary>
    /// <param name="direction">The rank direction.</param>
    /// <param name="lineType">The type of the lines.</param>
    [Theory]
    [InlineData("TopToBottom", "Curve")]
    [InlineData("LeftToRight", "Curve")]
    [InlineData("TopToBottom", "Ortho")]
    [InlineData("LeftToRight", "Ortho")]
    [InlineData("TopToBottom", "Polyline")]
    [InlineData("LeftToRight", "Polyline")]
    public void PlantUmlSvekLayout_Run_EntitiesOnBorders_StandOnTheirSide(string direction, string lineType)
    {
        // (in 489 dagre alone does not keep the entities of a side in one rank)
        foreach (var seed in Enumerable.Range(0, 60).Append(489))
        {
            // Arrange
            var diagram = WithBorders(new Random(seed), Enum.Parse<SvekRankDir>(direction), Enum.Parse<LineType>(lineType));

            // Act
            var placement = Place(diagram);

            // Assert
            var clusters = placement.Clusters.ToDictionary(c => c.Cluster, c => c.Box);
            var isAtRight = lineType != "Curve" && direction == "TopToBottom";
            Assert.Equal(diagram.Entities.Count, placement.Entities.Count);
            foreach (var (entity, box) in placement.Entities.Select(e => (e.Entity, e.Box)).Where(e => e.Entity.Parent is not null))
            {
                var around = clusters[entity.Parent!];
                if (entity.Border is not { } side)
                {
                    Assert.True(Contains(around with { Y = around.Y + 20, Height = around.Height - 20 }, box), $"{seed}: {entity.Id} is not inside");
                    continue;
                }

                var (x, y) = (box.X + 6, box.Y + 6);
                var (line, at, along, low, high) = direction == "LeftToRight"
                    ? (side == BorderSide.In ? around.X : around.Right, x, y, around.Y, around.Bottom)
                    : (side == BorderSide.In ? around.Y : around.Bottom, y, x, around.X, around.Right);
                Assert.True(Math.Abs(line - at) < 1e-6 && along > low + 5 && along < high - 5, $"{seed}: {entity.Id} is not on the border");
                var name = placement.Entities.Single(e => e.Entity == entity).Name!.Value;
                Assert.Equal(isAtRight ? box.Right + 2 : x, isAtRight ? name.X : name.X + (name.Width / 2), 6);
                Assert.True(name.Bottom == box.Y - (isAtRight ? 0 : 12) || name.Y == box.Bottom, $"{seed}: the name of {entity.Id} is not beside it");
                Assert.True(direction == "LeftToRight" || name.Y > box.Y == (side == BorderSide.Out), $"{seed}: the name of {entity.Id} is inside");
            }

            foreach (var (index, a) in placement.Entities.Index())
            {
                var other = placement.Entities.Skip(index + 1).FirstOrDefault(b => Overlap(a.Box, b.Box));
                Assert.True(other is null, $"{seed}: {a.Entity.Id} is on {other?.Entity.Id}");
            }

            foreach (var link in placement.Links)
            {
                foreach (var (end, point) in new[] { (link.Link.From, link.Route[0]), (link.Link.To, link.Route[^1]) })
                {
                    Assert.True(end is not SvekEntity || OnBorder(BoxOf(placement, end.Id), point), $"{seed}: {link.Link.Id} does not end at {end.Id}");
                }
            }

            Assert.Empty(lineType == "Curve" ? [] : FaultsAtBorders(placement, diagram.RankDir).Select(f => $"{seed}: {f}"));
        }
    }

    /// <summary>
    ///     Validates the ranks around a border: what leads to an input is before its cluster, what an output leads to is
    ///     after it, and a cluster with nothing but an input has its size below it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_LinksThroughABorder_KeepTheirDirection()
    {
        // Arrange
        var package = new SvekCluster("P") { Image = new TestClusterImage(20, 10, 0) };
        var small = new SvekCluster("Q") { Image = new TestClusterImage(20, 10, 90) };
        var (before, inside, after) = (Entity("before"), Entity("inside", parent: package), Entity("after"));
        var (input, output, only) = (PortOf("in", BorderSide.In, package), PortOf("out", BorderSide.Out, package), PortOf("only", BorderSide.In, small));

        // (the links name the entities in the wrong order for the ranks)
        var diagram = new SvekDiagram
        {
            Entities = [after, output, inside, input, before, only],
            Clusters = [package, small],
            Links =
            [
                new SvekLink("a", input, before), new SvekLink("b", inside, input) { Direction = LinkDirection.Right }, new SvekLink("c", output, inside),
                new SvekLink("d", after, output) { Length = 1 }, new SvekLink("e", after, only),
            ],
        };

        // Act
        var placement = Place(diagram);

        // Assert
        var tops = new[] { "before", "in", "inside", "out", "after", "only" }.Select(id => BoxOf(placement, id).Y).ToList();
        Assert.Equal(tops.Order(), tops);
        var box = placement.Clusters.Single(c => c.Cluster == small).Box;
        Assert.True(box is { Width: >= 90, Height: >= 38 }, $"{box}");
    }

    /// <summary>
    ///     Validates that clusters that begin in one rank share the room for their headers: each is as high as it is alone.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_ClustersWithInputsInOneRank_ShareTheirHeaderBand()
    {
        // Arrange
        var clusters = Enumerable.Range(0, 6).Select(k => new SvekCluster("P" + k) { Image = new TestClusterImage(20 + k, 10, 0) }).ToList();
        var ports = clusters.Select(c => PortOf("in " + c.Id, BorderSide.In, c)).ToList();

        // Act
        var all = Place(new SvekDiagram { Entities = ports, Clusters = clusters });
        var alone = Place(new SvekDiagram { Entities = [ports[5]], Clusters = [clusters[5]] });

        // Assert
        Assert.All(all.Clusters, c => Assert.Equal(alone.Clusters[0].Box.Height, c.Box.Height, 6));
    }

    /// <summary>
    ///     Validates that thousands of entities on the borders of a cluster, and in it, need little work: the time grows
    ///     with the work, and a refusal of the drawing for its size must not take long.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_ThousandsOfEntitiesOnABorder_NeedLittleWork()
    {
        // Arrange
        var package = new SvekCluster("P") { Image = new TestClusterImage(20, 10, 0) };
        var entities = Enumerable.Range(0, 1800).Select(k => k % 3 == 2 ? Entity("E" + k, parent: package) : PortOf("p" + k, (BorderSide)(k % 3), package)).ToList();

        // Act
        var placement = SvekLayout.Run(new SvekDiagram { Entities = entities, Clusters = [package] }, Context(new PlantUmlLimits { MaxLayoutWork = 2_000_000 }));

        // Assert
        var box = placement.Clusters[0].Box;
        Assert.All(placement.Entities.Where(e => e.Entity.Border is not null), e => Assert.Equal(e.Entity.Border == BorderSide.In ? box.Y : box.Bottom, e.Box.Y + 6, 6));
        Assert.Equal(600, placement.Entities.Where(e => e.Entity.Border == BorderSide.Out).Select(e => e.Box.X).Distinct().Count());
    }

    /// <summary>
    ///     Validates that no two links cross between the outputs of a cluster and the inputs of the next one, whatever
    ///     output is linked to whatever input.
    /// </summary>
    /// <param name="count">The number of entities on each side.</param>
    /// <param name="direction">The rank direction.</param>
    [Theory]
    [InlineData(2, "TopToBottom")]
    [InlineData(3, "TopToBottom")]
    [InlineData(4, "TopToBottom")]
    [InlineData(4, "LeftToRight")]
    [InlineData(250, "TopToBottom")]
    public void PlantUmlSvekLayout_Run_LinksBetweenTwoBorders_DoNotCross(int count, string direction)
    {
        var some = Enumerable.Range(0, count).ToList();
        foreach (var order in count > 4 ? [some.OrderBy(k => k * 97 % count).ToList()] : Orders(some))
        {
            // Arrange
            var (above, below) = (new SvekCluster("A") { Image = new TestClusterImage(20, 10, 0) }, new SvekCluster("B") { Image = new TestClusterImage(20, 10, 0) });
            var (outputs, inputs) = (some.ConvertAll(k => PortOf("o" + k, BorderSide.Out, above)), some.ConvertAll(k => PortOf("i" + k, BorderSide.In, below)));

            // Act
            var placement = Place(new SvekDiagram
            {
                Entities = [.. outputs, .. inputs],
                Clusters = [above, below],
                Links = some.ConvertAll(k => new SvekLink("l" + k, outputs[k], inputs[order[k]])),
                RankDir = Enum.Parse<SvekRankDir>(direction),
            });

            // Assert: the links leave and arrive in one order, and do not cross on their way
            double Across(SvekPoint p) => direction == "LeftToRight" ? p.Y : p.X;
            var routes = placement.Links.Select(l => l.Route).OrderBy(r => Across(r[0])).ToList();
            foreach (var (left, right) in routes.Zip(routes.Skip(1)))
            {
                Assert.True(left.Count == right.Count && left.Zip(right).All(p => Across(p.First) < Across(p.Second)), $"two links cross with the order {string.Join(' ', order)}");
            }
        }

        static IEnumerable<List<int>> Orders(List<int> rest) =>
            rest.Count == 0 ? [[]] : rest.SelectMany(k => Orders(rest.Where(other => other != k).ToList()), (k, order) => order.Prepend(k).ToList());
    }

    /// <summary>
    ///     Validates that a cluster that is linked from one in a ring of links comes after it: the ring is broken where it
    ///     is, and not at the link that only leads away from it.
    /// </summary>
    /// <param name="ringFirst">Whether the links of the ring come first.</param>
    /// <param name="outsideFirst">Whether the entity outside the clusters comes first.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PlantUmlSvekLayout_Run_LinkOutOfARingThroughBorders_LeadsDown(bool ringFirst, bool outsideFirst)
    {
        // Arrange: C to the input of A, an output of A back to C, and the other output to B
        var (a, b) = (new SvekCluster("A") { Image = new TestClusterImage(20, 10, 0) }, new SvekCluster("B") { Image = new TestClusterImage(20, 10, 0) });
        var (input, output, back, other, c) = (PortOf("in", BorderSide.In, a), PortOf("out", BorderSide.Out, a), PortOf("back", BorderSide.Out, a), PortOf("other", BorderSide.In, b), Entity("C"));
        SvekLink[] ring = [new("in", c, input), new("back", back, c)];
        SvekLink away = new("away", output, other);

        // Act
        var placement = Place(new SvekDiagram
        {
            Entities = outsideFirst ? [c, input, output, back, other] : [input, output, back, other, c],
            Clusters = [a, b],
            Links = ringFirst ? [.. ring, away] : [away, .. ring],
        });

        // Assert
        Assert.True(BoxOf(placement, "out").Bottom < BoxOf(placement, "other").Y);
        Assert.True(BoxOf(placement, "in").Bottom < BoxOf(placement, "out").Y);
    }

    /// <summary>
    ///     Validates that links that lead through nested borders and between several clusters cross seldom.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_GeneratedBorders_LinksCrossSeldom()
    {
        // Arrange / Act
        var crossings = Enumerable.Range(0, 20).Sum(seed => CrossingsOf(Place(ThroughBorders(new Random(seed)))));

        // Assert
        Assert.InRange(crossings, 0, 200);
    }

    /// <summary>
    ///     Builds a generated diagram of clusters whose entities are linked from the inputs through to the outputs, and
    ///     from there to the inputs of another cluster.
    /// </summary>
    /// <param name="random">The source of the choices.</param>
    /// <returns>The diagram.</returns>
    private static SvekDiagram ThroughBorders(Random random)
    {
        var (entities, clusters, links) = (new List<SvekEntity>(), new List<SvekCluster>(), new List<SvekLink>());
        void Link(SvekEntity from, SvekEntity to) => links.Add(new SvekLink("l" + links.Count, from, to));
        for (var c = 0; c < 4; c++)
        {
            var cluster = new SvekCluster("C" + c) { Image = new TestClusterImage(20, 10, 0) };
            clusters.Add(cluster);
            var inside = Enumerable.Range(0, 3).Select(k => Entity($"E{c}.{k}", parent: cluster)).ToList();
            var inputs = Enumerable.Range(0, 4).Select(k => PortOf($"i{c}.{k}", BorderSide.In, cluster)).ToList();
            var outputs = Enumerable.Range(0, 4).Select(k => PortOf($"o{c}.{k}", BorderSide.Out, cluster)).ToList();
            foreach (var input in inputs)
            {
                Link(input, inside[random.Next(3)]);
                if (c > 0)
                {
                    Link(entities.Where(e => e.Border == BorderSide.Out).ElementAt(random.Next(4 * c)), input);
                }
            }

            outputs.ForEach(output => Link(inside[random.Next(3)], output));
            entities.AddRange([.. inside, .. inputs, .. outputs]);
        }

        return new SvekDiagram { Entities = entities, Clusters = clusters, Links = links };
    }

    /// <summary>
    ///     Counts the crossings of the links of a placement.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <returns>The number of pairs of lines of two links that cross.</returns>
    private static int CrossingsOf(SvekPlacement placement)
    {
        var routes = placement.Links.Select(l => l.Route.Zip(l.Route.Skip(1)).ToList()).ToList();
        static double Side((SvekPoint A, SvekPoint B) line, SvekPoint p) =>
            ((line.B.X - line.A.X) * (p.Y - line.A.Y)) - ((line.B.Y - line.A.Y) * (p.X - line.A.X));
        static bool Cross((SvekPoint A, SvekPoint B) a, (SvekPoint A, SvekPoint B) b) => Side(a, b.A) * Side(a, b.B) < 0 && Side(b, a.A) * Side(b, a.B) < 0;
        return routes.Index().Sum(r => routes.Skip(r.Index + 1).Sum(other => r.Item.Sum(a => other.Count(b => Cross(a, b)))));
    }

    /// <summary>
    ///     Validates that a link between two inputs goes around the name of the input between them.
    /// </summary>
    /// <param name="direction">The rank direction.</param>
    [Theory]
    [InlineData("TopToBottom")]
    [InlineData("LeftToRight")]
    public void PlantUmlSvekLayout_Run_LinkAlongABorder_KeepsClearOfTheNameBetween(string direction)
    {
        // Arrange
        var cluster = new SvekCluster("A") { Image = new TestClusterImage(20, 10, 0) };
        var inputs = new[] { "one", "between", "three" }.Select(id => PortOf(id, BorderSide.In, cluster)).ToList();

        // Act
        var placement = Place(new SvekDiagram
        {
            Entities = inputs,
            Clusters = [cluster],
            Links = [new SvekLink("l", inputs[0], inputs[2])],
            RankDir = Enum.Parse<SvekRankDir>(direction),
        });

        // Assert: the route is the two ends with the control point of the arc between them
        var name = placement.Entities.Single(e => e.Entity == inputs[1]).Name!.Value;
        var route = LinkOf(placement, "l").Route;
        Assert.Equal(3, route.Count);
        for (var t = 0.0; t <= 1; t += 0.01)
        {
            double At(Func<SvekPoint, double> part) => ((1 - t) * (1 - t) * part(route[0])) + (2 * t * (1 - t) * part(route[1])) + (t * t * part(route[2]));
            Assert.False(SvekGeometry.Contains(ClipShape.Rectangle, name, new SvekPoint(At(p => p.X), At(p => p.Y))), $"the link is on the name at {t:0.00}");
        }
    }

    /// <summary>
    ///     Validates that links without a rank, and their labels, keep clear of the names beside the entities that they
    ///     pass: they are routed when all names have their place.
    /// </summary>
    /// <param name="direction">The rank direction.</param>
    [Theory]
    [InlineData("TopToBottom")]
    [InlineData("LeftToRight")]
    public void PlantUmlSvekLayout_Run_LinksWithoutARank_KeepClearOfNames(string direction)
    {
        var onNames = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            // Arrange: two clusters with entities on their facing borders
            var random = new Random(seed);
            var (above, below) = (new SvekCluster("A") { Image = new TestClusterImage(20, 10, 0) }, new SvekCluster("B") { Image = new TestClusterImage(20, 10, 0) });
            var outputs = Enumerable.Range(0, 3).Select(k => PortOf((k == 1 ? "a longer name " : "o") + k, BorderSide.Out, above)).ToList();
            var inputs = Enumerable.Range(0, 3).Select(k => PortOf((k == 1 ? "another name " : "i") + k, BorderSide.In, below)).ToList();
            var free = Enumerable.Range(0, 2).Select(k => new SvekLink("free" + k, outputs[random.Next(3)], inputs[random.Next(3)]) { NoRank = true, Label = "go" }).ToList();

            // Act
            var placement = Place(new SvekDiagram
            {
                Entities = [.. outputs, .. inputs],
                Clusters = [above, below],
                Links = [new SvekLink("l", outputs[0], inputs[random.Next(3)]), .. free],
                RankDir = Enum.Parse<SvekRankDir>(direction),
            });

            // Assert
            foreach (var link in free.Select(l => LinkOf(placement, l.Id)))
            {
                var names = placement.Entities.Where(e => e.Entity != link.Link.From && e.Entity != link.Link.To).Select(e => e.Name!.Value).ToList();
                var curve = SvekGeometry.Flatten(link.Route, 40);
                onNames += names.Count(n => curve.Exists(p => SvekGeometry.Contains(ClipShape.Rectangle, n, p)) || Overlap(n, link.Label!.Box));
            }
        }

        Assert.Equal(0, onNames);
    }

    /// <summary>
    ///     Validates that an entity with a name beside it, but without a border to stand on, has the name below it, and
    ///     that the drawing has room for the name.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_NameWithoutABorder_IsBelow()
    {
        // Arrange
        var (a, b) = (PortOf("a long name", null, null), Entity("B"));

        // Act
        var placement = Place(new SvekDiagram { Entities = [a, b], Links = [new SvekLink("l", a, b)] });

        // Assert
        var (box, name) = (BoxOf(placement, "a long name"), placement.Entities.Single(e => e.Entity == a).Name!.Value);
        Assert.Equal(box.Bottom, name.Y, 6);
        Assert.True(name.X >= 0 && !Overlap(name, BoxOf(placement, "B")));
        Assert.True(OnBorder(box, LinkOf(placement, "l").Route[0]));
    }

    /// <summary>
    ///     Builds a generated diagram with nested clusters and entities on their borders.
    /// </summary>
    /// <param name="random">The source of the choices.</param>
    /// <param name="direction">The rank direction.</param>
    /// <param name="lineType">The type of the lines.</param>
    /// <returns>The diagram.</returns>
    private static SvekDiagram WithBorders(Random random, SvekRankDir direction, LineType lineType)
    {
        var (entities, clusters, links, notes) = (new List<SvekEntity>(), new List<SvekCluster>(), new List<SvekLink>(), new List<SvekNote>());
        for (var k = 0; k < random.Next(1, 6); k++)
        {
            var parent = clusters.Count > 0 && random.Next(3) > 0 ? clusters[random.Next(clusters.Count)] : null;
            clusters.Add(new SvekCluster("C" + k) { Parent = parent, Image = new TestClusterImage(20, 10, random.Next(150)) });
        }

        for (var k = 0; k < random.Next(3, 16); k++)
        {
            var parent = random.Next(5) == 0 ? null : clusters[random.Next(clusters.Count)];
            entities.Add(parent is null || random.Next(2) == 0
                ? Entity("E" + k, random.Next(20, 120), random.Next(20, 60), parent)
                : PortOf((random.Next(3) == 0 ? "a longer name " : "p") + k, (BorderSide)random.Next(2), parent));
        }

        for (var k = 0; k < random.Next(20); k++)
        {
            SvekNode End() => random.Next(8) == 0 ? clusters[random.Next(clusters.Count)] : entities[random.Next(entities.Count)];
            links.Add(new SvekLink("l" + k, End(), End()) { Length = random.Next(1, 4), Direction = (LinkDirection)random.Next(5), Label = random.Next(3) == 0 ? "go" : null });
        }

        if (random.Next(2) == 0)
        {
            notes.Add(new SvekNote("N", "a note") { Target = entities[^1], Parent = entities[^1].Parent, Position = (NotePosition)random.Next(4) });
        }

        return new SvekDiagram { Entities = entities, Clusters = clusters, Links = links, Notes = notes, RankDir = direction, LineType = lineType };
    }

    /// <summary>
    ///     Creates an entity of 12 by 12 with its name beside it.
    /// </summary>
    /// <param name="id">The id and the name.</param>
    /// <param name="side">The side of the cluster it stands on, or null.</param>
    /// <param name="parent">The cluster, or null.</param>
    /// <returns>The entity.</returns>
    private static SvekEntity PortOf(string id, BorderSide? side, SvekCluster? parent) => new(id, new FakeImage(id, 12, 12))
    {
        Parent = parent,
        Border = side,
        Name = new TextLayout().Layout(id, new SceneFont("SansSerif", 14, false, false), SkinTheme.Black, 0, default),
    };

    /// <summary>
    ///     Validates that an inconsistent diagram is refused before the layout.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLayout_Run_InconsistentDiagram_Throws()
    {
        // Act / Assert
        Assert.Throws<ArgumentException>(() => Place(new SvekDiagram { Entities = [Entity("A"), Entity("A")] }));
    }

    /// <summary>
    ///     Validates the located failure of the PlantUML work meter past the limit.
    /// </summary>
    [Fact]
    public void PlantUmlLayoutWorkMeter_PastTheLimit_IsLocated()
    {
        // Arrange
        var meter = new PlantUmlLayoutWorkMeter(10, new PlantUmlLocation(3, 1), CancellationToken.None);

        // Act
        meter.Charge(10);
        var limit = Assert.Throws<PlantUmlException>(() => meter.Charge(1));

        // Assert
        Assert.Equal((PlantUmlDiagnosticCodes.LimitExceeded, 3, 1, 10L), (limit.Code, limit.Line, limit.Column, meter.Used));
        Assert.Equal("the layout needs more than 10 units of work", limit.Message);
        Assert.NotNull(limit.Hint);
    }

    /// <summary>
    ///     A cluster image of the layout tests: a header, a padding, and a minimum width, drawing nothing.
    /// </summary>
    /// <param name="header">The header height.</param>
    /// <param name="padding">The padding.</param>
    /// <param name="minWidth">The minimum width.</param>
    private sealed class TestClusterImage(double header, double padding, double minWidth) : ISvekClusterImage
    {
        /// <inheritdoc/>
        public double HeaderHeight { get; } = header;

        /// <inheritdoc/>
        public double MinWidth { get; } = minWidth;

        /// <inheritdoc/>
        public double Padding { get; } = padding;

        /// <inheritdoc/>
        public IReadOnlyList<SceneItem> Draw(SceneRect box) => [];
    }
}

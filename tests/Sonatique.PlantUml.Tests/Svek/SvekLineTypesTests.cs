using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Tests.Class;
using Sonatique.PlantUml.Tests.Description;
using Sonatique.PlantUml.Tests.State;
using static Sonatique.PlantUml.Tests.Svek.SvekTestHelpers;

namespace Sonatique.PlantUml.Tests.Svek;

/// <summary>
///     Unit tests for the links with corners of <see cref="SvekLayout"/> (<c>skinparam linetype ortho</c> and
///     <c>polyline</c>). PlantUML's built-in layout ignores the line types, so there is no drawing to compare with.
/// </summary>
public class SvekLineTypesTests
{
    /// <summary>
    ///     Validates the values of <c>linetype</c>: the case does not count, the last one wins, and any other value means
    ///     curves, as in PlantUML.
    /// </summary>
    /// <param name="values">The values, in the order of the diagram.</param>
    /// <param name="expected">The type of the lines.</param>
    [Theory]
    [InlineData("ortho", "Ortho")]
    [InlineData("ORTHO", "Ortho")]
    [InlineData("polyline", "Polyline")]
    [InlineData("ortho polyline", "Polyline")]
    [InlineData("ortho spline", "Curve")]
    [InlineData("", "Curve")]
    public void PlantUmlSvekSyntax_ReadLineType_KnownValues(string values, string expected)
    {
        // Act
        var type = SvekSyntax.ReadLineType(values.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(v => new SkinParamEntry("LineType", v)));

        // Assert
        Assert.Equal(expected, type.ToString());
    }

    /// <summary>
    ///     Validates that the three kinds of diagrams with links read the line type, and that the links are curves without it.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLineTypes_Lower_EveryDiagramReadsTheType()
    {
        // Arrange
        const string Ortho = "skinparam linetype ortho\n";

        // Act
        var types = new[]
        {
            ClassTestHelpers.Parse(Ortho + "class A\nA --> B").Lower(Context()),
            DescriptionTestHelpers.Parse(Ortho + "[A]\n[A] --> [B]").Lower(Context()),
            StateTestHelpers.Parse(Ortho + "state A\nA --> B").Lower(Context()),
            ClassTestHelpers.Parse("class A\nA --> B").Lower(Context()),
        }.Select(d => d.LineType);

        // Assert
        Assert.Equal([LineType.Ortho, LineType.Ortho, LineType.Ortho, LineType.Curve], types);
    }

    /// <summary>
    ///     Validates the lines with right angles: they go across or down only, begin and end at the outlines, have a last
    ///     piece that is longer than their decoration, run through no element and not along each other, and keep clear of
    ///     the labels.
    /// </summary>
    /// <param name="body">The lines of a class diagram; <c>@</c> stands for classes with members.</param>
    [Theory]
    [InlineData("A --> B\nA --> C\nA --> D")]
    [InlineData("A --> B\nB --> C\nA --> C\nA ----> D")]
    [InlineData("A *-- B\nA o-- C\nB <|-- D\nC <|.. D\nE --> D")]
    [InlineData("A \"1\" *-- \"0..*\" B : has\nA --> C : uses\nB \"many\" --> C : needs\nA --> D")]
    [InlineData("A -> B\nA -> B : x\nA -> B\nB -> C\nA -> C : round\nA -> C")]
    [InlineData("A --> A\nA --> A : again\nA -> B\nB \"1\" --> \"2\" B\nB --> C")]
    [InlineData("package P {\nclass A\nclass B\nA --> B\n}\nC --> A\nC --> P\nP --> D\nP --> P")]
    [InlineData("package P {\npackage Q {\nclass A\nclass B\nclass C\nA -> B\nB -> C\nA -> C : over\n}\n}\nD --> P\nC --> E")]
    [InlineData("note \"n\" as N\nN .. A\nN .. B\nA --> B\nnote left of A : x\nnote right of A : y\nA --> C")]
    [InlineData("diamond A\ncircle B\nclass C\nA --> B\nA --> C\nB --> C\nC --> A")]
    [InlineData("class A {\na\nb\nc\nd\n}\nA --> B\nC --> B\nA -> C\nC --> D\nA --> D\nclass E\nclass F\nclass G")]
    [InlineData("A --> A\nA --> A : again\nA --> A\nA --> A")]
    [InlineData("class A\ndiamond D\ninterface B\nA --|> D\nA -- D\nD <-- A : text\nB \"1\" ---> D : text")]
    [InlineData("skinparam ranksep 3\npackage P {\nclass E\n}\nB --> P\nA -left-> P\nC <|-- D\nC -- A\nA --> B\nA ..> E")]
    [InlineData("A [key] --> B\nC --> [no] B\nA [k] --> [n] D\nA [first] -> E")]
    [InlineData("A [key] --> \"1\" B\nA [k] --> \"0..*\" B : x\nA --> A")]
    [InlineData("A --> B\nB --> C\nA -[norank]-> C : far\nC -[norank]-> A\nD -[norank]-> B")]
    [InlineData("package P {\nclass D\nclass E\nD --> E\n}\nA --> B\nB --> C\nA -[norank]-> E\nC -[norank]-> P\nP -[norank]-> A")]
    [InlineData("@A::a --> B::a\nA::b --> B::b\nA::c --> C\nB::b --> C\nD --> A::b")]
    [InlineData("@A::a -> B::a\nA::b -> B::b\nB -> A::c\nB::a --> C : x")]
    [InlineData("@A::a --> A::c\nA::b --> C\nC --> B::a\nA::c -[norank]-> B::b : far")]
    [InlineData("@A::a [key] --> B::b\nB::a --> [k] C\nA --> C")]
    [InlineData("@A::a --> A\nA::a --> A")]
    [InlineData("@A --> A::c\nA --> A::c : again\nB --> A")]
    [InlineData("A -- B\n(A, B) .. C\nD -- B\n(D, B) .. E")]
    [InlineData("A - B\n(A, B) .. C\nB -- D\nD --> C")]
    [InlineData("@A::a - B\n(A, B) .. C")]
    [InlineData("@A::b - B::a\n(A, B) .. C\nA::c --> C")]
    [InlineData("A }o--|{ B\nA <||-- C\nB #--* D\nC 0--^ D\nA <<--|> D")]
    [InlineData("A --0-- B\nA --(0- C\nB --0)- D\nA -(0)- E\nC --> D : x")]
    [InlineData("A /+one --> /-many B\nA \"1\" /role --> \"0..*\" /item C\nB --> C")]
    [InlineData("A --> B\nnote on link : one\nA --> C\nnote left on link\ntwo\nlines\nend note\nB --> C\nnote left of B : n")]
    [InlineData("A -> B\nA -> B : x\nnote left of A : one\nnote top of A : two\nB -> C\nA -> C")]
    public void PlantUmlSvekLineTypes_Ortho_RightAnglesClearOfElements(string body)
    {
        foreach (var direction in new[] { "top to bottom direction\n", "left to right direction\n" })
        {
            // Act
            var placement = Place(ClassTestHelpers.Parse("skinparam linetype ortho\n" + direction + WithRows(body)).Lower(Context()));

            // Assert
            Assert.All(placement.Links, link => Assert.All(link.Route.Skip(1).Zip(link.Route), p => Assert.True(Math.Abs(p.First.X - p.Second.X) < 0.01 || Math.Abs(p.First.Y - p.Second.Y) < 0.01)));
            Assert.Empty(Faults(placement));
        }
    }

    /// <summary>
    ///     Validates the lines with straight pieces: they are drawn without curves, begin and end at the outlines, have a
    ///     last piece that is longer than their decoration, do not run along each other, and have their label beside them.
    /// </summary>
    /// <param name="body">The lines of a class diagram; <c>@</c> stands for classes with members.</param>
    [Theory]
    [InlineData("A --> B\nA --> C\nB --> D\nA --> D\nC <|-- D")]
    [InlineData("A -> B\nA -> B : x\nB -> C\nA -> C : round")]
    [InlineData("package P {\nclass A\nclass B\nA --> B\n}\nC --> A\nC --> P\nB --> B : again")]
    [InlineData("class A {\na\nb\nc\nd\n}\nA -> B\nB --> C\nB <|-- D\nA --> D")]
    [InlineData("Client --> Server : asks\nServer --> Server : retries\nServer --> Store : saves\nnote right of Server : one")]
    [InlineData("A --> A\nA --> A : again\nA --> A\nA --> A")]
    [InlineData("diamond D\nA --> D\nA --> D\nD --> B : yes\nD --> B : no")]
    [InlineData("package P {\nclass A\n}\nA -> B\nA -> B\nB --> C")]
    [InlineData("A [key] --> B\nC --> [no] B\nA [first] -> E")]
    [InlineData("A --> B\nB --> C\nA -[norank]-> C : far\nD -[norank]-> B")]
    [InlineData("@A::a --> B::a\nA::b --> B::b\nA::c --> C\nD --> A::b")]
    [InlineData("@A::a --> B::a\nA::a --> B::a\nA::c -> C")]
    [InlineData("A -- B\n(A, B) .. C\nA --(0- D\nA }o--|{ D")]
    [InlineData("@A::a - B\n(A, B) .. C")]
    [InlineData("@A::b - B::a\n(A, B) .. C\nA::c --> C")]
    [InlineData("A /+one --> /-many B\nnote on link : one\nA --> C\nnote left of A : n")]
    public void PlantUmlSvekLineTypes_Polyline_StraightPieces(string body)
    {
        foreach (var direction in new[] { "top to bottom direction\n", "left to right direction\n" })
        {
            // Arrange
            var diagram = ClassTestHelpers.Parse("skinparam linetype polyline\n" + direction + WithRows(body)).Lower(Context());

            // Act
            var placement = Place(diagram);

            // Assert
            Assert.Empty(Faults(placement));
            var lines = SvekRenderer.Render(diagram, placement).Items.OfType<ScenePath>().Where(p => p.Role == "link").ToList();
            Assert.Equal(placement.Links.Count, lines.Count);
            Assert.DoesNotContain(lines.SelectMany(l => l.Segments), s => s.Kind is not (SceneSegmentKind.MoveTo or SceneSegmentKind.LineTo));
        }
    }

    /// <summary>
    ///     Validates the lines with corners at entities on a border: they go straight out of them on the right side, round
    ///     the cluster when they have to, and not over a name, with both types and in both directions.
    /// </summary>
    /// <param name="body">The lines of a component diagram, of a class diagram, or of a state diagram.</param>
    [Theory]
    [InlineData("[A]\ncomponent C {\nportin \"in data\" as p\n[X]\nportout \"out data\" as q\n}\nA --> p\np --> X\nX --> q\nq --> [B]")]
    [InlineData("component C {\n[X]\nportout first\nportout second\n}\ncomponent D {\nportin one\nportin two\n[Y]\n}\nX --> first\nX --> second\nfirst --> one\nsecond --> two\none --> Y\ntwo --> Y")]
    [InlineData("[A]\ncomponent C {\nportin p\n[X]\nportout q\n}\nA --> p\np --> X\nX --> q\nq --> A\nq --> p : back")]
    [InlineData("component C {\nportin p\nportin r\n[X]\n}\n[A]\nA --> p\nA --> p\np - r\nr --> X : in\np -[norank]-> A\np --> p")]
    [InlineData("component C {\ncomponent I {\nportin \"inner in\" as i\n[X]\nportout o\n}\nportin p\nportout q\n}\np --> i\ni --> X\nX --> o\no --> q\n[A] --> p\nq --> [B]\nB --> i")]
    [InlineData("allowmixing\nclass K {\nx\ny\n}\nnode N {\nport p\nportout q\nclass L {\nz\n}\n}\nK::x --> p\np --> L::z\nK::y --> q\nL::z --> q\nq --> K::x")]
    [InlineData("allowmixing\nclass K {\nx\n}\nnode N {\nport p\nclass M\n}\nnote right of K::x\nn\nend note\nK \"1\" --> \"0..*\" p : uses\nK [key] --> p\nK - M\n(K, M) .. p")]
    [InlineData("component C {\nportin p\nportout q\n}\np --> q : go\nq --> p : a longer label\np --> q")]
    [InlineData("component C {\nportout p\nportin \"very long port name\" as q\nportin r\n[X]\n[Y]\n[Z]\n}\np --> X\nq --> X\nr --> Z\nq --> [B]\nr --> [B]")]
    [InlineData("component C {\nport request as p\nport \"a long name\" as q\nportout r\n}\ncomponent D {\nport s\nportout data as t\nportout in as u\nportout \"a long name\" as v\nnode N\n}\np --> s\ns -- N\nN --> t\nt -- p\nu -> \"0..*\" p\nv -> r")]
    [InlineData("state S {\nstate \"enter\" as e <<entryPoint>>\nstate x <<exitPoint>>\nstate i <<inputPin>>\nstate a\ne --> a\ni --> a\na --> x : done\n}\n[*] --> e\nx --> T\nT --> i\nT --> e : again")]
    public void PlantUmlSvekLineTypes_EntitiesOnBorders_LinesGoStraightOut(string body)
    {
        foreach (var (type, direction) in new[] { "ortho", "polyline" }.SelectMany(t => new[] { SvekRankDir.TopToBottom, SvekRankDir.LeftToRight }, (t, d) => (t, d)))
        {
            // Arrange
            var text = $"skinparam linetype {type}\n{(direction == SvekRankDir.LeftToRight ? "left to right direction\n" : string.Empty)}{body}";

            // Act
            var placement = Place(body.StartsWith("state", StringComparison.Ordinal) ? StateTestHelpers.Parse(text).Lower(Context())
                : body.StartsWith("allow", StringComparison.Ordinal) ? ClassTestHelpers.Parse(text).Lower(Context())
                : DescriptionTestHelpers.Parse(text).Lower(Context()));

            // Assert
            Assert.Empty(FaultsAtBorders(placement, direction).Concat(type == "ortho" ? Crossings(placement) : []).Select(f => $"{type} {direction}: {f}"));
        }
    }

    /// <summary>
    ///     Validates that a side with many ports is not too wide for a picture because of the room for their names.
    /// </summary>
    /// <param name="links">What is written for each port.</param>
    [Theory]
    [InlineData("")]
    [InlineData("A --> p{0}")]
    public void PlantUmlSvekLineTypes_ManyEntitiesOnOneBorder_AreDrawn(string links)
    {
        foreach (var (type, direction) in new[] { "ortho", "polyline" }.SelectMany(t => new[] { SvekRankDir.TopToBottom, SvekRankDir.LeftToRight }, (t, d) => (t, d)))
        {
            // Arrange
            string Each(string line) => string.Join('\n', Enumerable.Range(0, 100).Select(i => line.Replace("{0}", $"{i}", StringComparison.Ordinal)));
            var text = $"skinparam linetype {type}\n{(direction == SvekRankDir.LeftToRight ? "left to right direction\n" : string.Empty)}component C {{\n{Each("port p{0}")}\n}}\n{Each(links)}";

            // Act
            var placement = Place(DescriptionTestHelpers.Parse(text).Lower(Context()));

            // Assert
            Assert.InRange(Math.Max(placement.Width, placement.Height), 0, 8192);
            Assert.Empty(FaultsAtBorders(placement, direction));
        }
    }

    /// <summary>
    ///     Validates that the sign in the middle of a link with corners is on one of its pieces, and not on a corner.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLineTypes_MiddleSign_IsOnThePieces()
    {
        // Arrange
        List<SvekPoint> route = [new(0, 0), new(0, 30), new(100, 30), new(100, 40), new(104, 40)];

        // Act
        var signs = SvekGeometry.MiddleSign(LinkMiddle.Circle, route, LineType.Ortho).SelectMany(p => p.Segments).ToList();
        var shortSigns = SvekGeometry.MiddleSign(LinkMiddle.Circle, route[2..], LineType.Ortho).SelectMany(p => p.Segments).ToList();

        // Assert
        Assert.Equal((50, 30), Middle(signs));
        Assert.Equal((100, 35), Middle(shortSigns));
        static (double, double) Middle(List<SceneSegment> segments)
        {
            var drawn = segments.Where(s => s.Kind != SceneSegmentKind.Close).ToList();
            return (Math.Round((drawn.Min(s => s.X) + drawn.Max(s => s.X)) / 2, 6), Math.Round((drawn.Min(s => s.Y) + drawn.Max(s => s.Y)) / 2, 6));
        }
    }

    /// <summary>
    ///     Validates generated diagrams with links in every direction, labels, cardinalities, frames and loops: a line with
    ///     right angles never runs through an element, and one with straight pieces not more often than the curves.
    /// </summary>
    /// <param name="isRich">
    ///     Whether the links also have qualifiers, end at rows of members, have no rank, and have notes and points on them.
    /// </param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PlantUmlSvekLineTypes_GeneratedDiagrams_NotMoreCrossingsThanCurves(bool isRich)
    {
        // Arrange
        var random = new Random(3);
        string Pick(params string[] values) => values[random.Next(values.Length)];
        var crossings = new Dictionary<LineType, int> { [LineType.Curve] = 0, [LineType.Polyline] = 0, [LineType.Ortho] = 0 };
        for (var k = 0; k < 60; k++)
        {
            var count = random.Next(3, 14);
            var frame = random.Next(count);
            var elements = Enumerable.Range(0, count).Select(i => (i == frame ? "package P {\n" : string.Empty) + Pick("class", "interface", "class", isRich ? "class" : "diamond") + " N" + i + (isRich ? " {\na\nb\n}" : string.Empty));
            string End() => $"N{random.Next(count)}" + Pick("::a", "::b", string.Empty, " [key]");
            string RichLink()
            {
                var (from, to) = (End(), End().Split(' '));
                var link = $"{from} {Pick("-->", "->", "*--", "-up->", "-left-", "-[norank]->")}{(to.Length > 1 ? " " + to[1] : Pick(" \"0..*\"", string.Empty, string.Empty))} {to[0]}{Pick(" : label", " : a longer label", string.Empty, "\nnote on link : on it")}";
                var (first, second) = (from.Split(':', ' ')[0], to[0].Split(':')[0]);
                return first == second || random.Next(6) > 0 ? link : $"{link}\n({first}, {second}) .. N{random.Next(count)}";
            }

            var links = Enumerable.Range(0, count + random.Next(count)).Select(_ => isRich ? RichLink() :
                $"N{random.Next(count)} {Pick("\"1\" ", string.Empty, string.Empty)}{Pick("-->", "->", "*--", "-up->", "-left-", "<|---")}{Pick(" \"0..*\"", string.Empty, string.Empty)} N{random.Next(count)}{Pick(" : label", " : a longer label", string.Empty, string.Empty)}");
            var body = Pick("left to right direction\n", string.Empty, string.Empty) + string.Join('\n', elements) + "\n}\n" + string.Join('\n', links);

            // Act
            foreach (var type in crossings.Keys)
            {
                crossings[type] += Crossings(Place(ClassTestHelpers.Parse($"skinparam linetype {type}\n{body}").Lower(Context()))).Count();
            }
        }

        // Assert
        Assert.Equal(0, crossings[LineType.Ortho]);
        Assert.InRange(crossings[LineType.Polyline], 0, crossings[LineType.Curve]);
    }

    /// <summary>
    ///     Validates that the further lines of a link with more colors follow the corners of the first, and that a link
    ///     from a frame to itself has a visible loop.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLineTypes_ColorsAndFrames_KeepTheCorners()
    {
        // Arrange
        var diagram = ClassTestHelpers.Parse("skinparam linetype ortho\nclass A\nclass B\nclass C\nA --> C\nA -[#red;#blue]-> B").Lower(Context());

        // Act
        var colors = SvekRenderer.Render(diagram, Place(diagram));
        var frame = Place(ClassTestHelpers.Parse("skinparam linetype ortho\npackage P {\nclass A\nclass B\nA --> B\n}\nP --> P").Lower(Context()));

        // Assert
        Assert.All(colors.Items.OfType<ScenePath>().Where(p => p.Role == "link"), p => Assert.DoesNotContain(p.Segments, s => s.Kind is not (SceneSegmentKind.MoveTo or SceneSegmentKind.LineTo)));
        var loop = frame.Links.Single(l => l.Link.From == l.Link.To).Route;
        Assert.Equal(4, loop.Count);
        Assert.True(loop[1].X - loop[0].X >= 18 && loop[2].Y - loop[1].Y >= 16);
    }

    /// <summary>
    ///     Validates that five hundred links with corners between the same elements and across a large diagram fit in the
    ///     default limits, and that the work meter still stops a layout.
    /// </summary>
    [Fact]
    public void PlantUmlSvekLineTypes_ManyLinks_WithinTheLimits()
    {
        // Arrange
        var random = new Random(1);
        var parallel = string.Join('\n', Enumerable.Repeat("A -> B\nA --> C", 250));
        var wide = string.Join('\n', Enumerable.Range(0, 500).Select(_ => $"N{random.Next(200)} --> N{random.Next(200)}"));

        // Act
        var first = Place(ClassTestHelpers.Parse("skinparam linetype ortho\nclass A\n" + parallel).Lower(Context()));
        var second = Place(ClassTestHelpers.Parse("skinparam linetype ortho\nclass N1\n" + wide).Lower(Context()));
        var stopped = Assert.Throws<PlantUmlException>(() =>
            SvekLayout.Run(ClassTestHelpers.Parse("skinparam linetype ortho\nclass A\n" + parallel).Lower(Context()), Context(new PlantUmlLimits { MaxLayoutWork = 20_000 })));

        // Assert
        Assert.Equal((500, 500), (first.Links.Count, second.Links.Count));
        Assert.Empty(Crossings(first).Concat(Crossings(second)));
        Assert.Equal(PlantUmlDiagnosticCodes.LimitExceeded, stopped.Code);
    }

    /// <summary>
    ///     Finds what is wrong with the drawn lines of a placement.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <returns>A description of each fault.</returns>
    private static IEnumerable<string> Faults(SvekPlacement placement)
    {
        var drawn = placement.Links.Where(l => l.Drawn).ToList();
        foreach (var link in drawn)
        {
            var name = $"{link.Link.From.Id} to {link.Link.To.Id}";
            foreach (var (node, decor, end, next, qualifier, row) in new[]
            {
                (link.Link.From, link.Link.TailDecor, link.Route[0], link.Route[1], link.TailQualifier, link.Link.FromRow),
                (link.Link.To, link.Link.HeadDecor, link.Route[^1], link.Route[^2], link.HeadQualifier, link.Link.ToRow),
            })
            {
                if (node is SvekEntity entity && !(qualifier is { Box: var box } ? OnBorder(box, end, 0.6) : row is { } r ? IsInFrontOf(r, BoxOf(placement, entity.Id), end) : IsOnOutline(entity, BoxOf(placement, entity.Id), end)))
                {
                    yield return $"{name} does not end at {entity.Id}";
                }

                if (decor != LinkDecor.None && Math.Abs(end.X - next.X) + Math.Abs(end.Y - next.Y) < 9)
                {
                    yield return $"{name} has a corner under its {decor}";
                }
            }

            var texts = placement.Links.SelectMany(l => new[] { l.Label, l.TailQualifier, l.HeadQualifier }).Concat([link.TailLabel, link.HeadLabel, link.TailRole, link.HeadRole]).OfType<PlacedLabel>();
            foreach (var label in texts.Select(t => t.Box).Concat(placement.Notes.Where(n => n.Note.Link is not null).Select(n => n.Box)))
            {
                if (link.LineType == LineType.Ortho && Samples(link).Any(p => IsInside(label, p)))
                {
                    yield return $"{name} runs through a label";
                }
            }

            if (link.Link.From != link.Link.To && link.Label is { Box: var own } && !Samples(link).Any(p => IsInside(new SceneRect(own.X - 12, own.Y - 12, own.Width + 24, own.Height + 24), p)))
            {
                yield return $"{name} is far from its label";
            }

            // (polylines to other elements can meet at the middle of an element)
            foreach (var other in drawn.Where(o => o != link && (link.LineType == LineType.Ortho || new[] { o.Link.From, o.Link.To }.ToHashSet().SetEquals([link.Link.From, link.Link.To]))))
            {
                var ends = new[] { link.Route[0], link.Route[^1] }.SelectMany(p => new[] { other.Route[0], other.Route[^1] }, (p, q) => Math.Max(Math.Abs(p.X - q.X), Math.Abs(p.Y - q.Y)));
                if (link.Link.From == link.Link.To && other.Link.From == link.Link.From && other.Link.To == link.Link.To && ends.Min() < 5)
                {
                    yield return $"two loops at {link.Link.From.Id} end at one place";
                }

                // (more than a crossing, which has a few common points)
                if (Samples(link).Count(p => Samples(other).Any(q => Math.Abs(p.X - q.X) < 1.5 && Math.Abs(p.Y - q.Y) < 1.5)) > 6)
                {
                    yield return $"{name} lies on {other.Link.From.Id} to {other.Link.To.Id}";
                }
            }
        }

        foreach (var crossing in placement.Links[0].LineType == LineType.Ortho ? Crossings(placement) : [])
        {
            yield return crossing;
        }
    }

    /// <summary>
    ///     Decides whether a point is at a side of an entity, in front of a row of it.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="box">The box of the entity.</param>
    /// <param name="p">The point.</param>
    /// <returns>True when it is.</returns>
    private static bool IsInFrontOf(SceneRect row, SceneRect box, SvekPoint p) => OnBorder(box, p) && p.Y >= box.Y + row.Y && p.Y <= box.Y + row.Bottom;

    /// <summary>
    ///     Adds the classes with members that a text is about.
    /// </summary>
    /// <param name="body">The text; <c>@</c> at its start stands for the classes.</param>
    /// <returns>The lines of the class diagram.</returns>
    private static string WithRows(string body) => body.Replace("@", string.Empty, StringComparison.Ordinal) is var links && links.Length < body.Length && body[0] == '@' ? "class A {\na\nb\nc\n}\nclass B {\na\nb\n}\n" + links : body;

    /// <summary>
    ///     Finds the elements and their notes that a line runs through.
    /// </summary>
    /// <param name="placement">The placement.</param>
    /// <returns>A description of each.</returns>
    private static IEnumerable<string> Crossings(SvekPlacement placement) =>
        from link in placement.Links.Where(l => l.Drawn)
        let points = Samples(link).ToList()
        from node in placement.Entities.Select(e => (Node: (SvekNode)e.Entity, e.Box)).Concat(placement.Notes.Where(n => n.Note.Link is null).Select(n => (Node: (SvekNode)n.Note, n.Box)))
        where node.Node != link.Link.From && node.Node != link.Link.To && points.Any(p => IsInside(node.Box, p))
        select $"{link.Link.From.Id} to {link.Link.To.Id} runs through {node.Node.Id}";

    /// <summary>
    ///     Decides whether a point is on the outline of an entity.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <param name="box">Its box.</param>
    /// <param name="p">The point.</param>
    /// <returns>True when it is.</returns>
    private static bool IsOnOutline(SvekEntity entity, SceneRect box, SvekPoint p)
    {
        var clip = entity.Image.Clip;
        var outline = new SceneRect(box.X + clip.Box.X, box.Y + clip.Box.Y, clip.Box.Width, clip.Box.Height);
        var (x, y) = ((p.X - outline.X - (outline.Width / 2)) / (outline.Width / 2), (p.Y - outline.Y - (outline.Height / 2)) / (outline.Height / 2));
        return clip.Shape switch
        {
            ClipShape.Ellipse => Math.Abs((x * x) + (y * y) - 1) < 0.01,
            ClipShape.Diamond => Math.Abs(Math.Abs(x) + Math.Abs(y) - 1) < 0.01,
            _ => OnBorder(outline, p),
        };
    }
}

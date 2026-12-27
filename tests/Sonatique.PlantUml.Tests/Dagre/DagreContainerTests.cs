using Sonatique.PlantUml.Dagre;
using Sonatique.PlantUml.Graphlib;
using static Sonatique.PlantUml.Tests.Dagre.DagreTestGraphs;
using InputGraph = Sonatique.PlantUml.Graphlib.Graph<
    Sonatique.PlantUml.Dagre.DagreGraph,
    Sonatique.PlantUml.Dagre.DagreNode,
    Sonatique.PlantUml.Dagre.DagreEdge>;

namespace Sonatique.PlantUml.Tests.Dagre;

/// <summary>
///     Tests of <see cref="DagreLayout"/> on graphs with linked containers: every box lies inside its containers, and
///     nothing overlaps.
/// </summary>
public class DagreContainerTests
{
    /// <summary>
    ///     Validates the smallest known text whose containers changed sides from one rank to the next, so that a rank
    ///     lost four of them and the drawing failed.
    /// </summary>
    [Fact]
    public void DagreContainers_SixLinkedContainers_Drawn()
    {
        // Arrange
        var containers = Enumerable.Range(0, 6).Select(i => $"component C{i} {{\ncomponent i{i}\ncomponent o{i}\n}}\n");
        const string links = "o2 --> i4\no3 --> i0\no0 --> i5\no1 --> i3\no1 --> i5\no5 --> i2\no4 --> i1\no2 --> i4\no1 --> i5\n";

        // Act
        var svg = PlantUmlDiagram.ToSvg($"@startuml\n{string.Concat(containers)}{links}@enduml\n");

        // Assert
        Assert.Contains(">C5<", svg, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates random graphs of containers with two boxes each, one that links leave and one that they enter.
    /// </summary>
    /// <param name="containers">The number of containers.</param>
    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    public void DagreContainers_RandomPairs_InPlace(int containers)
    {
        for (var seed = 0; seed < 50; seed++)
        {
            // Arrange
            var random = new Random(seed);
            var g = Input(new DagreGraph { NodeSep = 35, RankSep = 60, EdgeSep = 10 });
            for (var i = 0; i < containers; i++)
            {
                g.SetNode($"c{i}", new DagreNode());
                g.SetNode($"i{i}", Node(40, 40)).SetParent($"i{i}", $"c{i}");
                g.SetNode($"o{i}", Node(40, 40)).SetParent($"o{i}", $"c{i}");
            }

            for (var i = 0; i < containers * 3 / 2; i++)
            {
                var (from, to) = (random.Next(containers), random.Next(containers));
                if (from != to)
                {
                    g.SetEdge($"o{from}", $"i{to}", new DagreEdge(), $"l{i}");
                }
            }

            // Act
            DagreLayout.Run(g, Meter());

            // Assert
            Assert.True(Fault(g) is null, $"seed {seed}: {Fault(g)}");
        }
    }

    /// <summary>
    ///     Validates random graphs of nested containers with every kind of link.
    /// </summary>
    /// <param name="firstSeed">The first of ten seeds.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(30)]
    public void DagreContainers_RandomNested_InPlace(int firstSeed)
    {
        for (var seed = firstSeed; seed < firstSeed + 10; seed++)
        {
            // Arrange
            var g = RandomNested(new Random(seed), 1);

            // Act
            DagreLayout.Run(g, Meter());

            // Assert
            Assert.True(Fault(g) is null, $"seed {seed}: {Fault(g)}");
        }
    }

    /// <summary>
    ///     Validates one link with a weight that is no binary fraction, and random graphs with such weights: they are
    ///     ranked, and with little work.
    /// </summary>
    [Fact]
    public void DagreContainers_FractionsAsWeights_InPlace()
    {
        // Arrange
        var single = Input().SetNode("a", Node(40, 40)).SetNode("c", new DagreNode()).SetNode("b", Node(40, 40)).SetParent("b", "c").SetNode("d", Node(40, 40));
        single.SetEdge("a", "b", new DagreEdge { Weight = 2.3 }, "1");
        List<InputGraph> graphs = [single, .. Enumerable.Range(0, 10).Select(seed => RandomNested(new Random(seed), 1.1))];

        // Act / Assert
        Assert.All(graphs, g =>
        {
            DagreLayout.Run(g, new TestLayoutWorkMeter(10_000_000, CancellationToken.None));
            Assert.Null(Fault(g));
        });
    }

    /// <summary>
    ///     Validates the smallest known graph where a link into a box outside kept the sides of a container from being
    ///     straight, because a second link crossed the same side.
    /// </summary>
    [Fact]
    public void DagreContainers_TwoLinksAcrossOneSide_InPlace()
    {
        // Arrange
        var g = Input(new DagreGraph { NodeSep = 35, RankSep = 60, EdgeSep = 10 });
        g.SetNode("outer", new DagreNode()).SetNode("a", Node(40, 40)).SetParent("a", "outer");
        g.SetNode("b", Node(40, 40)).SetNode("inner", new DagreNode()).SetParent("inner", "outer");
        g.SetNode("c", Node(40, 40)).SetParent("c", "inner").SetNode("d", Node(40, 40)).SetNode("e", Node(40, 40));
        g.SetEdge("b", "c", new DagreEdge(), "1").SetEdge("d", "b", new DagreEdge(), "2").SetEdge("d", "a", new DagreEdge { Weight = 5 }, "3");
        g.SetEdge("e", "b", new DagreEdge { Weight = 4 }, "4").SetEdge("a", "e", new DagreEdge { Weight = 5 }, "5");

        // Act
        DagreLayout.Run(g, Meter());

        // Assert
        Assert.Null(Fault(g));
    }

    /// <summary>
    ///     Makes a graph of 5 to 40 containers, nested up to four deep, of 1 to 4 boxes each, and some boxes outside.
    ///     The links join boxes and containers (a container by a small box in it, as the diagrams do it); some are
    ///     double, to the box itself, labeled, longer or heavier.
    /// </summary>
    /// <param name="random">The source of the choices.</param>
    /// <param name="weight">The weight of a plain link; a heavier one has four times as much.</param>
    /// <returns>The graph.</returns>
    private static InputGraph RandomNested(Random random, double weight)
    {
        var g = Input(new DagreGraph { RankDir = random.Next(3) == 0 ? "LR" : "TB", NodeSep = 35, RankSep = 60, EdgeSep = 10 });
        var count = random.Next(5, 41);
        var depths = new int[count];
        var ends = new List<string>();
        for (var i = 0; i < count; i++)
        {
            g.SetNode($"c{i}", new DagreNode());
            g.SetNode($"a{i}", Node(1, 1)).SetParent($"a{i}", $"c{i}");
            ends.Add($"a{i}");
            var parent = random.Next(count);
            if (parent < i && depths[parent] < 3)
            {
                depths[i] = depths[parent] + 1;
                g.SetParent($"c{i}", $"c{parent}");
            }

            for (var box = random.Next(1, 5); box > 0; box--)
            {
                g.SetNode($"b{i}-{box}", Node(random.Next(20, 140), random.Next(20, 80))).SetParent($"b{i}-{box}", $"c{i}");
                ends.Add($"b{i}-{box}");
            }
        }

        for (var i = random.Next(6); i > 0; i--)
        {
            g.SetNode($"t{i}", Node(60, 40));
            ends.Add($"t{i}");
        }

        for (var i = random.Next(count / 2, count * 2); i > 0; i--)
        {
            var from = ends[random.Next(ends.Count)];
            var to = random.Next(12) == 0 ? from : ends[random.Next(ends.Count)];
            for (var twin = random.Next(6) == 0 ? 2 : 1; twin > 0; twin--)
            {
                var label = random.Next(4) == 0 ? random.Next(10, 90) : 0;
                g.SetEdge(from, to, new DagreEdge { MinLen = random.Next(6) == 0 ? 2 : 1, Weight = random.Next(6) == 0 ? 4 * weight : weight, Width = label, Height = label > 0 ? 14 : 0 }, $"l{i}-{twin}");
            }
        }

        return g;
    }

    /// <summary>
    ///     Finds a box or container of a graph after its layout that leaves its container or lies on another one.
    /// </summary>
    /// <param name="g">The graph.</param>
    /// <returns>What is wrong, or null.</returns>
    private static string? Fault(InputGraph g)
    {
        var nodes = g.Nodes().Select(v => (V: v, Around: Around(v), Box: Box(g.Node(v)!))).ToList();
        foreach (var a in nodes)
        {
            foreach (var b in nodes)
            {
                var across = Math.Min(a.Box.Right, b.Box.Right) - Math.Max(a.Box.Left, b.Box.Left);
                var down = Math.Min(a.Box.Bottom, b.Box.Bottom) - Math.Max(a.Box.Top, b.Box.Top);
                if (b.Around.Contains(a.V))
                {
                    if (!(across > b.Box.Right - b.Box.Left - 1e-6 && down > b.Box.Bottom - b.Box.Top - 1e-6))
                    {
                        return $"{b.V} leaves {a.V}";
                    }
                }
                else if (a.V != b.V && !a.Around.Contains(b.V) && !(across < 1e-6 || down < 1e-6))
                {
                    return $"{a.V} lies on {b.V}";
                }
            }
        }

        return null;

        List<string> Around(string v)
        {
            var around = new List<string>();
            for (var parent = g.Parent(v); parent is not null; parent = g.Parent(parent))
            {
                around.Add(parent);
            }

            return around;
        }

        static (double Left, double Top, double Right, double Bottom) Box(DagreNode node)
        {
            var (w, h) = (node.Width!.Value / 2, node.Height!.Value / 2);
            return (node.X - w, node.Y - h, node.X + w, node.Y + h);
        }
    }
}

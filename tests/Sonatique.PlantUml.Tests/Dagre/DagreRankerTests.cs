using Sonatique.PlantUml.Dagre;
using Sonatique.PlantUml.Graphlib;
using static Sonatique.PlantUml.Tests.Dagre.DagreTestGraphs;

namespace Sonatique.PlantUml.Tests.Dagre;

/// <summary>
///     Unit tests of <see cref="DagreRanker"/>, with the cases of dagre's <c>network-simplex.test.js</c>,
///     <c>feasible-tree.test.js</c> and <c>rank/util.test.js</c>.
/// </summary>
public class DagreRankerTests
{
    /// <summary>The nodes <c>a</c> to <c>c</c>.</summary>
    private static readonly string[] NodesAToC = ["a", "b", "c"];

    /// <summary>The nodes <c>a</c> to <c>d</c>.</summary>
    private static readonly string[] NodesAToD = ["a", "b", "c", "d"];

    /// <summary>The nodes <c>a</c> to <c>e</c>.</summary>
    private static readonly string[] NodesAToE = ["a", "b", "c", "d", "e"];

    /// <summary>
    ///     Validates the network simplex ranks of small graphs (normalized to start at zero, as dagre's tests do).
    /// </summary>
    /// <param name="paths">The paths of the graph, each a space-separated list of nodes.</param>
    /// <param name="expected">The expected ranks, as <c>node=rank</c> pairs.</param>
    [Theory]
    [InlineData(new[] { "a" }, "a=0")]
    [InlineData(new[] { "a b" }, "a=0 b=1")]
    [InlineData(new[] { "a b d", "a c d" }, "a=0 b=1 c=1 d=2")]
    [InlineData(new[] { "a b c d h", "a e g h", "a f g" }, "a=0 b=1 c=2 d=3 h=4 e=1 f=1 g=2")]
    public void DagreRanker_NetworkSimplex_SmallGraphs_OptimalRanks(string[] paths, string expected)
    {
        // Arrange
        var g = NewLayoutGraph();
        foreach (var nodes in paths.Select(path => path.Split(' ')))
        {
            if (nodes.Length == 1)
            {
                g.SetNode(nodes[0]);
            }

            g.SetPath(nodes);
        }

        // Act
        DagreRanker.NetworkSimplex(g, Meter());
        DagreLayout.NormalizeRanks(g);

        // Assert
        Assert.Equal(expected, string.Join(' ', expected.Split(' ').Select(pair => pair.Split('=')[0]).Select(v => $"{v}={g.Node(v)!.Rank}")));
    }

    /// <summary>
    ///     Validates that the minimum length is honored.
    /// </summary>
    [Fact]
    public void DagreRanker_NetworkSimplex_MinLen_Honored()
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetPath(["a", "b", "d"]).SetEdge("a", "c").SetEdge("c", "d", new LayoutEdge { MinLen = 2, Weight = 1 });

        // Act
        DagreRanker.NetworkSimplex(g, Meter());
        DagreLayout.NormalizeRanks(g);

        // Assert
        Assert.Equal([0.0, 2.0, 1.0, 3.0], NodesAToD.Select(v => g.Node(v)!.Rank!.Value));
    }

    /// <summary>
    ///     Validates that parallel edges take the greatest minimum length.
    /// </summary>
    [Fact]
    public void DagreRanker_NetworkSimplex_MultiEdges_GreatestMinLen()
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetPath(["a", "b", "c", "d"]);
        g.SetEdge("a", "e", new LayoutEdge { Weight = 2, MinLen = 1 });
        g.SetEdge("e", "d");
        g.SetEdge("b", "c", new LayoutEdge { Weight = 1, MinLen = 2 }, "multi");

        // Act
        DagreRanker.NetworkSimplex(g, Meter());
        DagreLayout.NormalizeRanks(g);

        // Assert
        Assert.Equal([0.0, 1.0, 3.0, 4.0, 1.0], NodesAToE.Select(v => g.Node(v)!.Rank!.Value));
    }

    /// <summary>
    ///     Validates that weights that are no binary fractions, and whole weights beside a huge one, give ranks as good as
    ///     whole weights of usual size: the total of weight times length is the least one for both.
    /// </summary>
    /// <param name="divisor">What the weights are divided by.</param>
    /// <param name="huge">The weight of one more edge, which is above all others together.</param>
    [Theory]
    [InlineData(10, 1e4)]
    [InlineData(1000, 1e4)]
    [InlineData(1, 1e15)]
    public void DagreRanker_NetworkSimplex_FractionsOrHugeWeights_SameTotalAsWholeWeights(double divisor, double huge)
    {
        for (var seed = 0; seed < 300; seed++)
        {
            // Arrange: a connected graph whose edges go from a node to a later one; some have no weight, as nesting edges
            var random = new Random(seed);
            var edges = new List<(int From, int To, int MinLen, int Weight)>();
            var count = random.Next(4, 20);
            for (var to = 1; to < count; to++)
            {
                for (var i = random.Next(1, 4); i > 0; i--)
                {
                    edges.Add((random.Next(to), to, random.Next(1, 4), random.Next(4) == 0 ? 0 : random.Next(1, 30)));
                }
            }

            // Act
            var expected = Total(1, 1e4);
            var total = Total(divisor, huge);

            // Assert
            Assert.True(expected.Equals(total), $"seed {seed}: {expected} and {total}");

            double Total(double divisor, double huge)
            {
                var g = NewLayoutGraph();
                for (var i = 0; i < edges.Count; i++)
                {
                    g.SetEdge($"n{edges[i].From}", $"n{edges[i].To}", new LayoutEdge { MinLen = edges[i].MinLen, Weight = edges[i].Weight / divisor }, $"e{i}");
                }

                g.SetEdge("n0", $"n{count - 1}", new LayoutEdge { Weight = huge }, "huge");

                DagreRanker.NetworkSimplex(g, new TestLayoutWorkMeter(1_000_000, CancellationToken.None));
                return edges.Sum(e => e.Weight * (g.Node($"n{e.To}")!.Rank!.Value - g.Node($"n{e.From}")!.Rank!.Value));
            }
        }
    }

    /// <summary>
    ///     Validates that an edge that is heavier by a millionth is still the short one.
    /// </summary>
    /// <param name="first">The weight of the edge into the node between.</param>
    /// <param name="second">The weight of the edge out of it.</param>
    /// <param name="expected">The expected rank of the node.</param>
    [Theory]
    [InlineData(1.000001, 1, 1)]
    [InlineData(1, 1.000001, 3)]
    public void DagreRanker_NetworkSimplex_SlightlyHeavierEdge_Short(double first, double second, double expected)
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetEdge("a", "c", new LayoutEdge { MinLen = 4, Weight = 1000 });
        g.SetEdge("a", "b", new LayoutEdge { MinLen = 1, Weight = first }).SetEdge("b", "c", new LayoutEdge { MinLen = 1, Weight = second });

        // Act
        DagreRanker.NetworkSimplex(g, Meter());
        DagreLayout.NormalizeRanks(g);

        // Assert
        Assert.Equal(expected, g.Node("b")!.Rank);
    }

    /// <summary>
    ///     Validates that a cut that no edge enters is still an error.
    /// </summary>
    [Fact]
    public void DagreRanker_EnterEdge_NoneAcrossTheCut_Throws()
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetNode("a", Ranked(0)).SetNode("b", Ranked(1)).SetEdge("a", "b");
        var t = new Graph<object, DagreRanker.TreeNode, DagreRanker.TreeEdge>(directed: false).SetDefaultNodeLabel(_ => new DagreRanker.TreeNode());
        t.SetEdge("a", "b", new DagreRanker.TreeEdge { CutValue = -1 });
        DagreRanker.InitLowLimValues(t);

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => DagreRanker.EnterEdge(t, g, new GraphEdge("a", "b"), Meter()));
    }

    /// <summary>
    ///     Validates that no edge leaves when every cut value is non-negative, and the first negative one leaves.
    /// </summary>
    [Fact]
    public void DagreRanker_LeaveEdge_NegativeCutValue_Found()
    {
        // Arrange
        var positive = new Graph<object, DagreRanker.TreeNode, DagreRanker.TreeEdge>(directed: false);
        positive.SetEdge("a", "b", new DagreRanker.TreeEdge { CutValue = 1 }).SetEdge("b", "c", new DagreRanker.TreeEdge { CutValue = 1 });
        var negative = new Graph<object, DagreRanker.TreeNode, DagreRanker.TreeEdge>(directed: false);
        negative.SetEdge("a", "b", new DagreRanker.TreeEdge { CutValue = 1 }).SetEdge("b", "c", new DagreRanker.TreeEdge { CutValue = -1 });

        // Act / Assert
        Assert.Null(DagreRanker.LeaveEdge(positive, Meter()));
        Assert.Equal(new GraphEdge("b", "c"), DagreRanker.LeaveEdge(negative, Meter()));
    }

    /// <summary>
    ///     Validates that the entering edge crosses from the head to the tail component, whichever side the root is on.
    /// </summary>
    /// <param name="root">The root of the tree numbering.</param>
    [Theory]
    [InlineData("c")]
    [InlineData("b")]
    public void DagreRanker_EnterEdge_HeadToTail_Found(string root)
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetNode("a", Ranked(0)).SetNode("b", Ranked(2)).SetNode("c", Ranked(3)).SetPath(["a", "b", "c"]).SetEdge("a", "c");
        var t = new Graph<object, DagreRanker.TreeNode, DagreRanker.TreeEdge>(directed: false)
            .SetDefaultNodeLabel(_ => new DagreRanker.TreeNode())
            .SetDefaultEdgeLabel((_, _, _) => new DagreRanker.TreeEdge());
        t.SetPath(["b", "c", "a"]);
        DagreRanker.InitLowLimValues(t, root);

        // Act
        var f = DagreRanker.EnterEdge(t, g, new GraphEdge("b", "c"), Meter());

        // Assert
        Assert.Equal(new GraphEdge("a", "b"), f);
    }

    /// <summary>
    ///     Validates the postorder numbering and parents of a tree.
    /// </summary>
    [Fact]
    public void DagreRanker_InitLowLimValues_Tree_NumbersInPostorder()
    {
        // Arrange
        var t = new Graph<object, DagreRanker.TreeNode, DagreRanker.TreeEdge>(directed: false)
            .SetDefaultNodeLabel(_ => new DagreRanker.TreeNode())
            .SetDefaultEdgeLabel((_, _, _) => new DagreRanker.TreeEdge());
        t.SetNode("a").SetEdge("a", "b").SetEdge("a", "c").SetEdge("b", "d").SetEdge("b", "e");

        // Act
        DagreRanker.InitLowLimValues(t);

        // Assert
        var a = t.Node("a")!;
        Assert.Equal((1, 5, null), (a.Low, a.Lim, a.Parent));
        Assert.Equal((1, 3, "a"), (t.Node("b")!.Low, t.Node("b")!.Lim, t.Node("b")!.Parent));
        Assert.Equal((1, 1, "b"), (t.Node("d")!.Low, t.Node("d")!.Lim, t.Node("d")!.Parent));
        Assert.Equal((2, 2, "b"), (t.Node("e")!.Low, t.Node("e")!.Lim, t.Node("e")!.Parent));
        Assert.Equal((4, 4, "a"), (t.Node("c")!.Low, t.Node("c")!.Lim, t.Node("c")!.Parent));
    }

    /// <summary>
    ///     Validates the cut values of the Gansner example.
    /// </summary>
    [Fact]
    public void DagreRanker_InitCutValues_GansnerTree_MatchesPaper()
    {
        // Arrange
        var g = NewLayoutGraph(multigraph: false);
        g.SetPath(["a", "b", "c", "d", "h"]).SetPath(["a", "e", "g", "h"]).SetPath(["a", "f", "g"]);
        var t = new Graph<object, DagreRanker.TreeNode, DagreRanker.TreeEdge>(directed: false)
            .SetDefaultNodeLabel(_ => new DagreRanker.TreeNode())
            .SetDefaultEdgeLabel((_, _, _) => new DagreRanker.TreeEdge());
        t.SetPath(["a", "b", "c", "d", "h", "g", "e"]).SetEdge("g", "f");

        // Act
        DagreRanker.InitCutValues(t, g, DagreRanker.InitLowLimValues(t), DagreRanker.Surpluses(g), Meter());

        // Assert
        Assert.Equal(3.0, t.Edge("a", "b")!.CutValue);
        Assert.Equal(3.0, t.Edge("b", "c")!.CutValue);
        Assert.Equal(3.0, t.Edge("c", "d")!.CutValue);
        Assert.Equal(3.0, t.Edge("d", "h")!.CutValue);
        Assert.Equal(-1.0, t.Edge("g", "h")!.CutValue);
        Assert.Equal(0.0, t.Edge("e", "g")!.CutValue);
        Assert.Equal(0.0, t.Edge("f", "g")!.CutValue);
    }

    /// <summary>
    ///     Validates the cut values of random graphs against their definition: what the edges across the cut weigh, those
    ///     the other way counted as negative.
    /// </summary>
    [Fact]
    public void DagreRanker_InitCutValues_RandomGraphs_WeighTheEdgesAcrossTheCut()
    {
        var random = new Random(7);
        for (var round = 0; round < 200; round++)
        {
            // Arrange
            var g = NewLayoutGraph(multigraph: false);
            var count = random.Next(2, 20);
            for (var w = 1; w < count; w++)
            {
                for (var links = random.Next(1, 4); links > 0; links--)
                {
                    g.SetEdge($"n{random.Next(w)}", $"n{w}", new LayoutEdge { Weight = random.Next(5), MinLen = random.Next(1, 3) });
                }
            }

            DagreRanker.LongestPath(g, Meter());
            var t = DagreRanker.FeasibleTree(g, Meter());

            // Act
            DagreRanker.InitCutValues(t, g, DagreRanker.InitLowLimValues(t), DagreRanker.Surpluses(g), Meter());

            // Assert
            foreach (var e in t.Edges())
            {
                var (tail, head) = g.HasEdge(e.V, e.W) ? (e.V, e.W) : (e.W, e.V);
                var child = t.Node(tail)!.Parent == head ? tail : head;
                var below = t.Node(child)!;
                bool IsWithTail(string v) => (below.Low <= t.Node(v)!.Lim && t.Node(v)!.Lim <= below.Lim) == (child == tail);
                Assert.Equal(g.Edges().Sum(c => (IsWithTail(c.V) ? g.Edge(c)!.Weight : 0) - (IsWithTail(c.W) ? g.Edge(c)!.Weight : 0)), t.Edge(e)!.CutValue);
            }
        }
    }

    /// <summary>
    ///     Validates the longest-path ranking and the slack.
    /// </summary>
    [Fact]
    public void DagreRanker_LongestPath_Chain_RanksBySinkDistance()
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetPath(["a", "b", "c"]).SetEdge("a", "c", new LayoutEdge { MinLen = 3, Weight = 1 });

        // Act
        DagreRanker.LongestPath(g, Meter());

        // Assert
        Assert.Equal([-3.0, -1.0, 0.0], NodesAToC.Select(v => g.Node(v)!.Rank!.Value));
        Assert.Equal(1.0, DagreRanker.Slack(g, new GraphEdge("a", "b")));
        Assert.Equal(0.0, DagreRanker.Slack(g, new GraphEdge("a", "c")));
    }

    /// <summary>
    ///     Validates that a node without a label (the end of an edge at a subgraph, which the flat graph leaves out) fails
    ///     the longest-path ranking as dagre's does.
    /// </summary>
    [Fact]
    public void DagreRanker_LongestPath_UnlabeledNode_Throws()
    {
        // Arrange: without a default node label, graphlib's setEdge creates the missing end without a label, as in
        // dagre's flat copy of a graph whose edge ends at a subgraph
        var g = new Graph<LayoutGraphLabel, LayoutNode, LayoutEdge>(multigraph: true, compound: false).SetGraph(new LayoutGraphLabel());
        g.SetNode("a", new LayoutNode());
        g.SetEdge("a", "cluster", new LayoutEdge { MinLen = 1, Weight = 1 });

        // Act
        var exception = Assert.Throws<InvalidOperationException>(() => DagreRanker.LongestPath(g, Meter()));

        // Assert
        Assert.Contains("'cluster'", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Validates that the feasible tree is tight and spans the graph.
    /// </summary>
    [Fact]
    public void DagreRanker_FeasibleTree_ShortensLooseEdges_SpansGraph()
    {
        // Arrange
        var g = NewLayoutGraph();
        g.SetNode("a", Ranked(0)).SetNode("b", Ranked(1)).SetNode("c", Ranked(3)).SetNode("d", Ranked(4));
        g.SetPath(["a", "b", "c", "d"]).SetEdge("a", "d", new LayoutEdge { MinLen = 4, Weight = 1 });

        // Act
        var t = DagreRanker.FeasibleTree(g, Meter());

        // Assert
        Assert.Equal(4, t.NodeCount);
        Assert.Equal(3, t.EdgeCount);
        Assert.All(t.Edges(), e => Assert.Equal(0.0, DagreRanker.Slack(g, g.HasEdge(e.V, e.W) ? e : Reversed(e))));
    }

    /// <summary>
    ///     Validates the ranker choice by the graph's attribute.
    /// </summary>
    /// <param name="ranker">The ranker.</param>
    /// <param name="expectedB">The expected rank of the side node after normalization.</param>
    [Theory]
    [InlineData("network-simplex", 1)]
    [InlineData("tight-tree", 1)]
    [InlineData("longest-path", 2)]
    [InlineData(null, 1)]
    public void DagreRanker_Rank_RankerAttribute_PicksRanker(string? ranker, double expectedB)
    {
        // Arrange
        var g = NewLayoutGraph();
        g.GraphLabel!.Ranker = ranker;
        g.SetPath(["a", "c", "d"]).SetPath(["a", "b"]).SetEdge("x", "b");

        // Act
        DagreRanker.Rank(g, Meter());
        DagreLayout.NormalizeRanks(g);

        // Assert
        Assert.Equal(expectedB, g.Node("b")!.Rank);
    }

    /// <summary>
    ///     Gets an edge with its ends swapped.
    /// </summary>
    /// <param name="e">The edge.</param>
    /// <returns>The reversed edge.</returns>
    private static GraphEdge Reversed(GraphEdge e)
    {
        var (tail, head) = (e.W, e.V);
        return new GraphEdge(tail, head);
    }
}

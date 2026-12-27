// Portions derived from dagre-d3-es (MIT); see NOTICES.md
using System.Runtime.CompilerServices;
using Sonatique.PlantUml.Graphlib;
using LayoutGraph = Sonatique.PlantUml.Graphlib.Graph<
    Sonatique.PlantUml.Dagre.LayoutGraphLabel,
    Sonatique.PlantUml.Dagre.LayoutNode,
    Sonatique.PlantUml.Dagre.LayoutEdge>;
using TreeGraph = Sonatique.PlantUml.Graphlib.Graph<
    object,
    Sonatique.PlantUml.Dagre.DagreRanker.TreeNode,
    Sonatique.PlantUml.Dagre.DagreRanker.TreeEdge>;

namespace Sonatique.PlantUml.Dagre;

/// <summary>
///     The network simplex ranker (<c>rank/network-simplex.js</c>).
/// </summary>
internal static partial class DagreRanker
{
    /// <summary>
    ///     Ranks the nodes with the network simplex method (dagre's <c>networkSimplex</c>): a longest-path ranking, a
    ///     feasible tight tree, then pivots that swap a tree edge with a negative cut value for the non-tree edge of least
    ///     slack across the same cut, until no cut value is negative.
    /// </summary>
    /// <remarks>
    ///     Each pivot recomputes the postorder numbers, the cut values and the ranks, and is charged to the meter as such.
    /// </remarks>
    /// <param name="g">A connected, acyclic layout graph; its node ranks are set.</param>
    /// <param name="meter">The work meter.</param>
    public static void NetworkSimplex(LayoutGraph g, LayoutWorkMeter meter)
    {
        g = DagreLayout.Simplify(g);
        RoundWeights(g);
        LongestPath(g, meter);
        var t = FeasibleTree(g, meter);
        var surpluses = Surpluses(g);
        InitCutValues(t, g, InitLowLimValues(t), surpluses, meter);
        while (LeaveEdge(t, meter) is { } e)
        {
            var f = EnterEdge(t, g, e, meter);
            ExchangeEdges(t, g, surpluses, e, f, meter);
        }
    }

    /// <summary>
    ///     Rounds the weights to multiples of one power of two, so that every sum for a cut value is exact; whole weights
    ///     of any usual size stay as they are.
    /// </summary>
    /// <remarks>
    ///     dagre does not round. With weights like 0.1 a cut value of zero then comes out just below zero, and the simplex
    ///     looks for an edge that does not exist, or swaps edges without end.
    /// </remarks>
    /// <param name="g">The simplified graph, whose edge labels are its own.</param>
    private static void RoundWeights(LayoutGraph g)
    {
        // A cut value is a sum of the surpluses of nodes, and each edge counts in two of them, so no part of the sum is
        // above twice the total weight
        var labels = g.Edges().Select(e => g.Edge(e)!).ToList();
        var most = 4 * (labels.Sum(label => label.Weight) + 1);
        var unit = Math.ScaleB(1, Math.ILogB(most) - 51);
        foreach (var label in labels)
        {
            label.Weight = Math.Round(label.Weight / unit) * unit;
        }
    }

    /// <summary>
    ///     Gets for each node what its edges out of it weigh, less what its edges into it weigh.
    /// </summary>
    /// <param name="g">The simplified graph.</param>
    /// <returns>The surplus by node.</returns>
    public static Dictionary<string, double> Surpluses(LayoutGraph g)
    {
        var surpluses = g.Nodes().ToDictionary(v => v, _ => 0.0, StringComparer.Ordinal);
        foreach (var e in g.Edges())
        {
            var weight = g.Edge(e)!.Weight;
            surpluses[e.V] += weight;
            surpluses[e.W] -= weight;
        }

        return surpluses;
    }

    /// <summary>
    ///     Sets the cut value of every tree edge: the weight of the graph edges that cross its cut in its direction, less
    ///     that of the edges that cross it the other way.
    /// </summary>
    /// <remarks>
    ///     dagre's <c>initCutValues</c> gets it from all edges of the nodes below the tree edge. It is also the sum of the
    ///     surpluses of these nodes, as an edge between two of them counts for one and against the other. The weights are
    ///     rounded so that both sums are exact, so they are the same number.
    /// </remarks>
    /// <param name="t">The spanning tree.</param>
    /// <param name="g">The graph.</param>
    /// <param name="postorder">The nodes of the tree in postorder (<see cref="InitLowLimValues"/>).</param>
    /// <param name="surpluses">The surpluses of the nodes (<see cref="Surpluses"/>).</param>
    /// <param name="meter">The work meter.</param>
    public static void InitCutValues(TreeGraph t, LayoutGraph g, List<string> postorder, Dictionary<string, double> surpluses, LayoutWorkMeter meter)
    {
        meter.Charge(20L * postorder.Count);
        var sums = new double[postorder.Count + 1];

        // The last node is the root, which has no edge above it
        foreach (var child in postorder.SkipLast(1))
        {
            var label = t.Node(child)!;
            var parent = label.Parent!;
            var sum = sums[label.Lim] + surpluses[child];
            sums[t.Node(parent)!.Lim] += sum;
            t.Edge(child, parent)!.CutValue = g.HasEdge(child, parent) ? sum : -sum;
        }
    }

    /// <summary>
    ///     Numbers the tree in postorder from its first node, recording for each node the range of its subtree and its
    ///     parent (dagre's <c>initLowLimValues</c>).
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="root">The root, or null for the first node.</param>
    /// <returns>The nodes in postorder: each after its children, the root last.</returns>
    public static List<string> InitLowLimValues(TreeGraph tree, string? root = null)
    {
        root ??= tree.Nodes()[0];
        var postorder = new List<string>(tree.NodeCount);
        DfsAssignLowLim(tree, new HashSet<string>(tree.NodeCount, StringComparer.Ordinal), postorder, root, null);
        return postorder;
    }

    /// <summary>
    ///     Finds the first tree edge with a negative cut value (dagre's <c>leaveEdge</c>).
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="meter">The work meter.</param>
    /// <returns>The edge, or null when the ranking is optimal.</returns>
    public static GraphEdge? LeaveEdge(TreeGraph tree, LayoutWorkMeter meter)
    {
        meter.Charge(2L * (tree.EdgeCount + 1));
        return Array.Find(tree.Edges(), e => tree.Edge(e)!.CutValue < 0);
    }

    /// <summary>
    ///     Finds the graph edge of least slack that crosses the cut of a leaving tree edge in the other direction (dagre's
    ///     <c>enterEdge</c>).
    /// </summary>
    /// <param name="t">The tree.</param>
    /// <param name="g">The graph.</param>
    /// <param name="edge">The leaving tree edge.</param>
    /// <param name="meter">The work meter.</param>
    /// <returns>The entering edge.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no edge crosses the cut.</exception>
    public static GraphEdge EnterEdge(TreeGraph t, LayoutGraph g, GraphEdge edge, LayoutWorkMeter meter)
    {
        meter.Charge(3L * (g.EdgeCount + 1));
        var v = edge.V;
        var w = edge.W;

        // For the rest of this function v is the tail and w the head, so the tail side is known
        if (!g.HasEdge(v, w))
        {
            v = edge.W;
            w = edge.V;
        }

        var vLabel = t.Node(v)!;
        var wLabel = t.Node(w)!;
        var tailLabel = vLabel;
        var flip = false;

        // When the root is in the tail of the edge the head side is used instead
        if (vLabel.Lim > wLabel.Lim)
        {
            tailLabel = wLabel;
            flip = true;
        }

        var candidates = Array.FindAll(
            g.Edges(),
            candidate => flip == IsDescendant(t.Node(candidate.V)!, tailLabel) &&
                         flip != IsDescendant(t.Node(candidate.W)!, tailLabel));
        return Lodash.MinBy(candidates, candidate => Slack(g, candidate), out var found) is { } entering && found
            ? entering
            : throw new InvalidOperationException("no edge enters the cut of the network simplex");
    }

    /// <summary>
    ///     Replaces a tree edge with a graph edge and recomputes the numbering, the cut values and the ranks (dagre's
    ///     <c>exchangeEdges</c>).
    /// </summary>
    /// <param name="t">The tree.</param>
    /// <param name="g">The graph.</param>
    /// <param name="surpluses">The surpluses of its nodes.</param>
    /// <param name="e">The leaving tree edge.</param>
    /// <param name="f">The entering graph edge.</param>
    /// <param name="meter">The work meter.</param>
    public static void ExchangeEdges(TreeGraph t, LayoutGraph g, Dictionary<string, double> surpluses, GraphEdge e, GraphEdge f, LayoutWorkMeter meter)
    {
        t.RemoveEdge(e.V, e.W);
        t.SetEdge(f.V, f.W, new TreeEdge());
        meter.Charge(15L * t.NodeCount);
        var postorder = InitLowLimValues(t);
        InitCutValues(t, g, postorder, surpluses, meter);
        UpdateRanks(t, g, postorder);
    }

    /// <summary>
    ///     Sets the ranks from the root of the tree down, each node at its tree edge's minimum length from its parent.
    /// </summary>
    /// <remarks>
    ///     dagre picks as root the first tree node whose graph label has no <c>parent</c> property; layout labels never
    ///     have one, so the root is the first tree node.
    /// </remarks>
    /// <param name="t">The tree.</param>
    /// <param name="g">The graph.</param>
    /// <param name="postorder">The nodes of the tree in postorder.</param>
    private static void UpdateRanks(TreeGraph t, LayoutGraph g, List<string> postorder)
    {
        for (var i = postorder.Count - 2; i >= 0; i--)
        {
            var v = postorder[i];
            var parent = t.Node(v)!.Parent!;
            var edge = g.Edge(v, parent);
            var flipped = false;
            if (edge is null)
            {
                edge = g.Edge(parent, v)!;
                flipped = true;
            }

            g.Node(v)!.Rank = Lodash.Num(g.Node(parent)!.Rank) + (flipped ? edge.MinLen : -edge.MinLen);
        }
    }

    /// <summary>
    ///     Numbers a subtree in postorder (dagre's <c>dfsAssignLowLim</c>).
    /// </summary>
    /// <param name="tree">The tree.</param>
    /// <param name="visited">The nodes numbered so far.</param>
    /// <param name="postorder">These nodes in the order of their numbers; gets those of the subtree.</param>
    /// <param name="v">The subtree root.</param>
    /// <param name="parent">Its parent, or null.</param>
    private static void DfsAssignLowLim(TreeGraph tree, HashSet<string> visited, List<string> postorder, string v, string? parent)
    {
        RuntimeHelpers.EnsureSufficientExecutionStack();
        var label = tree.Node(v)!;
        label.Low = postorder.Count + 1;
        visited.Add(v);
        foreach (var w in tree.Neighbors(v)!.Where(w => !visited.Contains(w)))
        {
            DfsAssignLowLim(tree, visited, postorder, w, v);
        }

        postorder.Add(v);
        label.Lim = postorder.Count;
        label.Parent = string.IsNullOrEmpty(parent) ? null : parent;
    }

    /// <summary>
    ///     Gets whether a node is in the subtree of another, by their postorder numbers.
    /// </summary>
    /// <param name="vLabel">The node.</param>
    /// <param name="rootLabel">The subtree root.</param>
    /// <returns>True when it is.</returns>
    private static bool IsDescendant(TreeNode vLabel, TreeNode rootLabel) =>
        rootLabel.Low <= vLabel.Lim && vLabel.Lim <= rootLabel.Lim;
}

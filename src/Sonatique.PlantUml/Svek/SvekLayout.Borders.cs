// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Dagre;
using Sonatique.PlantUml.Graphlib;
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The entities of <see cref="SvekLayout"/> that stand on the border of a cluster (<see cref="SvekEntity.Border"/>):
///     ports, pins, entry and exit points.
/// </summary>
/// <remarks>
///     PlantUML makes those of one side the first or the last rank of their cluster (<c>rank=source</c>, <c>rank=sink</c>)
///     and then draws the border through them (<c>FrontierCalculator</c>). dagre has no such ranks. Here an edge that
///     leads the wrong way past a border is turned around for the layout, and hidden edges hold the members of the
///     cluster between its two sides and the entities of a side in one rank.
/// </remarks>
internal sealed partial class SvekLayout
{
    /// <summary>The half size of an entity on a border; its name is centered this far from its left (<c>EntityPosition.RADIUS</c>).</summary>
    public const double BorderRadius = 6;

    /// <summary>The least space between the middle of an entity on a border and the corners (<c>FrontierCalculator.DELTA</c>).</summary>
    private const double BorderReach = 18;

    /// <summary>
    ///     Gets the size of an entity in the graph: that of its image, with the room for a name beside it that the space
    ///     between ranks and neighbors does not give. The image is in the middle of it.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <returns>The size.</returns>
    private (double Width, double Height) RoomOf(SvekEntity entity)
    {
        var (width, height) = (entity.Image.Width, entity.Image.Height);
        if (entity.Name is not { } name)
        {
            return (width, height);
        }

        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        var across = name.Width + width - (2 * BorderRadius) - (leftToRight ? RankSep : 0);
        var above = height + (2 * ((2 * BorderRadius) + name.Height - (leftToRight ? NodeSep - BorderRadius : RankSep / 2)));
        return (Math.Max(width, across), Math.Max(height, above));
    }

    /// <summary>
    ///     Turns the edges of a scope so that no edge leads from the members of a cluster to its inputs or from its outputs
    ///     to its members, and adds the hidden edges that keep every member between them. Outside the cluster its inputs
    ///     come after what they are linked to, and its outputs before it, where no other edge is against it.
    /// </summary>
    /// <param name="work">The scope's work, with its graph nodes.</param>
    private void HoldBorders(ScopeWork work)
    {
        var sides = work.Units.Where(u => u.Port is not null)
            .GroupBy(u => (Cluster: u.Parent!, Side: u.Port!.Border!.Value))
            .ToDictionary(g => g.Key, g => g.DistinctBy(u => u.Row?.Id ?? u.Id).ToList());
        if (sides.Count == 0)
        {
            return;
        }

        // The leaves of the graph with the cluster each is in; the first entity of a side stands for all of it
        var ends = work.Edges.Where(e => !e.Straight).Select(e => (Edge: e, From: GraphNode(work, e.RepFrom).Id, To: GraphNode(work, e.RepTo).Id)).ToList();
        static string IdOf(Unit unit) => unit.Row?.Id ?? unit.Id;
        var first = sides.Values.SelectMany(side => side.Select(u => (Id: IdOf(u), First: side[0]))).ToDictionary(u => u.Id, u => u.First, StringComparer.Ordinal);
        var around = work.Compounds.ToDictionary(c => c.Id, c => c.Parent, StringComparer.Ordinal);
        var homes = work.Graph.Nodes().Where(id => !around.ContainsKey(id) && (!first.TryGetValue(id, out var unit) || IdOf(unit) == id))
            .ToDictionary(id => id, work.Graph.Parent, StringComparer.Ordinal);
        _meter.Charge(((long)homes.Count + ends.Count) * (work.Compounds.Count == 0 ? 1 : work.Compounds.Max(c => c.Depth) + 1));

        string LeafOf(string id) => first.TryGetValue(id, out var unit) ? IdOf(unit) : id;
        bool IsIn(string leaf, string cluster)
        {
            var at = homes[leaf];
            while (at is not null && at != cluster)
            {
                at = around[at];
            }

            return at is not null;
        }

        string? Nearest(string leaf, BorderSide side)
        {
            for (var at = homes[leaf]; at is not null; at = around[at])
            {
                if (sides.TryGetValue((at, side), out var units) && IdOf(units[0]) != leaf)
                {
                    return IdOf(units[0]);
                }
            }

            return null;
        }

        // The wish of an entity on a border against a leaf outside its cluster: whether it comes before that leaf
        bool? ComesFirst(string leaf, string other) =>
            first.TryGetValue(leaf, out var unit) && !IsIn(other, unit.Parent!) ? unit.Port!.Border == BorderSide.Out : null;

        // The links as edges between leaves; those along one side are drawn on the border, not by dagre
        var wishes = new Graph<object, object, object>();
        wishes.SetNodes(homes.Keys);
        for (var k = 0; k < ends.Count; k++)
        {
            var (edge, from, to) = ends[k];
            var (v, w) = edge.Reversed ? (LeafOf(to), LeafOf(from)) : (LeafOf(from), LeafOf(to));
            ends[k] = (edge, v, w);
            if (v == w)
            {
                edge.Straight = !ReferenceEquals(edge.RepFrom, edge.RepTo);
                continue;
            }

            if (first.ContainsKey(v) || first.ContainsKey(w))
            {
                edge.Label.MinLen = Math.Max(1, edge.MinLen);
            }

            var turns = (ComesFirst(v, w) == false || ComesFirst(w, v) == true) && ComesFirst(v, w) != true && ComesFirst(w, v) != false;
            wishes.SetEdge(turns ? w : v, turns ? v : w);
        }

        var places = OrderLeaves(homes.Keys, wishes, leaf => Nearest(leaf, BorderSide.In), leaf => Nearest(leaf, BorderSide.Out));
        var held = new HashSet<(string, BorderSide)>();
        foreach (var (edge, v, w) in ends.Where(e => e.From != e.To))
        {
            var turns = places[v] > places[w];
            edge.Reversed ^= turns;
            var (before, after) = turns ? (w, v) : (v, w);
            if (Nearest(after, BorderSide.In) is { } input && IsIn(before, homes[input]!))
            {
                held.Add((after, BorderSide.In));
            }

            if (Nearest(before, BorderSide.Out) is { } output && IsIn(after, homes[output]!))
            {
                held.Add((before, BorderSide.Out));
            }
        }

        // The hidden edges: from the inputs to each leaf that no link holds below them, and to the outputs likewise
        var hidden = 0;
        void Hold(string v, string w, double weight) =>
            work.Graph.SetEdge(v, w, new DagreEdge { MinLen = 1, Weight = weight, LabelPos = "c" }, "b" + (hidden++).ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var leaf in homes.Keys)
        {
            if (Nearest(leaf, BorderSide.In) is { } input && !held.Contains((leaf, BorderSide.In)))
            {
                Hold(input, leaf, 1);
            }

            if (Nearest(leaf, BorderSide.Out) is { } output && !held.Contains((leaf, BorderSide.Out)))
            {
                Hold(leaf, output, 1);
            }
        }

        // The entities of one side share a rank: each has an edge to one hidden node outside the cluster, too heavy to
        // become longer for all the others
        var heavy = 1 + hidden + work.Edges.Sum(e => e.Label.Weight ?? 1);
        foreach (var ((cluster, side), units) in sides.Where(s => s.Value.Count > 1))
        {
            var node = "b" + IdOf(units[0]);
            work.Graph.SetNode(node, new DagreNode { Width = 1, Height = 1 });
            work.Graph.SetParent(node, around[cluster]);
            foreach (var unit in units)
            {
                Hold(side == BorderSide.In ? node : IdOf(unit), side == BorderSide.In ? IdOf(unit) : node, heavy);
            }
        }
    }

    /// <summary>
    ///     Decides whether the entities of every side of a border are in one rank. dagre gives that up when a cluster around
    ///     them, whose weight is above that of every edge, can be smaller without it.
    /// </summary>
    /// <param name="work">The scope's work, after the layout.</param>
    /// <returns>True when they are.</returns>
    private bool AreSidesInOneRank(ScopeWork work)
    {
        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        double PlaceOf(Unit unit) => leftToRight ? unit.Box.X + (unit.Box.Width / 2) : unit.Box.Y + (unit.Box.Height / 2);
        return work.Units.Where(u => u.Port is not null).GroupBy(u => (u.Parent, u.Port!.Border))
            .All(side => side.Max(PlaceOf) - side.Min(PlaceOf) < 1);
    }

    /// <summary>
    ///     Orders the leaves of a scope: every leaf after the inputs and before the outputs around it, and otherwise after
    ///     those that lead to it, as far as these edges make no cycle (then as a depth-first search meets them, which is
    ///     how dagre breaks a cycle).
    /// </summary>
    /// <param name="leaves">The leaves.</param>
    /// <param name="wishes">The graph of the edges between them.</param>
    /// <param name="inputOf">Gets the leaf of the nearest inputs around a leaf, or null.</param>
    /// <param name="outputOf">Gets the leaf of the nearest outputs around a leaf, or null.</param>
    /// <returns>The place of every leaf in the order.</returns>
    private static Dictionary<string, int> OrderLeaves(
        IReadOnlyCollection<string> leaves,
        Graph<object, object, object> wishes,
        Func<string, string?> inputOf,
        Func<string, string?> outputOf)
    {
        var met = GraphAlgorithms.Postorder(wishes, leaves).Index().ToDictionary(l => l.Item, l => leaves.Count - l.Index, StringComparer.Ordinal);
        var next = leaves.ToDictionary(l => l, _ => new List<(string Leaf, bool Must)>(), StringComparer.Ordinal);
        var waits = leaves.ToDictionary(l => l, _ => (Must: 0, Wish: 0), StringComparer.Ordinal);
        foreach (var leaf in leaves)
        {
            foreach (var after in wishes.Successors(leaf)!.Where(after => met[after] > met[leaf]))
            {
                next[leaf].Add((after, false));
                waits[after] = waits[after] with { Wish = waits[after].Wish + 1 };
            }

            foreach (var (before, after) in new[] { (inputOf(leaf), leaf), (leaf, outputOf(leaf)) })
            {
                if (before is not null && after is not null)
                {
                    next[before].Add((after, true));
                    waits[after] = waits[after] with { Must = waits[after].Must + 1 };
                }
            }
        }

        // The first leaf that waits for nothing, else the first one that waits only for wishes
        var ready = new PriorityQueue<string, (bool, int)>();
        var places = new Dictionary<string, int>(StringComparer.Ordinal);
        void Offer(string leaf)
        {
            if (waits[leaf].Must == 0)
            {
                ready.Enqueue(leaf, (waits[leaf].Wish > 0, met[leaf]));
            }
        }

        foreach (var leaf in leaves)
        {
            Offer(leaf);
        }

        while (ready.TryDequeue(out var leaf, out _))
        {
            if (!places.TryAdd(leaf, places.Count))
            {
                continue;
            }

            foreach (var (after, must) in next[leaf])
            {
                var (musts, wish) = waits[after];
                waits[after] = must ? (musts - 1, wish) : (musts, wish - 1);
                Offer(after);
            }
        }

        return places;
    }

    /// <summary>
    ///     Draws the border of a cluster through the entities on it: the sides where the ranks begin and end go through
    ///     their middles, and the others keep clear of them.
    /// </summary>
    /// <param name="tight">The box around the other members with its padding, or null without any.</param>
    /// <param name="units">The units on the border; at least one.</param>
    /// <returns>The box of the cluster.</returns>
    private SceneRect ThroughBorders(SceneRect? tight, List<Unit> units)
    {
        // (along the ranks from Start to End, across them from Low to High)
        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        (double Start, double End, double Low, double High) Turn(SceneRect r) => leftToRight ? (r.X, r.Right, r.Y, r.Bottom) : (r.Y, r.Bottom, r.X, r.Right);
        double? LineOf(BorderSide side) => units.Find(u => u.Port!.Border == side) is { } unit ? (Turn(unit.Box).Start + Turn(unit.Box).End) / 2 : null;
        var (input, output) = (LineOf(BorderSide.In), LineOf(BorderSide.Out));
        var inner = tight is { } t ? Turn(t) : default((double Start, double End, double Low, double High)?);
        var start = input ?? inner?.Start ?? (output!.Value - BorderReach);
        var end = output ?? inner?.End ?? (input!.Value + BorderReach);
        var (low, high) = (inner?.Low ?? double.PositiveInfinity, inner?.High ?? double.NegativeInfinity);
        foreach (var unit in units)
        {
            var (_, _, from, to) = Turn(unit.MainBox);
            low = Math.Min(low, Math.Min(from, ((from + to) / 2) - BorderReach));
            high = Math.Max(high, Math.Max(to, ((from + to) / 2) + BorderReach));
        }

        // A name is above its entity in the first half of the cluster and below it in the second one
        foreach (var unit in units)
        {
            var (_, _, from, to) = Turn(unit.MainBox);
            unit.NameAbove = leftToRight ? from + to < low + high : unit.Port!.Border == BorderSide.In;
        }

        // From left to right the names stand along the border, so the cluster is as high as they need
        foreach (var name in units.Where(_ => leftToRight).Select(u => u.NameBox).OfType<SceneRect>())
        {
            (low, high) = (Math.Min(low, name.Y), Math.Max(high, name.Bottom));
        }

        return leftToRight ? new SceneRect(start, low, end - start, high - low) : new SceneRect(low, start, high - low, end - start);
    }

    /// <summary>
    ///     Puts the entities on the borders of their clusters back on them, after the clusters have moved and grown.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private void SnapToBorders(ScopeWork work)
    {
        var boxes = work.Compounds.ToDictionary(c => c.Id, c => c.Box, StringComparer.Ordinal);
        foreach (var unit in work.Units.Where(u => u.Port is not null))
        {
            var (box, isInput) = (boxes[unit.Parent!], unit.Port!.Border == BorderSide.In);
            unit.Box = _diagram.RankDir == SvekRankDir.LeftToRight
                ? unit.Box with { X = (isInput ? box.X : box.Right) - (unit.Box.Width / 2) }
                : unit.Box with { Y = (isInput ? box.Y : box.Bottom) - (unit.Box.Height / 2) };
        }
    }
}

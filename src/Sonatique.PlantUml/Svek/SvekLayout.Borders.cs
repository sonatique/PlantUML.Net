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
    ///     The weight of a hidden edge: too light to decide which links cross, and exact in binary, because dagre compares
    ///     sums of weights.
    /// </summary>
    private const double HiddenWeight = 1.0 / 1024;

    /// <summary>
    ///     The most entities on borders and links of a scope for a run with a node for each entity. With more it takes
    ///     seconds, and each side stays one node.
    /// </summary>
    private const int MaxBorderWork = 250;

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
    ///     Gets how far a cluster can reach out of the unit of an entity on its border, across the ranks: as far as the
    ///     corners, and from left to right as far as the name above or below the entity.
    /// </summary>
    /// <param name="unit">The unit.</param>
    /// <returns>The distances before and after the unit.</returns>
    private (double Before, double After) ReachOf(Unit unit)
    {
        var image = unit.Port!.Image;
        if (_diagram.RankDir != SvekRankDir.LeftToRight)
        {
            return (BorderReach - (unit.Width / 2), BorderReach - (unit.Width / 2));
        }

        var name = unit.Port.Name?.Height ?? 0;
        var (corner, free) = (BorderReach - (unit.Height / 2), (unit.Height - image.Height) / 2);
        return (Math.Max(corner, (2 * BorderRadius) + name - free), Math.Max(corner, name - free));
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
        void Hold(string v, string w, int minLen = 1, double weight = HiddenWeight) =>
            work.Graph.SetEdge(v, w, new DagreEdge { MinLen = minLen, Weight = weight, LabelPos = "c" }, "b" + (hidden++).ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var leaf in homes.Keys)
        {
            if (Nearest(leaf, BorderSide.In) is { } input && !held.Contains((leaf, BorderSide.In)))
            {
                Hold(input, leaf);
            }

            if (Nearest(leaf, BorderSide.Out) is { } output && !held.Contains((leaf, BorderSide.Out)))
            {
                Hold(leaf, output);
            }
        }

        // The entities of one side share a rank: they are between two hidden nodes outside the cluster, two ranks apart,
        // and the edge that keeps these so near is heavier than all the others. Only that one edge is heavy, because the
        // weights also count when dagre looks for the order with the fewest crossings
        var heavy = 1 + hidden + work.Edges.Sum(e => e.Label.Weight ?? 1);
        foreach (var ((cluster, _), units) in sides.Where(s => s.Value.Count > 1))
        {
            var (before, after) = ("b" + IdOf(units[0]), "a" + IdOf(units[0]));
            foreach (var node in new[] { before, after })
            {
                work.Graph.SetNode(node, new DagreNode { Width = 1, Height = 1 });
                work.Graph.SetParent(node, around[cluster]);
            }

            foreach (var unit in units)
            {
                Hold(before, IdOf(unit));
                Hold(IdOf(unit), after);
            }

            Hold(before, after, 2, heavy);
        }
    }

    /// <summary>
    ///     Lays out a scope with the entities of every side of a border in one rank: first with each side as one node, which
    ///     is quick and gives the smallest drawing. When links cross there, a run with a node for each entity can do better,
    ///     because dagre then knows the place of each.
    /// </summary>
    /// <param name="work">The scope's work, with its members and edges.</param>
    private void RunWithBorders(ScopeWork work)
    {
        var sides = work.Units.Where(u => u.Port is not null).GroupBy(u => (u.Parent, u.Port!.Border)).ToDictionary(g => g.Key, g => g.ToList());
        var turned = work.Edges.ConvertAll(e => e.Reversed);
        long Run(HashSet<(string?, BorderSide?)> inRows)
        {
            foreach (var (edge, reversed) in work.Edges.Zip(turned))
            {
                edge.Reversed = reversed;
            }

            RunDagre(work, inRows);
            return sides.Values.All(s => s.Count == 1) ? 0 : CrossingsOf(work);
        }

        HashSet<(string?, BorderSide?)> all = [.. sides.Keys];
        var fewest = Run(all);
        if (fewest == 0 || sides.Values.Sum(s => s.Count) + work.Edges.Count > MaxBorderWork)
        {
            return;
        }

        // dagre gives up the one rank when a cluster around the entities, whose weight is above that of every edge, can be
        // smaller without it. Then such a side is one node after all
        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        double PlaceOf(Unit unit) => leftToRight ? unit.Box.X + (unit.Box.Width / 2) : unit.Box.Y + (unit.Box.Height / 2);
        HashSet<(string?, BorderSide?)> Torn() => [.. sides.Where(s => s.Value.Max(PlaceOf) - s.Value.Min(PlaceOf) >= 1).Select(s => s.Key)];
        var crossings = Run([]);
        if (Torn() is { Count: > 0 } torn)
        {
            crossings = Run(torn);
        }

        if (crossings >= fewest || Torn().Count > 0)
        {
            Run(all);
        }
    }

    /// <summary>
    ///     Counts the crossings of the links as dagre has laid them out.
    /// </summary>
    /// <param name="work">The scope's work, after the layout.</param>
    /// <returns>The number of crossings.</returns>
    private long CrossingsOf(ScopeWork work)
    {
        // The parts of the links, in the order in which they begin along the ranks; a link ends in front of its entity
        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        var parts = new List<(EdgeWork Edge, SvekPoint From, SvekPoint To)>();
        SvekPoint Turn(SvekPoint p) => leftToRight ? new SvekPoint(p.Y, p.X) : p;
        SvekPoint EndAt(SvekNode node, SvekPoint p) => work.UnitsByNode.TryGetValue(node, out var unit) && unit.Row is not null
            ? p with { X = leftToRight ? unit.Box.Y + (unit.Box.Height / 2) : unit.Box.X + (unit.Box.Width / 2) }
            : p;
        foreach (var edge in work.Edges.Where(e => !e.Straight && e.Points.Count > 1))
        {
            var points = edge.Points.ConvertAll(Turn);
            points[0] = EndAt(edge.Reversed ? edge.RepTo : edge.RepFrom, points[0]);
            points[^1] = EndAt(edge.Reversed ? edge.RepFrom : edge.RepTo, points[^1]);
            parts.AddRange(points.Zip(points.Skip(1), (a, b) => a.Y <= b.Y ? (edge, a, b) : (edge, b, a)));
        }

        parts.Sort((a, b) => a.From.Y.CompareTo(b.From.Y));
        static double Side((EdgeWork Edge, SvekPoint From, SvekPoint To) part, SvekPoint p) =>
            ((part.To.X - part.From.X) * (p.Y - part.From.Y)) - ((part.To.Y - part.From.Y) * (p.X - part.From.X));
        var crossings = 0L;
        for (var i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            var k = i + 1;
            for (; k < parts.Count && parts[k].From.Y < part.To.Y; k++)
            {
                var other = parts[k];
                if (!ReferenceEquals(part.Edge, other.Edge) && Side(part, other.From) * Side(part, other.To) < 0 && Side(other, part.From) * Side(other, part.To) < 0)
                {
                    crossings++;
                }
            }

            _meter.Charge(k - i);
        }

        return crossings;
    }

    /// <summary>
    ///     Orders the entities of a side that is one node in the graph by where their links come from, so that these do not
    ///     cross before it. dagre knows only the place of the whole side.
    /// </summary>
    /// <param name="work">The scope's work, after the layout.</param>
    private void SortSides(ScopeWork work)
    {
        var rows = work.Rows.Where(r => r.Members[0].Port is not null).ToList();
        if (rows.Count == 0)
        {
            return;
        }

        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        var ways = new Dictionary<SvekNode, List<double>>(ReferenceEqualityComparer.Instance);
        foreach (var edge in work.Edges.Where(e => !e.Straight && e.Points.Count > 2))
        {
            var (first, last) = edge.Reversed ? (edge.RepTo, edge.RepFrom) : (edge.RepFrom, edge.RepTo);
            foreach (var (node, next) in new[] { (first, edge.Points[1]), (last, edge.Points[^2]) })
            {
                if (!ways.TryAdd(node, [leftToRight ? next.Y : next.X]))
                {
                    ways[node].Add(leftToRight ? next.Y : next.X);
                }
            }
        }

        foreach (var row in rows)
        {
            var ordered = row.Members.OrderBy(u => ways.TryGetValue(u.Node, out var way) ? way.Average() : leftToRight ? u.Box.Y : u.Box.X).ToList();
            var offset = 0.0;
            foreach (var (index, unit) in ordered.Index())
            {
                (unit.RowIndex, unit.RowX, unit.RowY) = (index, leftToRight ? unit.RowX : offset + unit.MarginX, leftToRight ? offset + unit.MarginY : unit.RowY);
                offset += (leftToRight ? unit.OuterHeight : unit.OuterWidth) + NodeSep;
                unit.Box = new SceneRect(row.Box.X + unit.RowX, row.Box.Y + unit.RowY, unit.Width, unit.Height);
            }
        }
    }

    /// <summary>
    ///     Orders the leaves of a scope: every leaf after the inputs and before the outputs around it, and otherwise after
    ///     those that lead to it, as far as these edges make no cycle (then as a depth-first search meets them, which is
    ///     how dagre breaks a cycle). What only follows a cycle comes after it.
    /// </summary>
    /// <param name="leaves">The leaves.</param>
    /// <param name="wishes">The graph of the edges between them; those to the inputs and outputs are added.</param>
    /// <param name="inputOf">Gets the leaf of the nearest inputs around a leaf, or null.</param>
    /// <param name="outputOf">Gets the leaf of the nearest outputs around a leaf, or null.</param>
    /// <returns>The place of every leaf in the order.</returns>
    private static Dictionary<string, int> OrderLeaves(
        IReadOnlyCollection<string> leaves,
        Graph<object, object, object> wishes,
        Func<string, string?> inputOf,
        Func<string, string?> outputOf)
    {
        foreach (var leaf in leaves)
        {
            if (inputOf(leaf) is { } input)
            {
                wishes.SetEdge(input, leaf);
            }

            if (outputOf(leaf) is { } output)
            {
                wishes.SetEdge(leaf, output);
            }
        }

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

        // The first leaf that waits for nothing. When all wait, the first one left is in a cycle or leads to one, and so
        // does every leaf that must come before it
        var ready = new PriorityQueue<string, int>(leaves.Where(l => waits[l] == (0, 0)).Select(l => (l, met[l])));
        var rest = new Queue<string>(leaves.OrderBy(l => met[l]));
        var places = new Dictionary<string, int>(StringComparer.Ordinal);
        while (rest.TryPeek(out var leaf))
        {
            if (places.ContainsKey(leaf))
            {
                rest.Dequeue();
                continue;
            }

            if (!ready.TryDequeue(out var free, out _))
            {
                for (free = leaf; waits[free].Must > 0;)
                {
                    var held = free;
                    free = wishes.Predecessors(held)!.First(l => !places.ContainsKey(l) && (inputOf(held) == l || outputOf(l) == held));
                }
            }

            places.Add(free, places.Count);
            foreach (var (after, must) in next[free])
            {
                var (musts, wish) = waits[after];
                waits[after] = must ? (musts - 1, wish) : (musts, wish - 1);
                if (waits[after] == (0, 0) && !places.ContainsKey(after))
                {
                    ready.Enqueue(after, met[after]);
                }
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

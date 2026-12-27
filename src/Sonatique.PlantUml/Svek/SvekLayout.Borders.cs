// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Dagre;
using Sonatique.PlantUml.Graphlib;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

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

    /// <summary>The space between an entity on a border and its name, when that is right of the line.</summary>
    private const double NameGap = 2;

    /// <summary>
    ///     Gets the size of an entity in the graph: that of its image, with the room for a name beside it that the space
    ///     between ranks and neighbors does not give. The image is in the middle of it. Lines with corners do not go through
    ///     the name, so they get all its room, and that for the piece of the line at the entity.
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
        if (_diagram.LineType != LineType.Curve)
        {
            // (half of the space between neighbors is free on each side)
            return leftToRight
                ? (Math.Max(width + (2 * DecorRoom), name.Width), Math.Max(height, height + (2 * ((2 * BorderRadius) + name.Height)) - NodeSep))
                : (Math.Max(width, width + (2 * (NameGap + name.Width)) - NodeSep), height + (2 * Math.Max(DecorRoom, name.Height)));
        }

        var across = name.Width + width - (2 * BorderRadius) - (leftToRight ? RankSep : 0);
        var above = height + (2 * ((2 * BorderRadius) + name.Height - (leftToRight ? NodeSep - BorderRadius : RankSep / 2)));
        return (Math.Max(width, across), Math.Max(height, above));
    }

    /// <summary>
    ///     Gets how far the name of an entity on a border stands out of its unit from left to right.
    /// </summary>
    /// <param name="unit">The unit.</param>
    /// <returns>The distances before the unit, with the name above, and after it, with the name below.</returns>
    private static (double Before, double After) ReachOf(Unit unit)
    {
        var after = (unit.Port!.Name?.Height ?? 0) - ((unit.Height - unit.Port.Image.Height) / 2);
        return ((2 * BorderRadius) + after, after);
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
        var heavy = 1 + hidden + work.SquareEdges.Count + work.Edges.Sum(e => e.Label.Weight ?? 1);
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
    ///     Decides whether a link ends at an entity on a border.
    /// </summary>
    /// <param name="edge">The edge of the link.</param>
    /// <returns>True when it does.</returns>
    private static bool IsAtBorder(EdgeWork edge) => (LeavesBelow(edge, atEnd: false) ?? LeavesBelow(edge, atEnd: true)) is not null;

    /// <summary>
    ///     Gets the side on which a link leaves an entity on a border: out of the cluster, but into it to what is inside.
    /// </summary>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>True for below it, false for above it (as from top to bottom), or null for another node.</returns>
    private static bool? LeavesBelow(EdgeWork edge, bool atEnd)
    {
        var (node, other) = atEnd ? (edge.RepTo, edge.RepFrom) : (edge.RepFrom, edge.RepTo);
        if (node is not SvekEntity { Border: { } side, Parent: { } cluster })
        {
            return null;
        }

        // (two ports of one cluster are linked inside it only from an input to an output)
        var isInside = other is SvekEntity { Border: not null } && ReferenceEquals(other.Parent, cluster)
            ? edge.RepFrom is SvekEntity { Border: BorderSide.In } && edge.RepTo is SvekEntity { Border: BorderSide.Out }
            : ReferenceEquals(other, cluster) || IsInside(other, cluster);
        return (side == BorderSide.Out) != isInside;
    }

    /// <summary>
    ///     Gives a polyline a corner in front of each port it ends at, past the names of that side, and goes straight on
    ///     from it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">Its route, which comes to the ports from the right side.</param>
    private void LeadPastNames(ScopeWork work, EdgeWork edge, List<SvekPoint> points)
    {
        foreach (var atEnd in _diagram.LineType == LineType.Polyline ? new[] { false, true } : [])
        {
            if (LeavesBelow(edge, atEnd) is not { } isBelow)
            {
                continue;
            }

            var unit = work.UnitsByNode[atEnd ? edge.RepTo : edge.RepFrom];
            var side = work.Units.Where(u => u.Parent == unit.Parent && u.Port?.Border == unit.Port!.Border).Select(u => u.Box);
            var (center, box) = (Turn(Shifted(CenterOf(unit.MainBox), atEnd ? edge.ToShift : edge.FromShift)), Turn(side.Aggregate((a, b) => a.Union(b))));
            var corner = center with { Y = isBelow ? box.Bottom : box.Y };
            while (points.Count > 1 && Turn(points[atEnd ? ^1 : 0]).Y is var y && (isBelow ? y <= corner.Y : y >= corner.Y))
            {
                points.RemoveAt(atEnd ? points.Count - 1 : 0);
            }

            points.InsertRange(atEnd ? points.Count : 0, atEnd ? [Turn(corner), Turn(center)] : [Turn(center), Turn(corner)]);
        }
    }

    /// <summary>
    ///     Leads a link between two entities on one side of a cluster past the names there. In a left to right diagram they
    ///     are between the entities, so the line leaves the border at a right angle and turns behind them.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="points">Its route: two points, or the ends with the control point of an arc.</param>
    /// <returns>The same route when no name is in its way, or the one round the names.</returns>
    private List<SvekPoint> RoundNames(ScopeWork work, EdgeWork edge, List<SvekPoint> points)
    {
        _meter.Charge(work.Units.Count);
        var curve = PointsAlong(points);
        var names = work.Units.Where(u => u.NameBox is { } name && Crosses(curve, name)).ToList();
        var (from, to) = (work.UnitsByNode.GetValueOrDefault(edge.RepFrom), work.UnitsByNode.GetValueOrDefault(edge.RepTo));
        if (names.Count == 0 || from?.Port is not { } port || to?.Port?.Border != port.Border || to?.Parent != from.Parent || _diagram.RankDir != SvekRankDir.LeftToRight)
        {
            return points;
        }

        // Outside the cluster, where no element of it is, and as much farther out than the arc as the names need
        var (a, b, side) = (points[0], points[^1], port.Border == BorderSide.Out ? 1 : -1);
        var (crossed, normal) = (Crossed(work, edge, a, b), new SvekPoint(side, 0));
        var x = a.X + (side * (Math.Abs(points[^2].X - a.X) + Clearance([.. crossed, .. names], a, normal) - Clearance(crossed, a, normal)));
        List<SvekPoint> route = [a, new(x, a.Y), new(x, b.Y), b];
        edge.LabelCenter = edge.Slot is { } slot ? BesideMiddle(PointsAlong(route), slot) : null;
        return route;
    }

    /// <summary>
    ///     Decides whether a link with corners goes round the cluster of a port: when it would come to the port from the
    ///     wrong side otherwise.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan with the ranks.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <returns>True when it does.</returns>
    private bool GoesRound(ScopeWork work, CornerPlan plan, EdgeWork edge)
    {
        if (!IsAtBorder(edge) || ReferenceEquals(edge.RepFrom, edge.RepTo))
        {
            return false;
        }

        var (from, to) = (LeavesBelow(edge, atEnd: false), LeavesBelow(edge, atEnd: true));
        return LevelOf(work, plan, edge.RepFrom).CompareTo(LevelOf(work, plan, edge.RepTo)) switch
        {
            < 0 => from == false || to == true,
            > 0 => from == true || to == false,
            _ => from is not null && to is not null && from != to,
        };
    }

    /// <summary>
    ///     Plans a route that comes to a port from the side where the port lets it in: over the rank of an upper port or
    ///     under that of a lower one, and in one column beside everything between them.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="plan">The plan with the routes of the other links; two ends are added.</param>
    /// <param name="round">The edges that go round a cluster.</param>
    /// <returns>The route, without its bends.</returns>
    private CornerRoute AroundCluster(ScopeWork work, EdgeWork edge, CornerPlan plan, HashSet<EdgeWork> round)
    {
        var (from, to) = (LevelOf(work, plan, edge.RepFrom), LevelOf(work, plan, edge.RepTo));
        var isFlipped = from > to || (from == to && LeavesBelow(edge, atEnd: false) == true);
        var (first, last) = (Math.Min(from, to), Math.Max(from, to));
        var (isOver, isUnder) = (LeavesBelow(edge, isFlipped) == false, LeavesBelow(edge, !isFlipped) == true);
        var (start, end) = (AddEnd(work, plan, edge, isFlipped, below: !isOver), AddEnd(work, plan, edge, !isFlipped, below: isUnder));
        var route = new CornerRoute(edge, isFlipped)
        {
            Upper = isFlipped ? edge.RepTo : edge.RepFrom,
            Lower = isFlipped ? edge.RepFrom : edge.RepTo,
            First = first,
            Last = last,
            Over = isOver ? start : null,
            Under = isUnder ? end : null,
        };

        // What is between the two ends: the nodes, the frames, the labels, and the other lines. Of a frame around an end it
        // is only the border, but not when the route goes round that end
        edge.LabelCenter = null;
        _meter.Charge(5L * (plan.Routes.Count + work.Units.Count + work.Compounds.Count + work.Edges.Sum(e => e.Points.Count)));
        var (top, bottom) = (isOver ? plan.Levels[first].Top : plan.Levels[first].Bottom, isUnder ? plan.Levels[last].Bottom : plan.Levels[last].Top);
        bool IsBetween(double low, double high) => low < bottom && high > top;
        var walls = new List<(double Low, double High)>();
        var taken = TakenBy(work, plan).Where(b => IsBetween(b.Y, b.Bottom)).Select(b => (b.X, b.Right)).ToList();
        foreach (var compound in work.Compounds.Where(c => c.Cluster.Image is { Padding: > 0 }))
        {
            var box = Turn(compound.Box);
            foreach (var (at, level) in new[] { (start.At, top), (end.At, bottom) })
            {
                // (the way across to a column behind the frame would go through it)
                walls.AddRange(box.Y >= level || box.Bottom <= level ? [] : box.Right <= at ? [(double.NegativeInfinity, box.Right)] : box.X >= at ? [(box.X, double.PositiveInfinity)] : []);
            }

            if (IsBetween(box.Y, box.Bottom))
            {
                var (hasUpper, hasLower) = (Holds(compound.Cluster, edge, isFlipped), Holds(compound.Cluster, edge, !isFlipped));
                var isOpen = hasUpper ? hasLower || !isOver : hasLower && !isUnder;
                taken.AddRange(isOpen ? [(box.X, box.X), (box.Right, box.Right)] : [(box.X, box.Right)]);
            }
        }

        // (a line that goes round itself is not where dagre has put it)
        foreach (var other in work.Edges.Where(e => !round.Contains(e)))
        {
            if (other is { LabelCenter: { } center, Slot: not null } && Turn(center) is var middle && TurnedSlot(other) is var size && IsBetween(middle.Y - (size.Height / 2), middle.Y + (size.Height / 2)))
            {
                taken.Add((middle.X - (size.Width / 2) - LabelOffset, middle.X + (size.Width / 2)));
            }

            taken.AddRange(_diagram.LineType == LineType.Ortho ? [] : other.Points.Select(Turn).Where(p => IsBetween(p.Y, p.Y)).Select(p => (p.X, p.X)));
        }

        taken.AddRange(plan.Routes.SelectMany(r => r.Columns.Select((c, k) => (c.At, Level: r.First + k))).Where(c => c.Level >= first && c.Level <= last).Select(c => (c.At, c.At)));

        // The shortest way, and of two such ways the one with the fewest corners
        double[] wishes = isUnder ? [start.At, end.At] : [end.At, start.At];
        double Best(IEnumerable<(double Low, double High)> bars) => wishes.Append((start.At + end.At) / 2).Select(w => Nearest(bars, w)).MinBy(x => Math.Abs(x - start.At) + Math.Abs(x - end.At));
        var place = Best(taken.Concat(walls)) is var open && double.IsFinite(open) ? open : Best(taken);
        var column = new Column(place);
        (start.Toward, end.Toward) = (place, place);
        route.Columns.AddRange(Enumerable.Range(first, last - first + 1).Select(k => k == first && !isOver ? start : k == last && !isUnder ? end : column));
        return route;
    }

    /// <summary>
    ///     Decides whether an end of a link is inside a cluster. A link that leaves the cluster at a port has no end in it.
    /// </summary>
    /// <param name="cluster">The cluster.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>True when it is.</returns>
    private static bool Holds(SvekCluster cluster, EdgeWork edge, bool atEnd) =>
        (atEnd ? edge.RepTo : edge.RepFrom) is var node && (node is SvekEntity { Border: { } side } && ReferenceEquals(node.Parent, cluster)
            ? LeavesBelow(edge, atEnd) != (side == BorderSide.Out)
            : ReferenceEquals(cluster, node) || IsInside(node, cluster));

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

        // A name is above its entity in the first half of the cluster and below it in the second one, and right of a line
        // down with corners
        foreach (var unit in units)
        {
            var (_, _, from, to) = Turn(unit.MainBox);
            unit.NameAbove = leftToRight ? from + to < low + high : unit.Port!.Border == BorderSide.In;
            unit.NameAtRight = !leftToRight && _diagram.LineType != LineType.Curve;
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

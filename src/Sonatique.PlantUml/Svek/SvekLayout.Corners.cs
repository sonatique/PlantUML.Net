// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The routes of <see cref="SvekLayout"/> that have corners (<c>skinparam linetype ortho</c> and <c>polyline</c>).
/// </summary>
/// <remarks>
///     A route with right angles goes down in the columns that dagre keeps free for it, and across only between two ranks,
///     where no element is. Links that go across at the same height would lie on each other, so each has its own track, and
///     the space between two ranks grows with its tracks. The code thinks from top to bottom: the axes of a left to right
///     diagram are swapped before and after.
/// </remarks>
internal sealed partial class SvekLayout
{
    /// <summary>The space between two tracks, and between a track and a label or a frame beside it.</summary>
    private const double TrackStep = 8;

    /// <summary>The space between the ends of two links on one side of an element, where there is room for it.</summary>
    private const double PortStep = 14;

    /// <summary>The length of the last piece of a route, so that the longest decoration (18) does not reach the corner.</summary>
    private const double DecorRoom = 22;

    /// <summary>How much further each more link from a node to itself goes.</summary>
    private const double LoopStep = 12;

    /// <summary>How far a column between two other links moves to make a link straight.</summary>
    private const double MaxSlack = 4;

    /// <summary>
    ///     Where a route goes across.
    /// </summary>
    private enum Lane
    {
        /// <summary>Between two ranks without labels between them.</summary>
        Gap,

        /// <summary>Between a rank and the labels below it.</summary>
        AboveLabels,

        /// <summary>Between the labels and the rank below them.</summary>
        BelowLabels,

        /// <summary>Close to the top of a rank, round the elements between two others of it.</summary>
        OverRank,

        /// <summary>Close to the bottom of a rank.</summary>
        UnderRank,
    }

    /// <summary>
    ///     Routes the links that need corners: all of them for right angles; for straight pieces those in a row and those
    ///     from a node to itself, as dagre has corners for the others.
    /// </summary>
    /// <param name="work">The scope's work; its units, frames and labels may move apart.</param>
    private void RouteCorners(ScopeWork work)
    {
        if (_diagram.LineType == LineType.Curve)
        {
            return;
        }

        MakeLoopRoom(work);
        if (_diagram.LineType == LineType.Polyline)
        {
            SpreadEnds(work);
        }

        var levels = LevelsOf(work);
        var sides = new Dictionary<(SvekNode Node, bool Below, bool FromInside), List<Column>>();
        var routes = new List<CornerRoute>();
        var beside = new List<(EdgeWork Edge, double Offset)>();
        var step = Math.Max(PortStep, work.Edges.Where(e => e is { Straight: true, Slot: not null }).Select(e => TurnedSlot(e).Height + TrackStep).DefaultIfEmpty(0).Max());
        foreach (var edge in work.Edges.Where(e => !e.Synthetic && !ReferenceEquals(e.RepFrom, e.RepTo)))
        {
            // (a note with a single link has a pointer in place of a short link)
            if (_pointerNotes.ContainsKey(edge.Link) && (edge.Straight || (edge.Points.Count <= 3 && !IsInRow(work, edge.RepFrom) && !IsInRow(work, edge.RepTo))))
            {
                continue;
            }

            if (IsFree(edge) || (edge.TailRow ?? edge.HeadRow) is not null)
            {
                continue;
            }

            _meter.Charge(work.Units.Count + work.Compounds.Count + edge.Points.Count + 1);
            if (edge.Straight)
            {
                var count = CountPair(work, edge);
                var offset = (count + 1) / 2 * (count % 2 == 1 ? step : -step);
                if (AcrossRow(work, edge, offset) is { } across && Crossed(work, edge, across[0], across[^1]).Count == 0)
                {
                    beside.Add((edge, offset));
                }
                else
                {
                    routes.Add(AroundRow(work, edge, levels, sides, count));
                }
            }
            else if (_diagram.LineType == LineType.Ortho)
            {
                routes.Add(DownRanks(work, edge, levels, sides));
            }
        }

        var labels = routes.Where(r => r.LabelColumn is not null).ToLookup(r => r.LabelGap, r => r.LabelBox);
        foreach (var route in routes.Where(r => r.Bends.Count == 0))
        {
            Aim(route, labels);
        }

        foreach (var side in sides.Values)
        {
            Spread([.. side.OrderBy(c => c.Toward)]);
        }

        AddBends(routes, labels);
        AssignTracks(routes);
        MakeRoom(work, routes, levels);
        PlaceTracks(work, routes, LevelsOf(work));
        foreach (var route in routes)
        {
            _meter.Charge(work.Compounds.Count + route.Bends.Count + 1);
            route.Edge.Corners = PointsOf(work, route);
        }

        foreach (var (edge, offset) in beside)
        {
            edge.Corners = AcrossRow(work, edge, offset);
        }

        foreach (var edge in work.Edges.Where(e => ReferenceEquals(e.RepFrom, e.RepTo) && (e.TailRow ?? e.HeadRow) is null))
        {
            edge.Corners = Loop(work, edge);
        }
    }

    /// <summary>
    ///     Swaps the axes of a point in a left to right diagram.
    /// </summary>
    /// <param name="p">The point.</param>
    /// <returns>The point as from top to bottom, or back.</returns>
    private SvekPoint Turn(SvekPoint p) => _diagram.RankDir == SvekRankDir.LeftToRight ? new SvekPoint(p.Y, p.X) : p;

    /// <summary>
    ///     Swaps the axes of a rectangle in a left to right diagram.
    /// </summary>
    /// <param name="r">The rectangle.</param>
    /// <returns>The rectangle as from top to bottom, or back.</returns>
    private SceneRect Turn(SceneRect r) => _diagram.RankDir == SvekRankDir.LeftToRight ? Swap(r) : r;

    /// <summary>
    ///     Swaps the axes of a rectangle.
    /// </summary>
    /// <param name="r">The rectangle.</param>
    /// <returns>The rectangle.</returns>
    private static SceneRect Swap(SceneRect r) => new(r.Y, r.X, r.Height, r.Width);

    /// <summary>
    ///     Gets the size of the label slot of an edge.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>The size, zero without a slot, as a rectangle at the origin.</returns>
    private SceneRect TurnedSlot(EdgeWork edge) => edge.Slot is { } slot ? Turn(new SceneRect(0, 0, slot.Width, slot.Height)) : default;

    /// <summary>
    ///     Gets the outline that a route ends on.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>The outline; the box of a compound cluster, in which the route is cut later.</returns>
    private (ClipShape Shape, SceneRect Box) TurnedOutline(ScopeWork work, SvekNode node)
    {
        var (shape, box) = OutlineOf(work, node) ?? (ClipShape.Rectangle, work.Compounds.First(c => ReferenceEquals(c.Cluster, node)).Box);
        return (shape, Turn(box));
    }

    /// <summary>
    ///     Gets where a column goes into an outline and out of it.
    /// </summary>
    /// <param name="shape">The shape.</param>
    /// <param name="box">The box of the outline.</param>
    /// <param name="x">The column.</param>
    /// <returns>The top and the bottom of the outline there.</returns>
    private static (double Top, double Bottom) Extent(ClipShape shape, SceneRect box, double x)
    {
        var (rx, ry) = (box.Width / 2, box.Height / 2);
        var t = rx > 0 ? Math.Min(1, Math.Abs(x - box.X - rx) / rx) : 0;
        var half = shape switch
        {
            ClipShape.Ellipse => ry * Math.Sqrt(1 - (t * t)),
            ClipShape.Diamond => ry * (1 - t),
            _ => ry,
        };
        return (box.Y + ry - half, box.Y + ry + half);
    }

    /// <summary>
    ///     Gets the ranks that have elements in them, from the top.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <returns>The top and the bottom of each.</returns>
    private List<(double Top, double Bottom)> LevelsOf(ScopeWork work)
    {
        var boxes = work.Units.Where(u => u.Row is null).Select(u => u.Box).Concat(work.Rows.Select(RowBounds))
            .Concat(work.Compounds.Select(c => c.AnchorPoint).OfType<SvekPoint>().Select(a => new SceneRect(a.X, a.Y, 0, 0)))
            .Select(Turn).OrderBy(b => b.Y);
        var levels = new List<(double Top, double Bottom)>();
        _meter.Charge(work.Units.Count + work.Compounds.Count);
        foreach (var box in boxes)
        {
            // (a rank can touch the next one)
            if (levels.Count > 0 && (box.Y < levels[^1].Bottom - 0.01 || box.Y < levels[^1].Top + 0.01))
            {
                levels[^1] = (levels[^1].Top, Math.Max(levels[^1].Bottom, box.Bottom));
            }
            else
            {
                levels.Add((box.Y, box.Bottom));
            }
        }

        return levels;
    }

    /// <summary>
    ///     Finds the rank at a height.
    /// </summary>
    /// <param name="levels">The ranks.</param>
    /// <param name="y">The height.</param>
    /// <returns>The index of the last rank that starts at it or above it.</returns>
    private static int LevelAt(List<(double Top, double Bottom)> levels, double y)
    {
        var (low, high) = (0, levels.Count - 1);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            (low, high) = levels[middle].Top <= y ? (middle, high) : (low, middle - 1);
        }

        return low;
    }

    /// <summary>
    ///     Gets the height in the middle of the node that a link ends at: that of its rank.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>The height.</returns>
    private double MiddleOf(ScopeWork work, SvekNode node)
    {
        if (work.UnitsByNode.TryGetValue(node, out var unit))
        {
            var box = Turn(unit.Box);
            return box.Y + (box.Height / 2);
        }

        return AnchorOf(work, node).Y;
    }

    /// <summary>
    ///     Gets the place in a compound cluster where dagre ends its links.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="cluster">The cluster.</param>
    /// <returns>The place.</returns>
    private SvekPoint AnchorOf(ScopeWork work, SvekNode cluster) => Turn(work.Compounds.First(c => ReferenceEquals(c.Cluster, cluster)).AnchorPoint!.Value);

    /// <summary>
    ///     Adds the end of a link to a side of a node.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="sides">The ends on every side.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <param name="below">Whether the link ends at its bottom, else at its top.</param>
    /// <returns>The end, in the middle of the side.</returns>
    private Column AddEnd(ScopeWork work, Dictionary<(SvekNode Node, bool Below, bool FromInside), List<Column>> sides, EdgeWork edge, bool atEnd, bool below)
    {
        var (node, other) = atEnd ? (edge.RepTo, edge.RepFrom) : (edge.RepFrom, edge.RepTo);

        // (a round outline is nearly upright at its sides, and a diamond has its corner in the middle)
        var (shape, box) = TurnedOutline(work, node);
        var inset = shape switch
        {
            ClipShape.Rectangle => Math.Min(10, box.Width / 4),
            ClipShape.Ellipse => box.Width * 0.2,
            _ => box.Width * 0.35,
        };
        var (min, max) = (box.X + inset, box.Right - inset);
        var spare = shape == ClipShape.Rectangle ? 0 : inset * 0.8;
        var isFromInside = node is SvekCluster cluster && IsInside(other, cluster);
        if (isFromInside)
        {
            // (dagre has kept a place in the frame for the links from its content)
            var x = AnchorOf(work, node).X;
            (min, max, spare) = (x - MaxSlack, x + MaxSlack, 0);
        }

        var hasLabel = (atEnd ? edge.Link.HeadLabel : edge.Link.TailLabel) is not null;
        var end = new Column((min + max) / 2, min, max) { Room = hasLabel ? Math.Max(PortStep, EndRoom(edge.Link, atEnd).Width) : PortStep, Spare = spare };
        if (!sides.TryGetValue((node, below, isFromInside), out var side))
        {
            sides[(node, below, isFromInside)] = side = [];
        }

        side.Add(end);
        return end;
    }

    /// <summary>
    ///     Gets the straight line between two neighbors of a row, or one beside it for a further link between them.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="offset">How far the line is from the middle.</param>
    /// <returns>The line, or null when the two nodes do not face each other there.</returns>
    private List<SvekPoint>? AcrossRow(ScopeWork work, EdgeWork edge, double offset)
    {
        var (from, to) = (TurnedOutline(work, edge.RepFrom), TurnedOutline(work, edge.RepTo));
        var (low, high) = (Math.Max(from.Box.Y, to.Box.Y), Math.Min(from.Box.Bottom, to.Box.Bottom));
        var y = ((low + high) / 2) + offset;
        if (y < low + 4 || y > high - 4)
        {
            return null;
        }

        var toRight = from.Box.X < to.Box.X;
        var (start, end) = (Extent(from.Shape, Swap(from.Box), y), Extent(to.Shape, Swap(to.Box), y));
        return [Turn(new SvekPoint(toRight ? start.Bottom : start.Top, y)), Turn(new SvekPoint(toRight ? end.Top : end.Bottom, y))];
    }

    /// <summary>
    ///     Plans a route between two nodes of a row over or under those between them.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="levels">The ranks.</param>
    /// <param name="sides">The ends on every side; two are added.</param>
    /// <param name="count">How many links between the two nodes have a route; every second one goes under the row.</param>
    /// <returns>The route.</returns>
    private CornerRoute AroundRow(ScopeWork work, EdgeWork edge, List<(double Top, double Bottom)> levels, Dictionary<(SvekNode Node, bool Below, bool FromInside), List<Column>> sides, int count)
    {
        var isBelow = count % 2 == 1;
        var (from, to) = (AddEnd(work, sides, edge, atEnd: false, isBelow), AddEnd(work, sides, edge, atEnd: true, isBelow));

        // (of two links between the same nodes the second goes round the first)
        var turn = count * Math.Sign(to.At - from.At) * 0.001;
        (from.Toward, to.Toward) = (to.At - turn, from.At + turn);
        var level = LevelAt(levels, MiddleOf(work, edge.RepFrom));
        var route = new CornerRoute(edge, isFlipped: false) { Upper = edge.RepFrom, Lower = edge.RepTo, First = level, Last = level };
        route.Columns.AddRange([from, to]);
        route.Bends.Add(new Bend(from, to, level, isBelow ? Lane.UnderRank : Lane.OverRank) { LabelHeight = edge.Slot is null ? 0 : TurnedSlot(edge).Height + LabelClearance });
        return route;
    }

    /// <summary>
    ///     Plans a route from rank to rank: through the columns that dagre keeps free in the ranks between its ends, and
    ///     the one left of its label.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="levels">The ranks.</param>
    /// <param name="sides">The ends on every side; two are added.</param>
    /// <returns>The route, without its bends.</returns>
    private CornerRoute DownRanks(ScopeWork work, EdgeWork edge, List<(double Top, double Bottom)> levels, Dictionary<(SvekNode Node, bool Below, bool FromInside), List<Column>> sides)
    {
        var (first, last) = (LevelAt(levels, MiddleOf(work, edge.RepFrom)), LevelAt(levels, MiddleOf(work, edge.RepTo)));
        var isFlipped = first > last;
        var (upper, lower) = isFlipped ? (edge.RepTo, edge.RepFrom) : (edge.RepFrom, edge.RepTo);
        var label = edge.LabelCenter is { } center ? Turn(center) : (SvekPoint?)null;
        edge.LabelCenter = null;
        var route = new CornerRoute(edge, isFlipped) { Upper = upper, Lower = lower, First = Math.Min(first, last), Last = Math.Max(first, last) };
        if (first == last)
        {
            var (a, b) = (AddEnd(work, sides, edge, isFlipped, below: false), AddEnd(work, sides, edge, !isFlipped, below: false));
            (a.Toward, b.Toward) = (b.At, a.At);
            route.Columns.AddRange([a, b]);
            route.Bends.Add(new Bend(a, b, first, Lane.OverRank));
            return route;
        }

        var (start, end) = (AddEnd(work, sides, edge, isFlipped, below: true), AddEnd(work, sides, edge, !isFlipped, below: false));
        var inRanks = new Dictionary<int, Column>();
        foreach (var point in edge.Points.Skip(1).SkipLast(1).Select(Turn).OrderBy(p => p.Y))
        {
            var level = LevelAt(levels, point.Y);
            var column = new Column(point.X, point.X, point.X);
            var isInRank = level > route.First && level < route.Last && point.Y <= levels[level].Bottom;
            if (label is { } l && Math.Abs(point.Y - l.Y) < 1 && level >= route.First && level < route.Last)
            {
                // The label stands beside its column, where dagre has kept the room for it
                var size = TurnedSlot(edge);
                edge.LabelCenter = Beside(edge, point);
                route.LabelBox = new SceneRect(point.X, point.Y - (size.Height / 2), LabelOffset + size.Width, size.Height);
                if (!isInRank)
                {
                    (route.LabelGap, route.LabelColumn) = (level, column);
                    continue;
                }
            }
            else
            {
                (column.First, column.Last) = (point.X - MaxSlack, point.X + MaxSlack);
            }

            (isInRank ? inRanks : route.Spares).TryAdd(level, column);
        }

        route.Columns.Add(start);
        for (var level = route.First + 1; level < route.Last; level++)
        {
            // (a square of elements can stand beside two ranks, which are one here)
            route.Columns.Add(inRanks.GetValueOrDefault(level) ?? new Column(route.Columns[^1].At, route.Columns[^1].At, route.Columns[^1].At));
        }

        route.Columns.Add(end);
        return route;
    }

    /// <summary>
    ///     Finds where a route goes from its two ends: to the next column of it, but past the labels first.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="labels">The labels between the ranks, by the rank above.</param>
    private static void Aim(CornerRoute route, ILookup<int, SceneRect> labels)
    {
        Column Next(int gap, Column other) => gap == route.LabelGap ? route.LabelColumn!
            : labels[gap].Any() && route.Spares.TryGetValue(gap, out var spare) ? spare : other;
        var (start, end) = (route.Columns[0], route.Columns[^1]);
        (start.Toward, end.Toward) = (Next(route.First, route.Columns[1]).At, Next(route.Last - 1, route.Columns[^2]).At);
        var (min, max) = (Math.Max(start.Min, end.Min), Math.Min(start.Max, end.Max));
        if (start.Toward == end.At && end.Toward == start.At && min <= max)
        {
            // (one straight line)
            (start.Toward, end.Toward) = ((min + max) / 2, (min + max) / 2);
        }
    }

    /// <summary>
    ///     Gives the ends of the links on one side of a node their places: each as near to where its link goes as the
    ///     others allow, in that order, so that the links do not cross at the node.
    /// </summary>
    /// <param name="side">The ends in the order of where their links go.</param>
    private void Spread(List<Column> side)
    {
        _meter.Charge(side.Count);
        var (min, max) = (side[0].Min, side[0].Max);

        // (many ends take more of a round or pointed outline)
        var more = Math.Clamp(((PortStep / 2 * (side.Count - 1)) - (max - min)) / 2, 0, side[0].Spare);
        (min, max) = (min - more, max + more);
        var step = side.Count > 1 ? Math.Min(side.Max(c => c.Room), (max - min) / (side.Count - 1)) : 0;
        var last = min - step;
        foreach (var end in side)
        {
            last = end.At = Math.Max(Math.Clamp(end.Toward, min, max), last + step);
        }

        // (a little more where that makes a link straight)
        var slack = Math.Min(MaxSlack, (max - min) / 10);
        last = max + step;
        for (var k = side.Count - 1; k >= 0; k--)
        {
            last = side[k].At = Math.Min(side[k].At, last - step);
            (side[k].First, side[k].Last, side[k].Space) = (min - slack, max + slack, Math.Max(step / 2, Math.Min(step, MaxSlack)));
            (side[k].Before, side[k].After) = (k > 0 ? side[k - 1] : null, k < side.Count - 1 ? side[k + 1] : null);
        }
    }

    /// <summary>
    ///     Gives every route its bends: one in each space between two ranks where its column changes, or two where it
    ///     passes beside labels.
    /// </summary>
    /// <param name="routes">The routes.</param>
    /// <param name="labels">The labels between the ranks, by the rank above.</param>
    private void AddBends(List<CornerRoute> routes, ILookup<int, SceneRect> labels)
    {
        foreach (var route in routes.Where(r => r.Bends.Count == 0))
        {
            for (var k = 0; k + 1 < route.Columns.Count; k++)
            {
                var gap = route.First + k;
                var (from, to) = (route.Columns[k], route.Columns[k + 1]);
                _meter.Charge(labels[gap].Count() + 1);
                bool IsClear(double x) => !labels[gap].Any(l => x > l.X - TrackStep && x < l.Right + TrackStep);
                if (route.LabelColumn is { } own && gap == route.LabelGap)
                {
                    route.Add(from, own, gap, Lane.AboveLabels);
                    route.Add(own, to, gap, Lane.BelowLabels);
                }
                else if (!labels[gap].Any())
                {
                    route.Add(from, to, gap, Lane.Gap);
                }
                else if (IsClear(to.At) || !route.Spares.TryGetValue(gap, out var spare))
                {
                    route.Add(from, to, gap, Lane.AboveLabels);
                }
                else if (IsClear(from.At))
                {
                    route.Add(from, to, gap, Lane.BelowLabels);
                }
                else
                {
                    route.Add(from, spare, gap, Lane.AboveLabels);
                    route.Add(spare, to, gap, Lane.BelowLabels);
                }
            }
        }
    }

    /// <summary>
    ///     Gives the bends of every lane their tracks, so that no two lie on each other. A route to the right is above the
    ///     ones that start left of it, and a route to the left above the ones that start right of it: so they do not cross.
    /// </summary>
    /// <param name="routes">The routes.</param>
    private void AssignTracks(List<CornerRoute> routes)
    {
        foreach (var lane in routes.SelectMany(r => r.Bends).GroupBy(b => (b.Gap, b.Lane)))
        {
            var ordered = lane.Key.Lane is Lane.OverRank or Lane.UnderRank
                ? lane.OrderBy(b => b.Right - b.Left).ToList()
                : FromAboveFirst([.. lane.OrderBy(b => b.From.At < b.To.At ? 0 : 1).ThenBy(b => b.From.At < b.To.At ? -b.From.At : b.From.At)]);
            for (var k = 0; k < ordered.Count; k++)
            {
                _meter.Charge(k + 1);
                for (var i = 0; i < k; i++)
                {
                    if (ordered[i].Left < ordered[k].Right + TrackStep && ordered[k].Left < ordered[i].Right + TrackStep)
                    {
                        ordered[k].Track = Math.Max(ordered[k].Track, ordered[i].Track + 1);
                    }
                }
            }

            // The label of a link round a rank stands above its track (right of it in a left to right diagram)
            var isOutside = (lane.Key.Lane == Lane.OverRank) == (_diagram.RankDir != SvekRankDir.LeftToRight);
            var depth = 0.0;
            foreach (var track in ordered.GroupBy(b => b.Track).OrderBy(g => g.Key))
            {
                var label = track.Max(b => b.LabelHeight);
                foreach (var bend in track)
                {
                    bend.Depth = isOutside ? depth : depth + label;
                }

                depth += label + TrackStep;
            }
        }
    }

    /// <summary>
    ///     Puts a bend that comes from above in a column before the one that goes on down in the same column, so that the two
    ///     do not lie on each other there.
    /// </summary>
    /// <param name="bends">The bends of a lane in the order of their tracks.</param>
    /// <returns>The bends in the new order.</returns>
    private List<Bend> FromAboveFirst(List<Bend> bends)
    {
        var ordered = new List<Bend>(bends.Count);
        var placed = new HashSet<Bend>();
        foreach (var bend in bends)
        {
            _meter.Charge(bends.Count);
            ordered.AddRange(bends.Where(b => b != bend && Math.Abs(b.From.At - bend.To.At) < MaxSlack && !placed.Contains(b) && !placed.Contains(bend)).ToList().Where(placed.Add));
            if (placed.Add(bend))
            {
                ordered.Add(bend);
            }
        }

        return ordered;
    }

    /// <summary>
    ///     Gets the space between two ranks that is free for tracks: past the ends of the links with their decorations and
    ///     labels, and past the borders of the frames.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="routes">The routes.</param>
    /// <param name="levels">The ranks.</param>
    /// <returns>For each space the limits and those of the labels in it; the last one is below the last rank.</returns>
    private List<GapRoom> RoomsOf(ScopeWork work, List<CornerRoute> routes, List<(double Top, double Bottom)> levels)
    {
        var rooms = levels.Select((l, k) => new GapRoom { Top = l.Bottom, Bottom = k + 1 < levels.Count ? levels[k + 1].Top : double.PositiveInfinity }).ToList();
        var ends = new Dictionary<SvekNode, (double Above, double Below)>(ReferenceEqualityComparer.Instance);
        _meter.Charge(routes.Sum(r => r.Bends.Count + 1));
        foreach (var route in routes)
        {
            var link = route.Edge.Link;
            var (atUpper, atLower) = (EndRoom(link, atEnd: route.IsFlipped).Height, EndRoom(link, atEnd: !route.IsFlipped).Height);
            if (route.Bends is [{ Lane: Lane.UnderRank } under])
            {
                rooms[under.Gap].Under = Math.Max(rooms[under.Gap].Under, Math.Max(atUpper, atLower));
                continue;
            }

            if (route.Bends is [{ Lane: Lane.OverRank } over])
            {
                rooms[over.Gap].Over = Math.Max(rooms[over.Gap].Over, Math.Max(atUpper, atLower));
                continue;
            }

            rooms[route.First].AfterRank = Math.Max(rooms[route.First].AfterRank, atUpper);
            rooms[route.Last - 1].BeforeRank = Math.Max(rooms[route.Last - 1].BeforeRank, atLower);
            ends[route.Upper] = ends.GetValueOrDefault(route.Upper) is var u ? (u.Above, Math.Max(u.Below, atUpper)) : default;
            ends[route.Lower] = ends.GetValueOrDefault(route.Lower) is var l ? (Math.Max(l.Above, atLower), l.Below) : default;
            if (route.LabelColumn is not null)
            {
                var room = rooms[route.LabelGap];
                var center = Turn(route.Edge.LabelCenter!.Value).Y;
                (room.LabelsTop, room.LabelsBottom) = (Math.Min(room.LabelsTop, center - (route.LabelBox.Height / 2)), Math.Max(room.LabelsBottom, center + (route.LabelBox.Height / 2)));
            }
        }

        foreach (var bend in routes.SelectMany(r => r.Bends))
        {
            var room = rooms[bend.Gap];
            var depth = bend.Depth + bend.LabelHeight + TrackStep;
            if (bend.Lane == Lane.UnderRank)
            {
                room.UnderDepth = Math.Max(room.UnderDepth, room.Under + depth);
                room.AfterRank = Math.Max(room.AfterRank, room.UnderDepth);
            }
            else if (bend.Lane == Lane.OverRank)
            {
                room.OverDepth = Math.Max(room.OverDepth, room.Over + depth);
                if (bend.Gap > 0)
                {
                    rooms[bend.Gap - 1].BeforeRank = Math.Max(rooms[bend.Gap - 1].BeforeRank, room.OverDepth);
                }
            }
        }

        foreach (var compound in work.Compounds)
        {
            // (what starts or ends in a space between two ranks)
            var box = Turn(compound.Box);
            var (above, below) = ends.GetValueOrDefault(compound.Cluster);
            var last = rooms[LevelAt(levels, box.Bottom)];
            if (box.Bottom >= last.Top && box.Bottom < last.Bottom)
            {
                last.LastFrame = Math.Max(last.LastFrame, box.Bottom);
                last.FrameEnd = Math.Max(last.FrameEnd, box.Bottom + Math.Max(TrackStep, below));
            }

            var first = LevelAt(levels, box.Y);
            if (box.Y >= rooms[first].Top)
            {
                rooms[first].FrameStart = Math.Min(rooms[first].FrameStart, box.Y - Math.Max(TrackStep, above));
            }
        }

        return rooms;
    }

    /// <summary>
    ///     Gets the room that the last piece of a route needs for the decoration and the label at its end.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>The length of the piece when it goes across, and when it goes down.</returns>
    private (double Width, double Height) EndRoom(SvekLink link, bool atEnd)
    {
        var (decor, label) = atEnd ? (link.HeadDecor, link.HeadLabel) : (link.TailDecor, link.TailLabel);
        var room = decor == LinkDecor.None ? TrackStep : DecorRoom;
        if (label is null)
        {
            return (room, room);
        }

        var text = Measure(label, SkinElement.SvekArrow, link.Location, TextMode.Full);
        var size = Turn(new SceneRect(0, 0, text.Width, text.Height));
        return (Math.Max(room, size.Width + TrackStep), Math.Max(room, size.Height + TrackStep));
    }

    /// <summary>
    ///     Moves the ranks apart where the tracks between them need more room, from the last space to the first.
    /// </summary>
    /// <param name="work">The scope's work; everything below a space that grows moves down.</param>
    /// <param name="routes">The routes.</param>
    /// <param name="levels">The ranks.</param>
    private void MakeRoom(ScopeWork work, List<CornerRoute> routes, List<(double Top, double Bottom)> levels)
    {
        if (routes.Count == 0)
        {
            return;
        }

        var rooms = RoomsOf(work, routes, levels);
        var tracks = routes.SelectMany(r => r.Bends).GroupBy(b => (b.Gap, b.Lane)).ToDictionary(g => g.Key, g => g.Max(b => b.Depth));
        for (var k = 0; k + 1 < levels.Count; k++)
        {
            // (the links round two ranks can fill the space between them without one that goes across there)
            if (rooms[k].UnderDepth > 0 || rooms[k + 1].OverDepth > 0)
            {
                tracks.TryAdd((k, Lane.Gap), 0);
            }
        }

        var isVertical = _diagram.RankDir != SvekRankDir.LeftToRight;
        for (var k = levels.Count - 1; k >= 0; k--)
        {
            _meter.Charge(work.Compounds.Count + 1);
            var room = rooms[k];
            foreach (var lane in new[] { Lane.BelowLabels, Lane.AboveLabels, Lane.Gap })
            {
                if (tracks.TryGetValue((k, lane), out var depth) && room.Of(lane) is var (low, high) && depth > high - low)
                {
                    // (a rank with only the place of a frame in it has no height, and must not move down itself)
                    var line = lane == Lane.BelowLabels ? room.LabelsBottom : room.LastFrame > room.Top ? room.LastFrame + 0.1 : Math.Max(room.Top - 0.1, levels[k].Top);
                    Band(work, isVertical, line, depth - (high - low));
                }
            }

            // The links round a rank stay in the frames around it, below their titles
            var frames = work.Compounds.Select(c => (Box: Turn(c.Box), Header: isVertical ? c.Cluster.Image?.HeaderHeight ?? 0 : 0)).ToList();
            var end = frames.Where(f => f.Box.Y < levels[k].Top && f.Box.Bottom >= room.Top && f.Box.Bottom < room.Bottom).Select(f => f.Box.Bottom).DefaultIfEmpty(double.PositiveInfinity).Min();
            if (room.UnderDepth > end - room.Top)
            {
                Band(work, isVertical, room.Top + 0.5, room.UnderDepth - (end - room.Top));
            }

            var start = frames.Where(f => f.Box.Bottom > levels[k].Bottom && f.Box.Y <= levels[k].Top && (k == 0 || f.Box.Y > levels[k - 1].Bottom)).Select(f => f.Box.Y + f.Header).DefaultIfEmpty(double.NegativeInfinity).Max();
            if (room.OverDepth > levels[k].Top - start)
            {
                Band(work, isVertical, levels[k].Top - 0.5, room.OverDepth - (levels[k].Top - start));
            }
        }
    }

    /// <summary>
    ///     Gives every bend its height: the tracks of a lane in the middle of it, those around a rank close to it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="routes">The routes.</param>
    /// <param name="levels">The ranks, after they moved apart.</param>
    private void PlaceTracks(ScopeWork work, List<CornerRoute> routes, List<(double Top, double Bottom)> levels)
    {
        var rooms = RoomsOf(work, routes, levels);
        foreach (var lane in routes.SelectMany(r => r.Bends).GroupBy(b => (b.Gap, b.Lane)))
        {
            var room = rooms[lane.Key.Gap];
            var (first, step) = (0.0, 1);
            switch (lane.Key.Lane)
            {
                case Lane.OverRank:
                    (first, step) = (levels[lane.Key.Gap].Top - room.Over, -1);
                    break;
                case Lane.UnderRank:
                    first = levels[lane.Key.Gap].Bottom + room.Under;
                    break;
                default:
                    var (low, high) = room.Of(lane.Key.Lane);
                    first = ((low + high) / 2) - (lane.Max(b => b.Depth) / 2);
                    break;
            }

            foreach (var bend in lane)
            {
                bend.Y = first + (bend.Depth * step);
            }
        }
    }

    /// <summary>
    ///     Gets the points of a planned route.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="route">The route.</param>
    /// <returns>The points from the first end of the link to the second.</returns>
    private List<SvekPoint> PointsOf(ScopeWork work, CornerRoute route)
    {
        double EndOf(SvekNode node, Column column, bool below)
        {
            var (shape, box) = TurnedOutline(work, node);
            var (top, bottom) = Extent(shape, box, column.At);
            return !work.UnitsByNode.ContainsKey(node) ? MiddleOf(work, node) : below ? bottom : top;
        }

        var (start, end) = (route.Columns[0], route.Columns[^1]);
        var lane = route.Bends.Count > 0 ? route.Bends[0].Lane : Lane.Gap;
        var points = new List<SvekPoint> { new(start.At, EndOf(route.Upper, start, below: lane != Lane.OverRank)) };
        foreach (var bend in route.Bends)
        {
            points.Add(new SvekPoint(bend.From.At, bend.Y));
            points.Add(new SvekPoint(bend.To.At, bend.Y));
        }

        points.Add(new SvekPoint(end.At, EndOf(route.Lower, end, below: lane == Lane.UnderRank)));
        if (route.IsFlipped)
        {
            points.Reverse();
        }

        return points.ConvertAll(Turn);
    }

    /// <summary>
    ///     Makes room for the links from the nodes to themselves: dagre keeps the room for their labels only.
    /// </summary>
    /// <param name="work">The scope's work; everything right of a node with such links can move.</param>
    private void MakeLoopRoom(ScopeWork work)
    {
        foreach (var loops in work.Edges.Where(e => ReferenceEquals(e.RepFrom, e.RepTo) && work.UnitsByNode.ContainsKey(e.RepFrom)).GroupBy(e => work.UnitsByNode[e.RepFrom]))
        {
            _meter.Charge(work.Units.Count + work.Compounds.Count);
            var box = Turn(loops.Key.Box);
            var need = loops.Max(e => LoopReach(e) + TurnedSlot(e).Width) + (LoopStep * (loops.Count() - 1)) + TrackStep;
            var next = work.Units.Select(u => Turn(u.Box)).Concat(work.Compounds.Select(c => Turn(c.Box)))
                .Where(b => b.Y < box.Bottom && b.Bottom > box.Y && b.Right > box.Right)
                .Select(b => b.X >= box.Right ? b.X : b.Right).DefaultIfEmpty(double.PositiveInfinity).Min();
            if (box.Right + need > next)
            {
                Band(work, _diagram.RankDir == SvekRankDir.LeftToRight, box.Right, box.Right + need - next);
            }
        }

        // (a label right of such a node moves also when its line passes left of the node and does not)
        foreach (var edge in work.Edges.Where(e => e.LabelCenter is not null && !e.Straight))
        {
            _meter.Charge(edge.Points.Count);
            var y = Turn(edge.LabelCenter!.Value).Y;
            foreach (var point in edge.Points.Select(Turn).Where(p => Math.Abs(p.Y - y) < 1).Take(1))
            {
                edge.LabelCenter = Beside(edge, point);
            }
        }
    }

    /// <summary>
    ///     Gets the place of a label beside the point of its line that dagre has made for it.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="point">The point, as from top to bottom.</param>
    /// <returns>The center of the label.</returns>
    private SvekPoint Beside(EdgeWork edge, SvekPoint point) => Turn(point with { X = point.X + LabelOffset + (TurnedSlot(edge).Width / 2) });

    /// <summary>
    ///     Decides whether a node stands in a row with others.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>True when it does.</returns>
    private static bool IsInRow(ScopeWork work, SvekNode node) => work.UnitsByNode.GetValueOrDefault(node)?.Row is not null;

    /// <summary>
    ///     Gets the two nodes that an edge connects, in the same order for both directions.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>The names of the nodes.</returns>
    private (string First, string Second) PairOf(EdgeWork edge)
    {
        var (from, to) = (_ids[edge.RepFrom], _ids[edge.RepTo]);
        return string.CompareOrdinal(from, to) <= 0 ? (from, to) : (to, from);
    }

    /// <summary>
    ///     Gives the links their own places on a side of a node that has several links to the same other node: all go to
    ///     the middle of a node otherwise, and those would lie on each other near it. They keep their order.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private void SpreadEnds(ScopeWork work)
    {
        var edges = work.Edges.Where(e => !e.Synthetic && !e.Straight && (e.TailRow ?? e.HeadRow) is null && !ReferenceEquals(e.RepFrom, e.RepTo) && e.Points.Count > 1).ToList();
        _meter.Charge(edges.Sum(e => e.Points.Count) + 1);
        var parallel = edges.GroupBy(PairOf).Where(AreClose).SelectMany(p => p).ToHashSet();
        foreach (var side in edges.SelectMany(e => new[] { EndOf(e, atEnd: false), EndOf(e, atEnd: true) }).GroupBy(e => (e.Node, e.IsBelow)).Where(s => s.Any(e => parallel.Contains(e.Edge))))
        {
            var ends = side.OrderBy(e => e.Next.X).ToList();

            // (the links to a frame go to a place in it that can be near its border)
            var box = TurnedOutline(work, side.Key.Node).Box;
            var middle = work.UnitsByNode.ContainsKey(side.Key.Node) ? CenterOf(box).X : AnchorOf(work, side.Key.Node).X;
            var room = Math.Max(0, Math.Min(middle - box.X, box.Right - middle));
            var step = Math.Min(PortStep, room * 1.2 / Math.Max(1, ends.Count - 1));
            for (var k = 0; k < ends.Count; k++)
            {
                var (edge, shift) = (ends[k].Edge, Turn(new SvekPoint((k - ((ends.Count - 1) / 2.0)) * step, 0)));
                (edge.FromShift, edge.ToShift) = ends[k].IsSecond ? (edge.FromShift, shift) : (shift, edge.ToShift);
            }
        }

        (EdgeWork Edge, bool IsSecond, SvekNode Node, SvekPoint Next, bool IsBelow) EndOf(EdgeWork edge, bool atEnd)
        {
            var node = atEnd ? edge.RepTo : edge.RepFrom;
            var next = Turn(atEnd != edge.Reversed ? edge.Points[^2] : edge.Points[1]);
            return (edge, atEnd, node, next, next.Y > MiddleOf(work, node));
        }

        bool AreClose(IGrouping<(string, string), EdgeWork> pair)
        {
            // (at a row all go through one point in front of their node)
            var places = pair.Select(e => e.Points.Average(p => Turn(p).X)).Order().ToList();
            return places.Count > 1 && (IsInRow(work, pair.First().RepFrom) || IsInRow(work, pair.First().RepTo) || places.Skip(1).Zip(places).Any(p => p.First - p.Second < 2 * PortStep));
        }
    }

    /// <summary>
    ///     Gets how far a link from a node to itself goes from the node.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>The distance, enough for the decorations and labels at its ends.</returns>
    private double LoopReach(EdgeWork edge) => Math.Max(DecorRoom, Math.Max(EndRoom(edge.Link, atEnd: false).Width, EndRoom(edge.Link, atEnd: true).Width));

    /// <summary>
    ///     Gets the route of a link from a node to itself: a rectangle beside the node, larger for each further one,
    ///     or one inside a frame.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge; its label goes beside the rectangle.</param>
    /// <returns>The route.</returns>
    private List<SvekPoint> Loop(ScopeWork work, EdgeWork edge)
    {
        var node = edge.RepFrom;
        var size = TurnedSlot(edge);
        var all = work.Edges.Where(e => ReferenceEquals(e.RepFrom, node) && ReferenceEquals(e.RepTo, node)).ToList();
        var loops = all.IndexOf(edge);
        double start, middle, half, right;
        _meter.Charge(work.Edges.Count);
        if (work.UnitsByNode.ContainsKey(node))
        {
            var (shape, box) = TurnedOutline(work, node);
            var least = Math.Min(box.Height / 4, 12);
            middle = box.Y + (box.Height / 2);

            // (the ends of three or more are all equally far from each other)
            half = all.Count > 2 ? box.Height * (loops + 0.5) / (2 * all.Count) : least + (((box.Height / 2) - least) * loops / 2);
            start = Extent(shape, Swap(box), middle - half).Bottom;
            right = box.Right + LoopReach(edge) + (LoopStep * loops);
        }
        else
        {
            // (in the frame, where dagre has kept a place for it)
            (start, middle) = AnchorOf(work, node);
            half = TrackStep * (loops + 1);
            right = Math.Max(start + LoopReach(edge) + (LoopStep * loops), edge.Points.Select(p => Turn(p).X).DefaultIfEmpty(start).Max());
        }

        edge.LabelCenter = edge.Slot is null ? null : Turn(new SvekPoint(right + LabelClearance + (size.Width / 2), middle));
        return new List<SvekPoint> { new(start, middle - half), new(right, middle - half), new(right, middle + half), new(start, middle + half) }.ConvertAll(Turn);
    }

    /// <summary>
    ///     Gets the places for a label beside the pieces of a route with corners, the nearest first. Their
    ///     number has a limit, so that many labels do not use up the layout work.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="box">The box of the label.</param>
    /// <returns>How far the label moves to each.</returns>
    private IEnumerable<SvekPoint> PlacesAlong(List<SvekPoint> route, SceneRect box)
    {
        var (halfWidth, halfHeight) = ((box.Width / 2) + LabelClearance, (box.Height / 2) + LabelClearance);
        var places = new List<SvekPoint>();
        for (var k = 1; k < route.Count; k++)
        {
            var (a, length) = (route[k - 1], Distance(route[k - 1], route[k]));
            for (var at = TrackStep; at < length; at += TrackStep)
            {
                var (x, y) = (a.X + ((route[k].X - a.X) * at / length) - box.X - (box.Width / 2), a.Y + ((route[k].Y - a.Y) * at / length) - box.Y - (box.Height / 2));
                places.AddRange(a.X == route[k].X
                    ? [new SvekPoint(x + halfWidth, y), new SvekPoint(x - halfWidth, y)]
                    : [new SvekPoint(x, y - halfHeight), new SvekPoint(x, y + halfHeight)]);
            }
        }

        _meter.Charge(places.Count);
        return places.OrderBy(p => (p.X * p.X) + (p.Y * p.Y)).Take(2 * LabelClearSteps);
    }

    /// <summary>
    ///     Takes the corners out of a polyline that the decorations at its ends would cover.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="points">Its route.</param>
    private void RemoveCoveredCorners(SvekLink link, List<SvekPoint> points)
    {
        if (_diagram.LineType != LineType.Polyline)
        {
            return;
        }

        while (link.TailDecor != LinkDecor.None && points.Count > 2 && Distance(points[0], points[1]) < DecorRoom)
        {
            points.RemoveAt(1);
        }

        while (link.HeadDecor != LinkDecor.None && points.Count > 2 && Distance(points[^1], points[^2]) < DecorRoom)
        {
            points.RemoveAt(points.Count - 2);
        }
    }

    /// <summary>
    ///     A place where a route goes down.
    /// </summary>
    /// <param name="at">The place.</param>
    /// <param name="min">The first place it can have.</param>
    /// <param name="max">The last place it can have.</param>
    private sealed class Column(double at, double min, double max)
    {
        /// <summary>Gets or sets the place.</summary>
        public double At { get; set; } = at;

        /// <summary>Gets the first place on the side of the node.</summary>
        public double Min { get; } = min;

        /// <summary>Gets the last place on the side of the node.</summary>
        public double Max { get; } = max;

        /// <summary>Gets the space to the next end that the label at this one needs.</summary>
        public double Room { get; init; }

        /// <summary>Gets how much more of the side many ends can take.</summary>
        public double Spare { get; init; }

        /// <summary>Gets or sets where the link goes from there.</summary>
        public double Toward { get; set; } = at;

        /// <summary>Gets or sets the first place it can move to.</summary>
        public double First { get; set; } = at;

        /// <summary>Gets or sets the last place it can move to.</summary>
        public double Last { get; set; } = at;

        /// <summary>Gets or sets the end before it on the side of a node.</summary>
        public Column? Before { get; set; }

        /// <summary>Gets or sets the end after it.</summary>
        public Column? After { get; set; }

        /// <summary>Gets or sets the least space between it and the two others.</summary>
        public double Space { get; set; }

        /// <summary>
        ///     Moves it a little, when it can move there, so that a link becomes straight.
        /// </summary>
        /// <param name="place">The place.</param>
        public void MoveTo(double place)
        {
            if (Math.Abs(place - At) < PortStep && place >= (Before is null ? First : Before.At + Space) && place <= (After is null ? Last : After.At - Space))
            {
                At = place;
            }
        }
    }

    /// <summary>
    ///     A piece of a route that goes across.
    /// </summary>
    /// <param name="from">The column above it.</param>
    /// <param name="to">The column below it.</param>
    /// <param name="gap">The rank above it; for one around a rank, that rank.</param>
    /// <param name="lane">Where it is there.</param>
    private sealed class Bend(Column from, Column to, int gap, Lane lane)
    {
        /// <summary>Gets the column above it.</summary>
        public Column From { get; } = from;

        /// <summary>Gets the column below it.</summary>
        public Column To { get; } = to;

        /// <summary>Gets the rank above it; for one around a rank, that rank.</summary>
        public int Gap { get; } = gap;

        /// <summary>Gets where it is there.</summary>
        public Lane Lane { get; } = lane;

        /// <summary>Gets or sets its track in the lane.</summary>
        public int Track { get; set; }

        /// <summary>Gets the room for the label of a link round a rank, zero for the others.</summary>
        public double LabelHeight { get; init; }

        /// <summary>Gets or sets how far it is from the first track of the lane.</summary>
        public double Depth { get; set; }

        /// <summary>Gets or sets its height.</summary>
        public double Y { get; set; }

        /// <summary>Gets its left end.</summary>
        public double Left => Math.Min(From.At, To.At);

        /// <summary>Gets its right end.</summary>
        public double Right => Math.Max(From.At, To.At);
    }

    /// <summary>
    ///     A route with right angles while it is planned, from its upper end to its lower one.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="isFlipped">Whether the upper end is the second end of the link.</param>
    private sealed class CornerRoute(EdgeWork edge, bool isFlipped)
    {
        /// <summary>Gets the edge.</summary>
        public EdgeWork Edge { get; } = edge;

        /// <summary>Gets a value indicating whether the upper end is the second end of the link.</summary>
        public bool IsFlipped { get; } = isFlipped;

        /// <summary>Gets the node at the upper end.</summary>
        public required SvekNode Upper { get; init; }

        /// <summary>Gets the node at the lower end.</summary>
        public required SvekNode Lower { get; init; }

        /// <summary>Gets the rank of the upper end.</summary>
        public required int First { get; init; }

        /// <summary>Gets the rank of the lower end.</summary>
        public required int Last { get; init; }

        /// <summary>Gets the columns in the ranks from the first to the last.</summary>
        public List<Column> Columns { get; } = [];

        /// <summary>Gets the columns that dagre keeps free between two ranks, by the rank above.</summary>
        public Dictionary<int, Column> Spares { get; } = [];

        /// <summary>Gets or sets the rank above the label, when it stands between two ranks.</summary>
        public int LabelGap { get; set; } = -1;

        /// <summary>Gets or sets the column left of such a label.</summary>
        public Column? LabelColumn { get; set; }

        /// <summary>Gets or sets the box of the label with the space to its column.</summary>
        public SceneRect LabelBox { get; set; }

        /// <summary>Gets the pieces that go across.</summary>
        public List<Bend> Bends { get; } = [];

        /// <summary>
        ///     Adds a piece that goes across, or moves an end when that makes the route straight.
        /// </summary>
        /// <param name="from">The column above it.</param>
        /// <param name="to">The column below it.</param>
        /// <param name="gap">The rank above it.</param>
        /// <param name="lane">Where it is there.</param>
        public void Add(Column from, Column to, int gap, Lane lane)
        {
            if (ReferenceEquals(from, Columns[0]) && Bends.Count == 0)
            {
                from.MoveTo(to.At);
            }

            to.MoveTo(from.At);
            if (from.At != to.At)
            {
                Bends.Add(new Bend(from, to, gap, lane));
            }
        }
    }

    /// <summary>
    ///     What is free between two ranks.
    /// </summary>
    private sealed class GapRoom
    {
        /// <summary>Gets the bottom of the rank above.</summary>
        public double Top { get; init; }

        /// <summary>Gets the top of the rank below.</summary>
        public double Bottom { get; init; }

        /// <summary>Gets or sets the space below the rank above for the ends of the links.</summary>
        public double AfterRank { get; set; } = TrackStep;

        /// <summary>Gets or sets the space above the rank below for the ends of the links.</summary>
        public double BeforeRank { get; set; } = TrackStep;

        /// <summary>Gets or sets the space for the ends of the links that go under the rank above.</summary>
        public double Under { get; set; }

        /// <summary>Gets or sets the space for the ends of the links that go over the rank above.</summary>
        public double Over { get; set; }

        /// <summary>Gets or sets the space that the links under the rank above need in all.</summary>
        public double UnderDepth { get; set; }

        /// <summary>Gets or sets the space that the links over the rank above need in all.</summary>
        public double OverDepth { get; set; }

        /// <summary>Gets or sets the bottom of the last frame that ends there.</summary>
        public double LastFrame { get; set; } = double.NegativeInfinity;

        /// <summary>Gets or sets the height past the frames that end there.</summary>
        public double FrameEnd { get; set; } = double.NegativeInfinity;

        /// <summary>Gets or sets the height before the frames that start there.</summary>
        public double FrameStart { get; set; } = double.PositiveInfinity;

        /// <summary>Gets or sets the top of the labels.</summary>
        public double LabelsTop { get; set; } = double.PositiveInfinity;

        /// <summary>Gets or sets the bottom of the labels.</summary>
        public double LabelsBottom { get; set; } = double.NegativeInfinity;

        /// <summary>
        ///     Gets the limits of a lane.
        /// </summary>
        /// <param name="lane">The lane.</param>
        /// <returns>The highest and the lowest place of a track.</returns>
        public (double Low, double High) Of(Lane lane)
        {
            var (low, high) = (Top + AfterRank, Bottom - BeforeRank);

            // (a frame can start beside another one that has not ended)
            (low, high) = FrameEnd > FrameStart ? (low, high) : (Math.Max(low, FrameEnd), Math.Min(high, FrameStart));
            return lane switch
            {
                Lane.AboveLabels => (low, LabelsTop - TrackStep),
                Lane.BelowLabels => (LabelsBottom + TrackStep, high),
                _ => (low, high),
            };
        }
    }
}

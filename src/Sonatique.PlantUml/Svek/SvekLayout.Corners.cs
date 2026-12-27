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
    ///     Routes the links that need corners: all of them for right angles; for straight pieces those in a row, those from a
    ///     node to itself, and those that go round the cluster of a port, as dagre has corners for the others.
    /// </summary>
    /// <param name="work">The scope's work; its units, frames and labels may move apart.</param>
    private void RouteCorners(ScopeWork work)
    {
        if (_diagram.LineType == LineType.Curve)
        {
            return;
        }

        ChooseRowSides(work);
        MakeLoopRoom(work);
        var isOrtho = _diagram.LineType == LineType.Ortho;
        PlaceFreeAnchors(work);
        if (!isOrtho)
        {
            SpreadEnds(work);
        }

        var plan = new CornerPlan(LevelsOf(work));
        var round = work.Edges.Where(e => GoesRound(work, plan, e)).ToHashSet();
        var beside = new List<(EdgeWork Edge, double Offset)>();
        var step = Math.Max(PortStep, work.Edges.Where(e => e.Straight).Select(RowStep).DefaultIfEmpty(0).Max());

        // (a link without a rank takes the room that the others leave, and so does one round a cluster)
        foreach (var edge in work.Edges.Where(e => !e.Synthetic && !ReferenceEquals(e.RepFrom, e.RepTo) && (isOrtho || round.Contains(e) || (e.Straight && (!IsFree(e) || IsAtBorder(e))))).OrderBy(e => round.Contains(e) ? 2 : IsFree(e) ? 1 : 0))
        {
            // (a note with a single link has a pointer in place of a short link)
            if (_pointerNotes.ContainsKey(edge.Link) && (edge.Straight || (edge.Points.Count <= 3 && !IsInRow(work, edge.RepFrom) && !IsInRow(work, edge.RepTo))))
            {
                continue;
            }

            // (only an end at a row is beside the node; the other end goes where there is room)
            (edge.TailRow, edge.HeadRow) = (edge.TailRow?.Row is null ? null : edge.TailRow, edge.HeadRow?.Row is null ? null : edge.HeadRow);
            _meter.Charge(work.Units.Count + work.Compounds.Count + edge.Points.Count + 1);
            var count = edge.Straight ? CountPair(work, edge) : 0;
            var offset = (count + 1) / 2 * (count % 2 == 1 ? step : -step);

            // (a line across at a port would lie on the border)
            if (edge.Straight && !IsAtBorder(edge) && AcrossRow(work, edge, offset) is { } across && IsOpen(work, edge, across))
            {
                beside.Add((edge, offset));
                AddRowEnds(plan, edge, across);
                continue;
            }

            if (IsFree(edge))
            {
                (edge.FromCompound, edge.ToCompound) = (work.Compounds.Find(c => ReferenceEquals(c.Cluster, edge.RepFrom)), work.Compounds.Find(c => ReferenceEquals(c.Cluster, edge.RepTo)));
            }

            var isInRank = (edge.Straight || IsAtBorder(edge)) && LevelOf(work, plan, edge.RepFrom) == LevelOf(work, plan, edge.RepTo);
            plan.Routes.Add(round.Contains(edge) ? AroundCluster(work, edge, plan, round) : isInRank ? AroundRow(work, edge, plan, count) : DownRanks(work, edge, plan));
        }

        AddOtherRowEnds(work, plan);
        PlaceRowEnds(plan);
        ShareSpace(work, plan, [.. beside.Select(b => b.Edge).Where(e => (e.TailRow ?? e.HeadRow) is not null)]);
        var labels = plan.Routes.Where(r => r.LabelColumn is not null).ToLookup(r => r.LabelGap, r => r.LabelBox);
        foreach (var route in plan.Routes.Where(r => r is { Bends.Count: 0, Over: null, Under: null }))
        {
            Aim(route, labels);
        }

        foreach (var side in plan.Sides.Values)
        {
            Spread([.. side.OrderBy(c => c.Row is null ? c.Toward : c.At)]);
        }

        AddBends(plan.Routes, labels);
        AssignTracks(plan.Routes);
        MakeRoom(work, plan.Routes, plan.Levels);
        PlaceTracks(work, plan.Routes, LevelsOf(work));
        foreach (var route in plan.Routes)
        {
            _meter.Charge(work.Compounds.Count + route.Bends.Count + 1);
            route.Edge.Corners = PointsOf(work, route);
        }

        foreach (var (edge, offset) in beside)
        {
            edge.Corners = AcrossRow(work, edge, offset);
        }

        foreach (var edge in work.Edges.Where(e => ReferenceEquals(e.RepFrom, e.RepTo)))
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
    ///     Swaps the width and the height in a left to right diagram.
    /// </summary>
    /// <param name="size">The size.</param>
    /// <returns>The size as from top to bottom.</returns>
    private (double Width, double Height) TurnedSize((double Width, double Height) size) => _diagram.RankDir == SvekRankDir.LeftToRight ? (size.Height, size.Width) : size;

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
        var (shape, box) = EndOutline(work, node);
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
    ///     Finds the rank of a node.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan with the ranks.</param>
    /// <param name="node">The node.</param>
    /// <returns>The index of its rank.</returns>
    private int LevelOf(ScopeWork work, CornerPlan plan, SvekNode node) => LevelAt(plan.Levels, MiddleOf(work, node));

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
    ///     Adds the end of a link to a side of a node, or in front of a row of it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <param name="below">Whether the link ends at its bottom, else at its top.</param>
    /// <returns>The end, in the middle of the side.</returns>
    private Column AddEnd(ScopeWork work, CornerPlan plan, EdgeWork edge, bool atEnd, bool below)
    {
        var (node, other, row) = atEnd ? (edge.RepTo, edge.RepFrom, edge.HeadRow) : (edge.RepFrom, edge.RepTo, edge.TailRow);
        var (before, after) = SideRoom(edge, atEnd, below);
        var isFromInside = node is SvekCluster cluster && IsInside(other, cluster);
        Column end;
        if (row is not null)
        {
            // The line leaves the row sideways: into the space between two ranks, or into a column beside the node
            row.Box = EndBox(work, node);
            row.Right = _diagram.RankDir == SvekRankDir.LeftToRight ? below : row.Right;
            end = new Column(PlaceOfRow(row)) { RoomBefore = before, RoomAfter = after, Row = row };
            plan.RowEnds.Add(new RowTurn(row, node, below ? 1 : -1, _diagram.RankDir == SvekRankDir.LeftToRight ? CenterOf(BoxOf(work, other)).Y : 0, end));
            if (_diagram.RankDir != SvekRankDir.LeftToRight)
            {
                return end;
            }
        }
        else if (isFromInside)
        {
            // (dagre has kept a place in the frame for the links from its content)
            var x = AnchorOf(work, node).X;
            end = new Column(x, x - MaxSlack, x + MaxSlack) { RoomBefore = before, RoomAfter = after };
        }
        else
        {
            var (shape, box) = TurnedOutline(work, node);
            if (node is SvekPointNode && plan.Sides.ContainsKey((node, below, false)))
            {
                // (a further line comes to a point from the side, away from its neighbor)
                var next = work.Edges.Where(e => e.Straight && e.Link.Style != LinkStyle.Hidden && (ReferenceEquals(e.RepFrom, node) || ReferenceEquals(e.RepTo, node)))
                    .Select(e => Turn(BoxOf(work, ReferenceEquals(e.RepFrom, node) ? e.RepTo : e.RepFrom)).X - box.X).DefaultIfEmpty(0).MinBy(Math.Abs);
                return new Column(next < 0 ? box.Right + RowReach : box.X - RowReach) { IsBeside = true };
            }

            // (a round outline is nearly upright at its sides, and a diamond has its corner in the middle)
            var inset = node is SvekPointNode ? box.Width / 2 : shape switch
            {
                ClipShape.Rectangle => Math.Min(10, box.Width / 4),
                ClipShape.Ellipse => box.Width * 0.2,
                _ => box.Width * 0.35,
            };
            inset = Math.Max(inset, Math.Min(box.Width, EndSizes(edge, atEnd).Box.Width) / 2);
            end = new Column(box.X + (box.Width / 2), box.X + inset, box.Right - inset) { RoomBefore = before, RoomAfter = after, Spare = shape == ClipShape.Rectangle || node is SvekPointNode ? 0 : inset * 0.8 };
        }

        if (!plan.Sides.TryGetValue((node, below, isFromInside), out var side))
        {
            plan.Sides[(node, below, isFromInside)] = side = [];
        }

        side.Add(end);
        return end;
    }

    /// <summary>
    ///     Gets the column of an end at a row: that of the row in a left to right diagram, else one beside the node.
    /// </summary>
    /// <param name="row">The end.</param>
    /// <returns>The place of the column.</returns>
    private double PlaceOfRow(RowEnd row) => _diagram.RankDir == SvekRankDir.LeftToRight ? row.Y
        : row.Right == true ? row.Box.Right + row.Reach + row.Lane : row.Box.X - row.Reach - row.Lane;

    /// <summary>
    ///     Adds the ends of a line between two neighbors that are at rows.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="route">The line.</param>
    private static void AddRowEnds(CornerPlan plan, EdgeWork edge, List<SvekPoint> route)
    {
        foreach (var (end, node, _) in RowsOf(edge))
        {
            var isFirst = ReferenceEquals(end, edge.TailRow);
            end.Right = isFirst == route[0].X < route[^1].X;
            plan.RowEnds.Add(new RowTurn(end, node, Math.Sign(isFirst ? route[^1].Y - route[0].Y : route[0].Y - route[^1].Y)));
        }
    }

    /// <summary>
    ///     Adds the ends at rows of the links that have no planned route: those from a node to itself, and with straight
    ///     pieces those that keep the corners of dagre.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan with the ends of the other links.</param>
    private void AddOtherRowEnds(ScopeWork work, CornerPlan plan)
    {
        var known = plan.RowEnds.Select(e => e.End).ToHashSet();
        var isTurned = _diagram.RankDir == SvekRankDir.LeftToRight;
        foreach (var edge in work.Edges)
        {
            foreach (var (end, node, _) in RowsOf(edge).Where(e => !known.Contains(e.End)))
            {
                var isLoop = ReferenceEquals(edge.RepFrom, edge.RepTo);
                var (other, far) = ReferenceEquals(end, edge.TailRow) ? (edge.RepTo, edge.HeadRow) : (edge.RepFrom, edge.TailRow);
                end.Box = EndBox(work, node);
                if (!isLoop)
                {
                    var to = CenterOf(BoxOf(work, other)).Y;
                    var next = edge.Points.Count < 3 ? to : edge.Points[ReferenceEquals(end, edge.TailRow) == edge.Reversed ? ^2 : 1].Y;
                    plan.RowEnds.Add(new RowTurn(end, node, Math.Sign(to - CenterOf(end.Box).Y), isTurned ? next : 0));
                    continue;
                }

                // (it goes round the other lines, a further one round the ones before; at one row the first end is the upper one)
                end.Right = true;
                end.Lane = RowLaneRoom + (plan.RowEnds.Count * RowLane);
                var turn = far?.Row is not { } row || row.Y > end.Row!.Value.Y || (row.Y == end.Row.Value.Y && !ReferenceEquals(end, edge.TailRow)) ? 1 : -1;
                plan.RowEnds.Add(new RowTurn(end, node, turn, isTurned ? turn * double.PositiveInfinity : 0));
            }
        }
    }

    /// <summary>
    ///     Gives the ends at rows their places, so that no line lies on another one: of those at one row each its own
    ///     height, and of the columns beside a node each its own, the one of the row nearest to the corner innermost.
    /// </summary>
    /// <param name="plan">The plan.</param>
    private void PlaceRowEnds(CornerPlan plan)
    {
        foreach (var side in plan.RowEnds.GroupBy(e => (e.Node, e.End.Right)))
        {
            var columns = side.Where(e => e.Column is not null).OrderByDescending(e => e.Turn).ThenByDescending(e => e.Turn * e.End.Y).ToList();
            var step = Math.Min(RowLane, RowLaneRoom / Math.Max(1, columns.Count - 1));
            for (var k = 0; k < columns.Count; k++)
            {
                columns[k].End.Lane = k * step;
            }

            // From above: the lines up from the innermost, those across, and the lines down from the outermost
            foreach (var row in side.GroupBy(e => e.End.Row))
            {
                var ends = row.OrderBy(e => e.Toward).ThenBy(e => e.Turn).ThenBy(e => -e.Turn * e.End.Lane).ToList();
                step = Math.Min(RowLane, (row.Key!.Value.Height - RowLane) / Math.Max(1, ends.Count - 1));
                for (var k = 0; k < ends.Count; k++)
                {
                    ends[k].End.Shift = (k - ((ends.Count - 1) / 2.0)) * step;
                }

                // (without a column the upper one of two lines down turns last too, and of two lines up the lower one)
                foreach (var way in ends.Where(e => e.Column is null).GroupBy(e => e.Turn))
                {
                    var lanes = way.Select(e => e.End.Lane).OrderBy(l => -way.Key * l).ToList();
                    foreach (var (end, lane) in way.Select(e => e.End).ToList().Zip(lanes))
                    {
                        end.Lane = lane;
                    }
                }
            }

            foreach (var row in columns)
            {
                row.Column!.StayAt(PlaceOfRow(row.End));
            }
        }
    }

    /// <summary>
    ///     Gives the lines between the same two neighbors that have corners there each its own place for them, so that none
    ///     crosses another one of the same way up or down. An end that is not at a row goes beside the ones that are.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan with the ends at rows.</param>
    /// <param name="edges">The edges with ends at rows.</param>
    private void ShareSpace(ScopeWork work, CornerPlan plan, List<EdgeWork> edges)
    {
        foreach (var edge in edges.Where(e => e.TailRow is null || e.HeadRow is null))
        {
            _meter.Charge(plan.RowEnds.Count + 1);
            var (node, row) = edge.TailRow is null ? (edge.RepFrom, edge.HeadRow!) : (edge.RepTo, edge.TailRow);
            var end = new RowEnd(null, 0) { Right = row.Right == false, Box = TurnedOutline(work, node).Box };
            var taken = plan.RowEnds.Where(e => ReferenceEquals(e.Node, node) && e.End.Right == end.Right).Select(e => (e.End.Y, e.End.Y));
            var (quarter, middle) = (end.Box.Height / 4, end.Y);

            // (a point has no room beside its middle)
            var most = Math.Max(0, (2 * quarter) - 4);
            end.Shift = Math.Clamp(Nearest(taken, Math.Clamp(row.Y, middle - quarter, middle + quarter)) - middle, -most, most);
            (edge.TailRow, edge.HeadRow) = (edge.TailRow ?? end, edge.HeadRow ?? end);
            plan.RowEnds.Add(new RowTurn(end, node, 0));
        }

        foreach (var pair in edges.GroupBy(PairOf))
        {
            var lines = pair.Select(e => (Edge: e, Line: AcrossRow(work, e, 0)!)).Where(l => l.Line.Count > 2)
                .Select(l => (l.Edge, Left: l.Line.MinBy(p => p.X).Y, Right: l.Line.MaxBy(p => p.X).Y, IsBack: l.Line[0].X > l.Line[^1].X))
                .OrderBy(l => l.Left < l.Right ? 0 : 1).ThenBy(l => l.Left < l.Right ? -l.Left : l.Left).ToList();
            for (var k = 0; k < lines.Count; k++)
            {
                var share = (k + 1.0) / (lines.Count + 1);
                lines[k].Edge.Share = lines[k].IsBack ? 1 - share : share;
            }
        }
    }

    /// <summary>
    ///     Gets the space from the line between two nodes of a row to the next one.
    /// </summary>
    /// <param name="edge">The edge of the line.</param>
    /// <returns>The space, enough for its label and its qualifiers.</returns>
    private double RowStep(EdgeWork edge)
    {
        var boxes = new[] { edge.TailQualifier, edge.HeadQualifier }.OfType<TextBlock>().Select(q => TurnedSize(QualifierSize(q)).Height + (2 * QualifierGap));
        return boxes.Append(edge.Slot is null ? 0 : TurnedSlot(edge).Height + TrackStep).Max();
    }

    /// <summary>
    ///     Decides whether a line between two nodes meets nothing: no other node, and for a link without a rank no frame.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="route">The line.</param>
    /// <returns>True when it does not.</returns>
    private bool IsOpen(ScopeWork work, EdgeWork edge, List<SvekPoint> route) =>
        route.Zip(route.Skip(1)).All(p => Crossed(work, edge, p.First, p.Second).Count == 0)
        && (!IsFree(edge) || !FrameBoxes(work, edge, whole: true).Any(b => Crosses(route, b)));

    /// <summary>
    ///     Gives the frames that only links without a rank end at the place where dagre ends other links: in the rank of
    ///     them that is nearest to the other node.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private void PlaceFreeAnchors(ScopeWork work)
    {
        foreach (var edge in work.Edges.Where(IsFree))
        {
            foreach (var (node, other) in new[] { (edge.RepFrom, edge.RepTo), (edge.RepTo, edge.RepFrom) })
            {
                if (work.Compounds.Find(c => ReferenceEquals(c.Cluster, node)) is not { AnchorPoint: null } compound)
                {
                    continue;
                }

                _meter.Charge(work.Units.Count);
                var (box, y) = (Turn(compound.Box), CenterOf(Turn(BoxOf(work, other))).Y);
                var middle = work.Units.Select(u => CenterOf(Turn(u.Box))).Where(c => SvekGeometry.Contains(ClipShape.Rectangle, box, c)).DefaultIfEmpty(CenterOf(box)).MinBy(c => Math.Abs(c.Y - y));
                compound.AnchorPoint = Turn(CenterOf(box) with { Y = middle.Y });
            }
        }
    }

    /// <summary>
    ///     Gets the straight line between two neighbors of a row, or one beside it for a further link between them. From a
    ///     row of a node it has two corners halfway to the other node, when that is not at the same height.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="offset">How far the line is from the middle.</param>
    /// <returns>The line, or null when the two nodes do not face each other there.</returns>
    private List<SvekPoint>? AcrossRow(ScopeWork work, EdgeWork edge, double offset)
    {
        var (from, to) = (TurnedOutline(work, edge.RepFrom), TurnedOutline(work, edge.RepTo));
        var (low, high) = (Math.Max(from.Box.Y, to.Box.Y), Math.Min(from.Box.Bottom, to.Box.Bottom));
        var toRight = from.Box.X < to.Box.X;
        SvekPoint On((ClipShape Shape, SceneRect Box) node, bool right, double y) => Turn(new SvekPoint(right ? Extent(node.Shape, Swap(node.Box), y).Bottom : Extent(node.Shape, Swap(node.Box), y).Top, y));
        if ((edge.TailRow ?? edge.HeadRow) is null)
        {
            // (the point in the middle of a link is lower than the margin)
            var margin = Math.Min(4, (high - low) / 2);
            var y = ((low + high) / 2) + offset;
            return high < low || y < low + margin || y > high - margin ? null : [On(from, toRight, y), On(to, !toRight, y)];
        }

        // (in a left to right diagram the rows are at the sides that face the other ranks)
        var gap = toRight ? to.Box.X - from.Box.Right : from.Box.X - to.Box.Right;
        if (_diagram.RankDir == SvekRankDir.LeftToRight || gap < 2 * RowReach)
        {
            return null;
        }

        edge.TailRow?.Box = from.Box;
        edge.HeadRow?.Box = to.Box;
        var start = edge.TailRow?.Y ?? Math.Clamp(edge.HeadRow!.Y, from.Box.Y + (from.Box.Height / 4), from.Box.Bottom - (from.Box.Height / 4));
        var end = edge.HeadRow?.Y ?? Math.Clamp(start, to.Box.Y + (to.Box.Height / 4), to.Box.Bottom - (to.Box.Height / 4));
        var (a, b) = (On(from, toRight, start), On(to, !toRight, end));
        if (Math.Abs(start - end) < 0.5)
        {
            return [a, b with { Y = a.Y }];
        }

        // (between the shapes and the texts at both ends, or in proportion to them)
        var (first, last) = (EndRoom(edge, atEnd: false, isAcross: true), EndRoom(edge, atEnd: true, isAcross: true));
        var along = first + last < gap ? first + ((gap - first - last) * edge.Share) : gap * first / (first + last);
        var middle = a.X + (toRight ? along : -along);
        return [a, a with { X = middle }, b with { X = middle }, b];
    }

    /// <summary>
    ///     Plans a route between two nodes of a row over or under those between them.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="plan">The plan; two ends are added.</param>
    /// <param name="count">How many links between the two nodes have a route; every second one goes under the row, but a port decides itself.</param>
    /// <returns>The route.</returns>
    private CornerRoute AroundRow(ScopeWork work, EdgeWork edge, CornerPlan plan, int count)
    {
        var isBelow = LeavesBelow(edge, atEnd: false) ?? LeavesBelow(edge, atEnd: true) ?? count % 2 == 1;
        var (from, to) = (AddEnd(work, plan, edge, atEnd: false, isBelow), AddEnd(work, plan, edge, atEnd: true, isBelow));

        // (of two links between the same nodes the second goes round the first)
        var turn = count * Math.Sign(to.At - from.At) * 0.001;
        (from.Toward, to.Toward) = (to.At - turn, from.At + turn);
        var level = LevelOf(work, plan, edge.RepFrom);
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
    /// <param name="plan">The plan; two ends are added.</param>
    /// <returns>The route, without its bends.</returns>
    private CornerRoute DownRanks(ScopeWork work, EdgeWork edge, CornerPlan plan)
    {
        var levels = plan.Levels;
        var (first, last) = (LevelOf(work, plan, edge.RepFrom), LevelOf(work, plan, edge.RepTo));
        var isFlipped = first > last;
        var (upper, lower) = isFlipped ? (edge.RepTo, edge.RepFrom) : (edge.RepFrom, edge.RepTo);
        var label = edge.LabelCenter is { } center ? Turn(center) : (SvekPoint?)null;
        edge.LabelCenter = null;
        var route = new CornerRoute(edge, isFlipped) { Upper = upper, Lower = lower, First = Math.Min(first, last), Last = Math.Max(first, last) };
        if (first == last)
        {
            var (a, b) = (AddEnd(work, plan, edge, isFlipped, below: false), AddEnd(work, plan, edge, !isFlipped, below: false));
            (a.Toward, b.Toward) = (b.At, a.At);
            route.Columns.AddRange([a, b]);
            route.Bends.Add(new Bend(a, b, first, Lane.OverRank));
            return route;
        }

        var (start, end) = (AddEnd(work, plan, edge, isFlipped, below: true), AddEnd(work, plan, edge, !isFlipped, below: false));
        var inRanks = new Dictionary<int, Column>();
        foreach (var point in edge.Points.Skip(1).SkipLast(1).Select(Turn).OrderBy(p => p.Y))
        {
            var level = LevelAt(levels, point.Y);
            var column = new Column(point.X);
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

        if (IsFree(edge))
        {
            FindColumns(work, plan, route, inRanks, start.At, end.At);
        }

        route.Columns.Add(start);
        for (var level = route.First + 1; level < route.Last; level++)
        {
            // (a square of elements can stand beside two ranks, which are one here)
            route.Columns.Add(inRanks.GetValueOrDefault(level) ?? new Column(route.Columns[^1].At));
        }

        route.Columns.Add(end);
        return route;
    }

    /// <summary>
    ///     Finds the columns of a link that dagre does not know: in every rank between its ends, and beside the labels
    ///     between two ranks, the free place nearest to the straight line.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan with the routes of the other links.</param>
    /// <param name="route">The route; the columns between two ranks are added.</param>
    /// <param name="inRanks">The columns in the ranks, which are added.</param>
    /// <param name="from">Where the route starts.</param>
    /// <param name="to">Where the route ends.</param>
    private void FindColumns(ScopeWork work, CornerPlan plan, CornerRoute route, Dictionary<int, Column> inRanks, double from, double to)
    {
        _meter.Charge((plan.Routes.Count + work.Edges.Count + work.Units.Count) * (route.Last - route.First));
        var boxes = TakenBy(work, plan).Concat(FrameBoxes(work, route.Edge, whole: true).Select(Turn)).ToList();
        for (var level = route.First; level < route.Last; level++)
        {
            var (top, bottom) = plan.Levels[level];
            var wanted = from + ((to - from) * (level - route.First) / (route.Last - route.First));
            var others = plan.Routes.Where(r => r.First < level && r.Last > level).Select(r => r.Columns[level - r.First].At).Select(x => (x, x));
            if (level > route.First)
            {
                var place = Nearest(boxes.Where(b => b.Y < bottom && b.Bottom > top).Select(b => (b.X, b.Right)).Concat(others), wanted);
                inRanks[level] = new Column(place);
            }

            var labels = plan.Routes.Where(r => r.LabelGap == level).Select(r => (r.LabelBox.X, r.LabelBox.Right)).ToList();
            if (labels.Count > 0)
            {
                route.Spares[level] = new Column(Nearest(labels.Concat(plan.Routes.Select(r => r.Spares.GetValueOrDefault(level)).OfType<Column>().Select(c => (c.At, c.At))), wanted));
            }
        }
    }

    /// <summary>
    ///     Gets the places of the nodes with the room at their sides, where links to their rows and to themselves are.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="plan">The plan, which keeps them.</param>
    /// <returns>The boxes.</returns>
    private List<SceneRect> TakenBy(ScopeWork work, CornerPlan plan)
    {
        if (plan.Taken.Count == 0)
        {
            var loops = work.Edges.Where(e => ReferenceEquals(e.RepFrom, e.RepTo)).ToLookup(e => work.UnitsByNode.GetValueOrDefault(e.RepFrom));
            foreach (var unit in work.Units)
            {
                var (box, side) = (Turn(unit.Whole), Turn(new SceneRect(0, 0, unit.MarginX, unit.MarginY)).Width);
                plan.Taken.Add(box with { X = box.X - side, Width = box.Width + side + Math.Max(side, loops[unit].Any() ? LoopRoom(work, loops[unit]) : 0) });
            }
        }

        return plan.Taken;
    }

    /// <summary>
    ///     Finds the free place nearest to another one.
    /// </summary>
    /// <param name="taken">What is taken; <see cref="TrackStep"/> beside it is not free either.</param>
    /// <param name="wanted">The other place.</param>
    /// <returns>The place.</returns>
    private static double Nearest(IEnumerable<(double Low, double High)> taken, double wanted)
    {
        var (low, high) = (double.NegativeInfinity, double.NegativeInfinity);
        foreach (var (first, last) in taken.OrderBy(t => t.Low))
        {
            if (first - TrackStep < high)
            {
                high = Math.Max(high, last + TrackStep);
                continue;
            }

            if (high > wanted)
            {
                break;
            }

            (low, high) = (first - TrackStep, last + TrackStep);
        }

        return low >= wanted || high <= wanted ? wanted : wanted - low < high - wanted ? low : high;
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
        if (side.TrueForAll(c => c.Row is not null))
        {
            return;
        }

        // (many ends take more of a round or pointed outline, and are nearer to each other where there is no room)
        double Need(int k) => k == 0 ? 0 : Math.Max(PortStep, side[k - 1].RoomAfter + side[k].RoomBefore);
        var need = Enumerable.Range(0, side.Count).Sum(Need);
        var more = Math.Clamp(((PortStep / 2 * (side.Count - 1)) - (side[^1].Max - side[0].Min)) / 2, 0, side[0].Spare);
        var fit = need == 0 ? 0 : Math.Clamp((side[^1].Max - side[0].Min + (2 * more)) / need, 0, 1);
        for (var k = 0; k < side.Count; k++)
        {
            // (an end at a row stays there)
            var (end, min, max) = (side[k], side[k].Min - more, Math.Max(side[k].Min - more, side[k].Max + more));
            end.At = end.Row is not null ? end.At : Math.Max(Math.Clamp(end.Toward, min, max), k == 0 ? min : side[k - 1].At + (Need(k) * fit));
        }

        for (var k = side.Count - 1; k >= 0; k--)
        {
            // (a little more where that makes a link straight)
            var (end, slack) = (side[k], Math.Min(MaxSlack, (side[k].Max - side[k].Min + (2 * more)) / 10));
            end.At = end.Row is not null ? end.At : Math.Min(end.At, k == side.Count - 1 ? end.Max + more : side[k + 1].At - (Need(k + 1) * fit));
            (end.First, end.Last) = (end.Min - more - slack, end.Max + more + slack);
            if (k > 0)
            {
                var step = Need(k) * fit;
                (end.Before, side[k - 1].After, end.SpaceBefore) = (side[k - 1], end, Math.Max(step / 2, Math.Min(step, MaxSlack)));
            }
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
            if (route.Over is { } over)
            {
                route.Bends.Add(new Bend(over, route.Columns[0], route.First, Lane.OverRank));
            }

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

            if (route.Under is { } under)
            {
                route.Bends.Add(new Bend(route.Columns[^1], under, route.Last, Lane.UnderRank));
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
            var (atUpper, atLower) = (TrackRoom(route.Edge, atEnd: route.IsFlipped), TrackRoom(route.Edge, atEnd: !route.IsFlipped));
            var isRound = (route.Over ?? route.Under) is not null;
            if (!isRound && route.Bends is [{ Lane: Lane.UnderRank } under])
            {
                rooms[under.Gap].Under = Math.Max(rooms[under.Gap].Under, Math.Max(atUpper, atLower));
                continue;
            }

            if (!isRound && route.Bends is [{ Lane: Lane.OverRank } over])
            {
                rooms[over.Gap].Over = Math.Max(rooms[over.Gap].Over, Math.Max(atUpper, atLower));
                continue;
            }

            if (route.Over is null)
            {
                rooms[route.First].AfterRank = Math.Max(rooms[route.First].AfterRank, atUpper);
                ends[route.Upper] = ends.GetValueOrDefault(route.Upper) is var u ? (u.Above, Math.Max(u.Below, atUpper)) : default;
            }
            else
            {
                rooms[route.First].Over = Math.Max(rooms[route.First].Over, atUpper);
            }

            if (route.Under is null)
            {
                rooms[route.Last - 1].BeforeRank = Math.Max(rooms[route.Last - 1].BeforeRank, atLower);
                ends[route.Lower] = ends.GetValueOrDefault(route.Lower) is var l ? (Math.Max(l.Above, atLower), l.Below) : default;
            }
            else
            {
                rooms[route.Last].Under = Math.Max(rooms[route.Last].Under, atLower);
            }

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
    ///     Gets the room that the last piece of a route needs for the qualifier, the decoration and the texts at its end.
    /// </summary>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <param name="isAcross">Whether the piece goes along its rank, else to the next one.</param>
    /// <returns>The length of the piece.</returns>
    private double EndRoom(EdgeWork edge, bool atEnd, bool isAcross)
    {
        var decor = atEnd ? edge.Link.HeadDecor : edge.Link.TailDecor;
        var shape = SvekGeometry.Extremity(decor, default, 0)?.Parts.SelectMany(p => p.Segments).Max(s => Math.Abs(s.X)) ?? 0;
        var (label, role, box) = EndSizes(edge, atEnd);
        double Along((double Width, double Height) size) => isAcross ? size.Width : size.Height;
        return Along(box) + Math.Max(decor == LinkDecor.None ? TrackStep : Math.Max(DecorRoom, shape + (TrackStep / 2)), Math.Max(Along(label), Along(role)) + TrackStep);
    }

    /// <summary>
    ///     Gets the room that a link needs on both sides of its end, between it and the next links there.
    /// </summary>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <param name="below">Whether the link ends at the bottom of its node, else at the top.</param>
    /// <returns>The room before the line and after it.</returns>
    private (double Before, double After) SideRoom(EdgeWork edge, bool atEnd, bool below)
    {
        var (label, role, box) = EndSizes(edge, atEnd);

        // (the label is on one side of the line, the role beside it on the other)
        var half = box.Width == 0 ? PortStep / 2 : (box.Width / 2) + QualifierGap;
        var (first, second) = label == default ? (role.Width, 0) : (label.Width, role.Width);
        var (one, other) = (Math.Max(half, first == 0 ? 0 : first + (TrackStep / 2)), Math.Max(half, second == 0 ? 0 : second + (TrackStep / 2)));
        return below == (_diagram.RankDir == SvekRankDir.LeftToRight) ? (one, other) : (other, one);
    }

    /// <summary>
    ///     Measures what stands at an end of a link.
    /// </summary>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>The sizes of the label, the role and the box of the qualifier as from top to bottom, zero for none.</returns>
    private ((double Width, double Height) Label, (double Width, double Height) Role, (double Width, double Height) Box) EndSizes(EdgeWork edge, bool atEnd)
    {
        var link = edge.Link;
        var (label, role, qualifier) = atEnd ? (link.HeadLabel, link.HeadRole, edge.HeadQualifier) : (link.TailLabel, link.TailRole, edge.TailQualifier);
        var text = label is null ? null : Measure(label, SkinElement.SvekArrow, link.Location, TextMode.Full);
        var (_, _, width, height) = role is null ? default : MeasureMarked(role, link.Location, TextMode.Full);
        return (TurnedSize((text?.Width ?? 0, text?.Height ?? 0)), TurnedSize((width, height)), qualifier is null ? default : TurnedSize(QualifierSize(qualifier)));
    }

    /// <summary>
    ///     Gets the space between a rank and the tracks beside it that the end of a link needs.
    /// </summary>
    /// <param name="edge">The edge of the link.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>The space; the last piece of a line to a row does not go through it from top to bottom.</returns>
    private double TrackRoom(EdgeWork edge, bool atEnd) =>
        (atEnd ? edge.HeadRow : edge.TailRow) is not null && _diagram.RankDir != SvekRankDir.LeftToRight ? TrackStep : EndRoom(edge, atEnd, isAcross: false);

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
        List<SvekPoint> EndOf(SvekNode node, Column column, bool below)
        {
            if (column.Row is { } row)
            {
                row.Box = EndBox(work, node);
                var place = Turn(new SvekPoint(row.Right == true ? row.Box.Right : row.Box.X, row.Y));
                return _diagram.RankDir == SvekRankDir.LeftToRight ? [place] : [place, place with { X = column.At }];
            }

            var (shape, box) = TurnedOutline(work, node);
            if (column.IsBeside)
            {
                var y = CenterOf(box).Y;
                return [new SvekPoint(column.At > box.X ? box.Right : box.X, y), new SvekPoint(column.At, y)];
            }

            var (top, bottom) = Extent(shape, box, column.At);
            return [new SvekPoint(column.At, !work.UnitsByNode.ContainsKey(node) ? MiddleOf(work, node) : below ? bottom : top)];
        }

        var (first, last) = route.Bends.Count > 0 ? (route.Bends[0].Lane, route.Bends[^1].Lane) : (Lane.Gap, Lane.Gap);
        var points = EndOf(route.Upper, route.Over ?? route.Columns[0], below: first != Lane.OverRank);
        foreach (var bend in route.Bends)
        {
            points.Add(new SvekPoint(bend.From.At, bend.Y));
            points.Add(new SvekPoint(bend.To.At, bend.Y));
        }

        points.AddRange(Enumerable.Reverse(EndOf(route.Lower, route.Under ?? route.Columns[^1], below: last == Lane.UnderRank)));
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
        foreach (var loops in work.Edges.Where(e => ReferenceEquals(e.RepFrom, e.RepTo) && work.UnitsByNode.ContainsKey(e.RepFrom)).GroupBy(e => (Unit: work.UnitsByNode[e.RepFrom], IsAtRight: IsAtRight(e))))
        {
            _meter.Charge(work.Units.Count + work.Compounds.Count);
            SceneRect Side(SceneRect r) => loops.Key.IsAtRight ? r : Swap(r);
            var (box, need) = (Side(loops.Key.Unit.Box), LoopRoom(work, loops));
            var next = work.Units.Select(u => Side(u.Box)).Concat(work.Compounds.Select(c => Side(c.Box)))
                .Where(b => b.Y < box.Bottom && b.Bottom > box.Y && b.Right > box.Right)
                .Select(b => b.X >= box.Right ? b.X : b.Right).DefaultIfEmpty(double.PositiveInfinity).Min();
            if (box.Right + need > next)
            {
                Band(work, !loops.Key.IsAtRight, box.Right, box.Right + need - next);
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
    ///     Decides on which side of a node a link to itself is: below it in a left to right diagram, but not from a row, and
    ///     not at a port, whose name can be there.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>True when it is right of the node.</returns>
    private bool IsAtRight(EdgeWork edge) => _diagram.RankDir != SvekRankDir.LeftToRight || (edge.TailRow ?? edge.HeadRow) is not null || IsAtBorder(edge);

    /// <summary>
    ///     Gets the room that the links from a node to itself on one side of it need, with their labels.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="loops">The edges.</param>
    /// <returns>The room.</returns>
    private double LoopRoom(ScopeWork work, IEnumerable<EdgeWork> loops) =>
        loops.Max(e => LoopReach(work, e) + (e.Slot is not { } slot ? 0 : IsAtRight(e) ? slot.Width : slot.Height)) + (LoopStep * (loops.Count() - 1)) + TrackStep;

    /// <summary>
    ///     Gets how far a link from a node to itself goes from the node.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <returns>The distance, enough for what is at its ends and past the lines from the rows of the node.</returns>
    private double LoopReach(ScopeWork work, EdgeWork edge)
    {
        _meter.Charge(work.Edges.Count);
        var rows = work.Edges.Where(e => IsAtRight(edge) && !ReferenceEquals(e.RepFrom, e.RepTo)).SelectMany(RowsOf).Where(r => ReferenceEquals(r.Node, edge.RepFrom) && r.End.Right == true).ToList();
        var isAcross = IsAtRight(edge) != (_diagram.RankDir == SvekRankDir.LeftToRight);
        return rows.Select(r => r.End.Reach + Math.Min(rows.Count * RowLane, RowLaneRoom + RowLane)).Append(DecorRoom).Append(EndRoom(edge, atEnd: false, isAcross)).Append(EndRoom(edge, atEnd: true, isAcross)).Max();
    }

    /// <summary>
    ///     Gets the route of a link from a node to itself: a rectangle beside the node, larger for each further one,
    ///     or one inside a frame.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge; its label goes beside the rectangle.</param>
    /// <returns>The route.</returns>
    private List<SvekPoint> Loop(ScopeWork work, EdgeWork edge)
    {
        var (node, isAtRight) = (edge.RepFrom, IsAtRight(edge));
        SvekPoint Side(double x, double y) => isAtRight ? new SvekPoint(x, y) : new SvekPoint(y, x);
        var all = work.Edges.Where(e => ReferenceEquals(e.RepFrom, node) && ReferenceEquals(e.RepTo, node) && IsAtRight(e) == isAtRight).ToList();
        var loops = all.IndexOf(edge);
        double start, from, to, right;
        _meter.Charge(work.Edges.Count);
        if (work.UnitsByNode.ContainsKey(node))
        {
            var (shape, box) = EndOutline(work, node);
            box = isAtRight ? box : Swap(box);
            var least = Math.Min(box.Height / 4, 12);
            var middle = box.Y + (box.Height / 2);

            // (the ends of three or more are all equally far from each other)
            var half = all.Count > 2 ? box.Height * (loops + 0.5) / (2 * all.Count) : least + (((box.Height / 2) - least) * loops / 2);
            (from, to) = LoopRows(edge, box, least) ?? (middle - half, middle + half);
            start = Extent(shape, Swap(box), from).Bottom;
            right = box.Right + LoopReach(work, edge) + (LoopStep * loops);
        }
        else
        {
            // (in the frame, where dagre has kept a place for it)
            (start, var middle) = AnchorOf(work, node);
            (from, to) = (middle - (TrackStep * (loops + 1)), middle + (TrackStep * (loops + 1)));
            right = Math.Max(start + LoopReach(work, edge) + (LoopStep * loops), edge.Points.Select(p => Turn(p).X).DefaultIfEmpty(start).Max());
        }

        edge.LabelCenter = edge.Slot is not { } slot ? null : Side(right + LabelClearance + ((isAtRight ? slot.Width : slot.Height) / 2), (from + to) / 2);
        return [Side(start, from), Side(right, from), Side(right, to), Side(start, to)];
    }

    /// <summary>
    ///     Gives a route right angles again where the box of a qualifier has moved its line.
    /// </summary>
    /// <param name="route">The route.</param>
    private static void KeepRightAngles(List<SvekPoint> route)
    {
        for (var k = 1; k < route.Count; k++)
        {
            var (a, b) = (route[k - 1], route[k]);
            if (Math.Abs(a.X - b.X) > 0.01 && Math.Abs(a.Y - b.Y) > 0.01)
            {
                route.Insert(k, k > 1 && Math.Abs(route[k - 2].X - a.X) > 0.01 ? a with { Y = b.Y } : a with { X = b.X });
            }
        }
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
    /// <param name="edge">The edge of the link.</param>
    /// <param name="points">Its route.</param>
    private void RemoveCoveredCorners(EdgeWork edge, List<SvekPoint> points)
    {
        var link = edge.Link;
        if (_diagram.LineType != LineType.Polyline)
        {
            return;
        }

        while (edge.TailRow is null && link.TailDecor != LinkDecor.None && points.Count > 2 && Distance(points[0], points[1]) < DecorRoom - 0.01)
        {
            points.RemoveAt(1);
        }

        while (edge.HeadRow is null && link.HeadDecor != LinkDecor.None && points.Count > 2 && Distance(points[^1], points[^2]) < DecorRoom - 0.01)
        {
            points.RemoveAt(points.Count - 2);
        }
    }

    /// <summary>
    ///     The routes with right angles of a scope while they are planned.
    /// </summary>
    /// <param name="levels">The ranks.</param>
    private sealed class CornerPlan(List<(double Top, double Bottom)> levels)
    {
        /// <summary>Gets the top and the bottom of every rank.</summary>
        public List<(double Top, double Bottom)> Levels { get; } = levels;

        /// <summary>Gets the ends on every side of the nodes.</summary>
        public Dictionary<(SvekNode Node, bool Below, bool FromInside), List<Column>> Sides { get; } = [];

        /// <summary>Gets the ends at rows.</summary>
        public List<RowTurn> RowEnds { get; } = [];

        /// <summary>Gets the routes.</summary>
        public List<CornerRoute> Routes { get; } = [];

        /// <summary>Gets the places of the nodes that a link without a rank goes round; empty until there is one.</summary>
        public List<SceneRect> Taken { get; } = [];
    }

    /// <summary>
    ///     An end at a row, and how its line goes on.
    /// </summary>
    /// <param name="End">The end.</param>
    /// <param name="Node">The node with the row.</param>
    /// <param name="Turn">Whether the line goes on down (1), up (-1), or straight on (0).</param>
    /// <param name="Toward">Where the link goes in a left to right diagram.</param>
    /// <param name="Column">The column that the line goes on in, when it has one.</param>
    private sealed record RowTurn(RowEnd End, SvekNode Node, int Turn, double Toward = 0, Column? Column = null);

    /// <summary>
    ///     A place where a route goes down.
    /// </summary>
    /// <param name="at">The place.</param>
    /// <param name="min">The first place it can have.</param>
    /// <param name="max">The last place it can have.</param>
    private sealed class Column(double at, double min, double max)
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="Column"/> class with only one place.
        /// </summary>
        /// <param name="at">The place.</param>
        public Column(double at)
            : this(at, at, at)
        {
        }

        /// <summary>Gets or sets the place.</summary>
        public double At { get; set; } = at;

        /// <summary>Gets the first place on the side of the node.</summary>
        public double Min { get; private set; } = min;

        /// <summary>Gets the last place on the side of the node.</summary>
        public double Max { get; private set; } = max;

        /// <summary>Gets the end at a row that it belongs to, or null.</summary>
        public RowEnd? Row { get; init; }

        /// <summary>Gets a value indicating whether the line comes to its node, a point, from the side.</summary>
        public bool IsBeside { get; init; }

        /// <summary>Gets the room before it that the line and what stands at it need.</summary>
        public double RoomBefore { get; init; }

        /// <summary>Gets the room after it.</summary>
        public double RoomAfter { get; init; }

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

        /// <summary>Gets or sets the least space between it and the end before it.</summary>
        public double SpaceBefore { get; set; }

        /// <summary>
        ///     Puts it at the only place that it can have.
        /// </summary>
        /// <param name="place">The place.</param>
        public void StayAt(double place) => (At, Min, Max, First, Last) = (place, place, place, place, place);

        /// <summary>
        ///     Moves it a little, when it can move there, so that a link becomes straight.
        /// </summary>
        /// <param name="place">The place.</param>
        public void MoveTo(double place)
        {
            if (Row is null && !IsBeside && Math.Abs(place - At) < PortStep && place >= (Before is null ? First : Before.At + SpaceBefore) && place <= (After is null ? Last : After.At - After.SpaceBefore))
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

        /// <summary>Gets the end at the top of a port, when the route goes from there past its own rank, or null.</summary>
        public Column? Over { get; init; }

        /// <summary>Gets the end at the bottom of a port, when the route goes past its rank to it, or null.</summary>
        public Column? Under { get; init; }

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

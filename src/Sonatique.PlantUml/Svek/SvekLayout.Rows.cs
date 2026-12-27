// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <content>
///     The links that start or end at a row of an entity (<c>A::member --> B</c>): the line meets the left or the right
///     border of the entity in front of the row, as at PlantUML's ports (<c>svek/Ports</c>).
/// </content>
internal sealed partial class SvekLayout
{
    /// <summary>How far such a line goes straight out before it turns, at least.</summary>
    private const double RowReach = 10;

    /// <summary>How much further out each further line on one side turns.</summary>
    private const double RowLane = 6;

    /// <summary>The room of the further lines together: with more of them, they are nearer to each other.</summary>
    private const double RowLaneRoom = 30;

    /// <summary>How much longer a line may be to leave the side where a qualifier stands beside its row.</summary>
    private const double RowBoxCost = 100;

    /// <summary>
    ///     Finds the ends of the links at rows, and keeps room beside the entities where the lines go round a corner: to
    ///     the ranks above and below, and in a left to right diagram to the other nodes of the rank.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="inRow">Decides whether two units are in one row.</param>
    /// <param name="leftToRight">Whether the ranks go from left to right.</param>
    private void ReserveRowEnds(ScopeWork work, Func<Unit, Unit, bool> inRow, bool leftToRight)
    {
        var room = new Dictionary<Unit, (double Widest, int Count)>(ReferenceEqualityComparer.Instance);
        foreach (var edge in work.Edges.Where(e => (e.Link.FromRow ?? e.Link.ToRow) is not null))
        {
            var flat = work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && work.UnitsByNode.TryGetValue(edge.RepTo, out var to) && inRow(from, to);
            foreach (var atEnd in new[] { false, true })
            {
                var (row, node, rep) = atEnd ? (edge.Link.ToRow, edge.Link.To, edge.RepTo) : (edge.Link.FromRow, edge.Link.From, edge.RepFrom);
                if (row is null || !ReferenceEquals(node, rep) || !work.UnitsByNode.TryGetValue(rep, out var unit))
                {
                    continue;
                }

                var (reach, texts) = ReachOf(edge, atEnd);
                (edge.TailRow, edge.HeadRow) = atEnd ? (edge.TailRow, new RowEnd(row, reach)) : (new RowEnd(row, reach), edge.HeadRow);
                if (flat == leftToRight && !edge.Link.NoRank && !ReferenceEquals(edge.RepFrom, edge.RepTo))
                {
                    var known = room.GetValueOrDefault(unit);
                    room[unit] = (Math.Max(known.Widest, Math.Max(reach, texts)), known.Count + 1);
                }
            }
        }

        foreach (var (unit, (widest, count)) in room)
        {
            unit.MarginX = Math.Max(unit.MarginX, widest + Math.Min(RowLaneRoom, (count - 1) * RowLane));
        }
    }

    /// <summary>
    ///     Gets how far a line at a row goes straight out: past the qualifier and the shape at its end, and past the texts
    ///     there when one of them stands between the line and the entity.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>The distance, and the width of the texts at the end with their margin.</returns>
    private (double Reach, double Texts) ReachOf(EdgeWork edge, bool atEnd)
    {
        var link = edge.Link;
        var (decor, qualifier, label, role) = atEnd
            ? (link.HeadDecor, edge.HeadQualifier, link.HeadLabel, link.HeadRole)
            : (link.TailDecor, edge.TailQualifier, link.TailLabel, link.TailRole);
        var box = qualifier is null ? 0 : QualifierSize(qualifier).Width;
        var texts = new[] { label, role }.OfType<string>().Select(t => MeasureMarked(t, link.Location, TextMode.Full).Width + (4 * LabelMargin)).DefaultIfEmpty(0).Max();
        var reach = Math.Max(RowReach, (SvekGeometry.Extremity(decor, default, 0)?.ContactLength ?? 0) + RowLane);
        return (box + (label is null || role is null ? reach : Math.Max(reach, texts)), box + texts);
    }

    /// <summary>
    ///     Chooses the side of the entity for every end at a row, and how far out the line turns: the lines on one side
    ///     turn one after the other, so that they do not lie on each other and cross as little as possible.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private void ChooseRowSides(ScopeWork work)
    {
        var twins = new Dictionary<(string, double?, string, double?), int>();
        var ends = new List<(RowEnd End, SvekNode Node, int Turn, SvekPoint Far)>();

        // (the lines with a qualifier first: its box is higher than a row, so the lines beside it go to the other side)
        var boxes = new Dictionary<SvekNode, List<(double Y, bool Right)>>(ReferenceEqualityComparer.Instance);
        static bool HasBox(EdgeWork e) => (e.TailRow is not null && e.TailQualifier is not null) || (e.HeadRow is not null && e.HeadQualifier is not null);
        foreach (var edge in work.Edges.Where(e => (e.TailRow ?? e.HeadRow) is not null && !ReferenceEquals(e.RepFrom, e.RepTo)).OrderBy(e => HasBox(e) ? 0 : 1))
        {
            foreach (var (end, node, _) in RowsOf(edge))
            {
                foreach (var box in boxes.GetValueOrDefault(node, []).Where(b => Math.Abs(b.Y - end.Row!.Value.Y) < 1.5 * end.Row.Value.Height))
                {
                    end.Costs = box.Right ? (end.Costs.Left, RowBoxCost) : (RowBoxCost, end.Costs.Right);
                }
            }

            // (two links between the same rows need two lines)
            var (from, to) = ((Id: _ids[edge.RepFrom], Y: edge.TailRow?.Row?.Y), (Id: _ids[edge.RepTo], Y: edge.HeadRow?.Row?.Y));
            var key = string.CompareOrdinal(from.Id, to.Id) <= 0 ? (from.Id, from.Y, to.Id, to.Y) : (to.Id, to.Y, from.Id, from.Y);
            edge.Twin = twins.GetValueOrDefault(key);
            twins[key] = edge.Twin + 1;

            var route = RouteToRows(work, edge);
            var (tail, head) = (edge.TailRow, edge.HeadRow);
            var center = route[0].X + ((route[^1].X - route[0].X) / 2);
            tail?.Right = route[1].X > route[0].X;
            head?.Right = route[^2].X > route[^1].X;
            foreach (var (end, node, _) in RowsOf(edge).Where(e => e.Qualifier is not null))
            {
                boxes.TryAdd(node, []);
                boxes[node].Add((end.Row!.Value.Y, end.Right == true));
            }

            if (tail is not null && head is not null && tail.Right != head.Right && route.Count == 4 && route[1].X == center)
            {
                continue;
            }

            if (tail is not null)
            {
                ends.Add((tail, edge.RepFrom, TurnOf(route, atEnd: false), route[^1]));
            }

            if (head is not null)
            {
                ends.Add((head, edge.RepTo, TurnOf(route, atEnd: true), route[0]));
            }
        }

        foreach (var group in ends.GroupBy(e => (e.Node, e.End.Right, e.Turn)))
        {
            // The line of the row next to the corner is the innermost, and of one row the one that goes back the most
            var ordered = group.OrderBy(e => -e.Turn * e.End.Y).ThenBy(e => e.End.Right == true ? e.Far.X : -e.Far.X).ThenBy(e => Math.Abs(e.Far.Y - e.End.Y)).ToList();
            for (var k = 1; k < ordered.Count; k++)
            {
                ordered[k].End.Lane = k * Math.Min(RowLane, RowLaneRoom / (ordered.Count - 1));
            }
        }
    }

    /// <summary>
    ///     Gets the ends of a link that are at rows.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>The ends, each with its node and its qualifier.</returns>
    private static IEnumerable<(RowEnd End, SvekNode Node, TextBlock? Qualifier)> RowsOf(EdgeWork edge) =>
        new (RowEnd? End, SvekNode, TextBlock?)[] { (edge.TailRow, edge.RepFrom, edge.TailQualifier), (edge.HeadRow, edge.RepTo, edge.HeadQualifier) }.Where(e => e.End?.Row is not null)!;

    /// <summary>
    ///     Gets the way a line that leaves a row sideways turns.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="atEnd">Whether the row is at its second end.</param>
    /// <returns>1 for down, -1 for up, 0 for a line that goes straight on.</returns>
    private static int TurnOf(List<SvekPoint> route, bool atEnd)
    {
        var end = route[atEnd ? ^1 : 0];
        var turned = (atEnd ? Enumerable.Reverse(route) : route).FirstOrDefault(p => Math.Abs(p.Y - end.Y) > 0.5, end);
        return Math.Sign(turned.Y - end.Y);
    }

    /// <summary>
    ///     Routes a link with an end at a row: of the ways out of the left and the right side, the shortest one that
    ///     crosses no node.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge; its label loses the place that dagre gave it when the line goes another way.</param>
    /// <returns>The route.</returns>
    private List<SvekPoint> RouteToRows(ScopeWork work, EdgeWork edge)
    {
        var points = RowRoute(work, edge) ?? edge.Points.ToList();
        if (edge.Reversed && !edge.Straight)
        {
            points.Reverse();
        }

        // Between two nodes that dagre has no route for, the other end is at the middle of a side too
        var flat = edge.Straight || points.Count < 3;
        if (flat)
        {
            edge.TailRow ??= new RowEnd(null, ReachOf(edge, atEnd: false).Reach);
            edge.HeadRow ??= new RowEnd(null, ReachOf(edge, atEnd: true).Reach);
        }
        else
        {
            SnapRowEnds(work, edge, points);
        }

        edge.TailRow?.Box = EndBox(work, edge.RepFrom);
        edge.HeadRow?.Box = EndBox(work, edge.RepTo);
        static double SideCost(RowEnd? end, bool right) => right ? end?.Costs.Right ?? 0 : 1 + (end?.Costs.Left ?? 0);
        static bool[] Sides(RowEnd? end) => end is null ? [true] : end.Right is { } right ? [right] : [true, false];
        List<SvekPoint> best = points;
        var least = double.PositiveInfinity;
        SvekPoint? label = edge.LabelCenter;
        foreach (var tailRight in Sides(edge.TailRow))
        {
            foreach (var headRight in Sides(edge.HeadRow))
            {
                foreach (var (route, center) in WaysToRows(work, edge, points, flat, tailRight, headRight))
                {
                    var cost = CostOf(work, edge, route, center) + SideCost(edge.TailRow, tailRight) + SideCost(edge.HeadRow, headRight);
                    if (cost < least)
                    {
                        (best, least, label) = (route, cost, center);
                    }
                }
            }
        }

        if ((edge.TailRow ?? edge.HeadRow)!.Right is null)
        {
            // (only the sides are asked for)
            return best;
        }

        edge.LabelCenter = label;
        return IsFree(edge) && least >= CrossedNode ? FreeRoute(work, edge, best[0], best[^1]) : best;
    }

    /// <summary>
    ///     Gets the ways a link with an end at a row can go from given sides.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">Dagre's route, or the straight one between the nodes.</param>
    /// <param name="flat">Whether dagre has no route for the link.</param>
    /// <param name="tailRight">Whether the line leaves the first end at its right side.</param>
    /// <param name="headRight">Whether the line comes to the second end at its right side.</param>
    /// <returns>The routes, each with the center of its label, or null for beside its middle.</returns>
    private IEnumerable<(List<SvekPoint> Route, SvekPoint? Label)> WaysToRows(ScopeWork work, EdgeWork edge, List<SvekPoint> points, bool flat, bool tailRight, bool headRight)
    {
        static SvekPoint At(RowEnd end, bool right, double reach) => new(right ? end.Box.Right + reach : end.Box.X - reach, end.Y);
        static SvekPoint Stub(RowEnd end, bool right) => At(end, right, end.Reach + end.Lane);
        if (edge is { TailRow: { } tail, HeadRow: { } head })
        {
            var (a, b, stubA, stubB) = (At(tail, tailRight, 0), At(head, headRight, 0), Stub(tail, tailRight), Stub(head, headRight));
            var crossed = Crossed(work, edge, a, b).Select(u => u.Box).Append(tail.Box).Append(head.Box).Aggregate((r, s) => r.Union(s));
            if (tailRight == headRight)
            {
                // Out and back beside both nodes, and beside those between them (the curve goes three quarters of the way;
                // straight pieces of two links between the same rows would lie on each other)
                var outer = tailRight ? Math.Max(stubA.X, stubB.X) : Math.Min(stubA.X, stubB.X);
                var far = tailRight ? Math.Max(outer, crossed.Right + RowReach) : Math.Min(outer, crossed.X - RowReach);
                foreach (var x in new[] { outer, far }.Distinct())
                {
                    var bow = (_diagram.LineType == LineType.Curve ? Math.Max(Math.Abs(x - a.X), Math.Abs(x - b.X)) / 3 : edge.Twin * RowLane) * (tailRight ? 1 : -1);
                    yield return ([a, new(x + bow, a.Y), new(x + bow, b.Y), b], null);
                }
            }
            else
            {
                // From one side to the facing one; a further line between the same rows bulges up or down
                var faces = tailRight ? b.X - a.X > 2 * RowReach : a.X - b.X > 2 * RowReach;
                var center = a.X + ((b.X - a.X) / 2);
                var (x1, x2) = faces ? (center, center) : (stubA.X, stubB.X);
                var bulge = (edge.Twin + 1) / 2 * (edge.Twin % 2 == 1 ? 1 : -1) * (ParallelArcStep / 2);
                SvekPoint? label = flat && faces && edge.Slot is { } slot ? new(center, Math.Min(a.Y, b.Y) - (slot.Height / 2) - LabelClearance) : null;
                yield return ([a, new(x1, a.Y + bulge), new(x2, b.Y + bulge), b], label);
            }

            if (flat)
            {
                // Over or under the nodes between them
                foreach (var y in new[] { crossed.Y - (RankSep / 4) - tail.Lane, crossed.Bottom + (RankSep / 4) + tail.Lane })
                {
                    var (cornerA, cornerB) = (stubA with { Y = y }, stubB with { Y = y });
                    yield return ([a, stubA, cornerA, cornerA, cornerB, cornerB, stubB, b], null);
                }

                yield break;
            }
        }

        // Dagre's route, joined to the rows round the corners of their nodes
        List<SvekPoint> Join(RowEnd end, bool right, SvekNode node, SvekPoint next)
        {
            var stub = Stub(end, right);
            var bounds = work.UnitsByNode[node].Row is { } row ? RowBounds(row) : end.Box;
            var isPast = right ? next.X >= stub.X : next.X <= stub.X;
            if (isPast || (next.Y > bounds.Y && next.Y < bounds.Bottom))
            {
                return [At(end, right, 0), stub];
            }

            var gap = next.Y >= bounds.Bottom ? next.Y - bounds.Bottom : bounds.Y - next.Y;
            var turn = Math.Min((RankSep / 8) + end.Lane, gap / 2);
            var corner = stub with { Y = next.Y >= bounds.Bottom ? bounds.Bottom + turn : bounds.Y - turn };
            return [At(end, right, 0), stub, corner, corner];
        }

        var middle = points.Skip(1).SkipLast(1).ToList();
        yield return (
            [
                .. edge.TailRow is { } first ? Join(first, tailRight, edge.RepFrom, middle[0]) : [points[0]],
                .. middle,
                .. edge.HeadRow is { } last ? Join(last, headRight, edge.RepTo, middle[^1]).AsEnumerable().Reverse() : [points[^1]],
            ],
            edge.LabelCenter);
    }

    /// <summary>
    ///     Gets what a way of a link costs: its length, and much more for every node that it or its label crosses.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="route">The route.</param>
    /// <param name="label">The center of its label, or null for beside its middle.</param>
    /// <returns>The cost.</returns>
    private double CostOf(ScopeWork work, EdgeWork edge, List<SvekPoint> route, SvekPoint? label)
    {
        var curve = SvekGeometry.Flatten(route, CurveSteps, _diagram.LineType);
        var cost = 0.0;
        var bounds = new SceneRect(curve[0].X, curve[0].Y, 0, 0);
        for (var k = 1; k < curve.Count; k++)
        {
            cost += Distance(curve[k - 1], curve[k]);
            bounds = bounds.Union(new SceneRect(curve[k].X, curve[k].Y, 0, 0));
        }

        SceneRect? text = null;
        if (edge.Slot is { } slot)
        {
            var center = label ?? BesideMiddle(route, slot);
            text = new SceneRect(center.X - (slot.Width / 2), center.Y - (slot.Height / 2), slot.Width, slot.Height);
        }

        _meter.Charge(work.Units.Count + curve.Count);
        foreach (var unit in work.Units)
        {
            // (the line starts on the border of its own nodes)
            var isOwn = ReferenceEquals(unit.Node, edge.RepFrom) || ReferenceEquals(unit.Node, edge.RepTo);
            var box = isOwn ? Grow(unit.Box, -1) : unit.Box;
            if (box.X <= bounds.Right && box.Right >= bounds.X && box.Y <= bounds.Bottom && box.Bottom >= bounds.Y)
            {
                _meter.Charge(curve.Count / 4);
                cost += Crosses(curve, box) ? CrossedNode : 0;
            }

            cost += text is { } t && Overlaps(t, unit.Box) ? CrossedNode : 0;
        }

        return cost;
    }

    /// <summary>
    ///     An end of a link at a row of an entity, or at the middle of a side of the node at the other end of such a link.
    /// </summary>
    /// <param name="row">The row, relative to the entity, or null for the middle.</param>
    /// <param name="reach">How far the line goes straight out.</param>
    private sealed class RowEnd(SceneRect? row, double reach)
    {
        /// <summary>Gets the row, relative to the entity, or null for the middle of the node.</summary>
        public SceneRect? Row { get; } = row;

        /// <summary>Gets how far the line goes straight out.</summary>
        public double Reach { get; } = reach;

        /// <summary>Gets or sets how much further out it goes past the other lines on its side.</summary>
        public double Lane { get; set; }

        /// <summary>Gets or sets a value indicating whether the line is at the right side, or null when it is not known yet.</summary>
        public bool? Right { get; set; }

        /// <summary>Gets or sets how much longer the line may be to avoid each side.</summary>
        public (double Left, double Right) Costs { get; set; }

        /// <summary>Gets or sets the box of the node.</summary>
        public SceneRect Box { get; set; }

        /// <summary>Gets or sets how far it is from the middle of the row, to keep several lines with corners apart.</summary>
        public double Shift { get; set; }

        /// <summary>Gets the y of the end.</summary>
        public double Y => Box.Y + (Row is { } r ? r.Y + (r.Height / 2) : Box.Height / 2) + Shift;
    }
}

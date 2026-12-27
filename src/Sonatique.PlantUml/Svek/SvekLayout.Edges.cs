// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Dagre;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The edges of <see cref="SvekLayout"/>: the dagre edges of the links with their lengths, hints, and label slots,
///     and the routes after the layout (the straight lines and arcs of links in one rank, the cuts at cluster borders,
///     the clipping to the outlines of the entities), the label places, and the pointers of the notes.
/// </summary>
internal sealed partial class SvekLayout
{
    /// <summary>
    ///     Prepares the edges of the links routed in a scope: their ends, lengths, hints, and label slots.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="scope">The scope.</param>
    private void AddEdges(ScopeWork work, SvekCluster? scope)
    {
        foreach (var (link, linkScope) in _linkScopes)
        {
            if (!ReferenceEquals(linkScope, scope))
            {
                continue;
            }

            _meter.Charge(1);
            var repFrom = Representative(link.From, scope);
            var repTo = Representative(link.To, scope);
            if (ReferenceEquals(repFrom, repTo) && !ReferenceEquals(link.From, link.To))
            {
                // Both ends are inside one cluster laid out on its own, in different regions: no route
                work.Unrouted.Add(new WLink(link, []) { Drawn = false });
                continue;
            }

            // The length and the hint: a one-long link keeps its ends in one rank, up and left turn the edge around
            var length = Math.Max(1, link.Length);
            var minLen = link.Direction is LinkDirection.Left or LinkDirection.Right ? 0 : length - 1;
            var reversed = link.Direction is LinkDirection.Up or LinkDirection.Left;
            var slot = MeasureSlot(link);
            var label = new DagreEdge
            {
                MinLen = minLen,
                Weight = link.Weight,
                Width = slot?.Width ?? 0,
                Height = slot?.Height ?? 0,
                LabelPos = slot is null ? "c" : "r",
                LabelOffset = slot is null ? 0 : LabelOffset,
            };
            var name = "l" + _linkIndex[link].ToString(System.Globalization.CultureInfo.InvariantCulture);
            TextBlock? Qualifier(string? text) => text is null ? null : QualifierText(text, _diagram.Theme, _context.Text, link.Location);
            work.Edges.Add(new EdgeWork(link, label, reversed, repFrom, repTo)
            {
                Slot = slot,
                MinLen = minLen,
                Name = name,
                TailQualifier = Qualifier(link.TailQualifier),
                HeadQualifier = Qualifier(link.HeadQualifier),
            });
        }

        // The hidden edges that keep every attached note on its side of its entity
        foreach (var (note, owner) in work.AttachedNotes)
        {
            work.Edges.Add(NoteEdge(note, owner));
        }
    }

    /// <summary>
    ///     Builds the hidden edge between an attached note and its entity, as PlantUML links them for Graphviz
    ///     (<see cref="NoteEnds"/>).
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="owner">The entity it is attached to.</param>
    /// <returns>The edge; it is laid out but never drawn.</returns>
    private EdgeWork NoteEdge(SvekNote note, SvekEntity owner)
    {
        var (from, to, length) = NoteEnds(_diagram.RankDir, note.Position, note, owner);
        var minLen = length - 1;
        var link = new SvekLink(IdOfTie(note), from, to) { Style = LinkStyle.Hidden, Length = length };
        var label = new DagreEdge { MinLen = minLen, Weight = 1, LabelPos = "c" };
        return new EdgeWork(link, label, false, from, to) { MinLen = minLen, Synthetic = true, Name = "s" + _ids[note][1..] };
    }

    /// <summary>
    ///     Groups the units that links of length 1 keep in one rank into rows, ordered as Graphviz orders the ends of such
    ///     a link (the first end of the edge left of the second, above it from left to right), because dagre's ranking
    ///     raises every edge to a length of at least one rank. The notes stand next to what they are on
    ///     (<see cref="PutNotesBeside"/>).
    /// </summary>
    /// <remarks>
    ///     A row is one node of the graph, as wide as its units side by side with the space between neighbors (or the
    ///     label of the links between two of them) between them, and as high as the highest; only units with the same
    ///     compound parent form a row.
    /// </remarks>
    /// <param name="work">The scope's work.</param>
    private void FormRows(ScopeWork work)
    {
        // Union-find over the units joined by a one-rank link
        var index = new Dictionary<Unit, int>(ReferenceEqualityComparer.Instance);
        for (var k = 0; k < work.Units.Count; k++)
        {
            index[work.Units[k]] = k;
        }

        var root = Enumerable.Range(0, work.Units.Count).ToArray();
        int Find(int k)
        {
            while (root[k] != k)
            {
                k = root[k];
            }

            return k;
        }

        var flat = new List<(Unit Left, Unit Right, EdgeWork Edge)>();
        foreach (var edge in work.Edges.Where(e => e.MinLen == 0 && !ReferenceEquals(e.RepFrom, e.RepTo)))
        {
            if (work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && work.UnitsByNode.TryGetValue(edge.RepTo, out var to) && from.Parent == to.Parent)
            {
                var (left, right) = edge.Reversed ? (to, from) : (from, to);
                flat.Add((left, right, edge));
                root[Find(index[left])] = Find(index[right]);
            }
        }

        _meter.Charge((2 * (work.Units.Count + flat.Count)) + 1);
        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;

        // The notes with the unit they are on, and whether they stand before it
        var beside = new Dictionary<Unit, (Unit Target, bool Before)>(ReferenceEqualityComparer.Instance);
        foreach (var (left, right, edge) in flat)
        {
            if (NoteOf(edge) is { } note)
            {
                var before = ReferenceEquals(work.UnitsByNode[note], left);
                beside[before ? left : right] = (before ? right : left, before);
            }
        }

        // The widest label slot between every two units joined by one-rank links, in either order
        var gaps = new Dictionary<(int, int), double>();
        foreach (var (left, right, edge) in flat)
        {
            var key = (Math.Min(index[left], index[right]), Math.Max(index[left], index[right]));
            gaps[key] = Math.Max(gaps.GetValueOrDefault(key), SlotExtent(edge.Slot, leftToRight));
        }

        ReserveQualifiers(work, flat.Select(f => f.Edge).ToHashSet(), leftToRight);

        foreach (var component in work.Units.GroupBy(u => Find(index[u])).Where(g => g.Count() > 1))
        {
            var notes = component.Where(beside.ContainsKey).OrderBy(u => _noteIndex[u.Node]);
            var ordered = PutNotesBeside(OrderRow(component.Where(u => !beside.ContainsKey(u)).ToList(), flat, index), notes, beside);

            // The units side by side (stacked in a left to right diagram), centered across the row
            var row = new Row("r" + work.Rows.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), ordered[0].Parent);
            var offset = 0.0;
            for (var k = 0; k < ordered.Count; k++)
            {
                var unit = ordered[k];
                if (k > 0)
                {
                    var (a, b) = (index[ordered[k - 1]], index[unit]);
                    offset += Math.Max(SpaceBetween(ordered[k - 1], unit), gaps.GetValueOrDefault((Math.Min(a, b), Math.Max(a, b))));
                }

                (unit.RowX, unit.RowY) = leftToRight ? (0.0, offset + unit.MarginY) : (offset + unit.MarginX, 0.0);
                offset += leftToRight ? unit.OuterHeight : unit.OuterWidth;
                (unit.Row, unit.RowIndex) = (row, k);
                row.Members.Add(unit);
            }

            (row.Width, row.Height) = leftToRight ? (ordered.Max(u => u.OuterWidth), offset) : (offset, ordered.Max(u => u.OuterHeight));
            foreach (var unit in ordered)
            {
                (unit.RowX, unit.RowY) = leftToRight ? ((row.Width - unit.Width) / 2, unit.RowY) : (unit.RowX, (row.Height - unit.Height) / 2);
            }

            work.Rows.Add(row);
        }

        // A link between two units of one row is drawn in the row, not by dagre; one that may move nothing is kept from
        // dagre too (but a link between a cluster and its own content only has dagre's route)
        foreach (var edge in work.Edges)
        {
            edge.Straight = (edge.Link.NoRank && !ReferenceEquals(edge.RepFrom, edge.RepTo) && !IsAround(edge.RepFrom, edge.RepTo) && !IsAround(edge.RepTo, edge.RepFrom))
                || (work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && work.UnitsByNode.TryGetValue(edge.RepTo, out var to)
                && from.Row is not null && ReferenceEquals(from.Row, to.Row) && !ReferenceEquals(from, to));
        }
    }

    /// <summary>
    ///     Gets the note that an edge ties to what it is on, or that points along the edge.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>The note, or null for any other edge.</returns>
    private SvekNote? NoteOf(EdgeWork edge)
    {
        var pointing = _pointerNotes.GetValueOrDefault(edge.Link);
        return new[] { edge.RepFrom, edge.RepTo }.OfType<SvekNote>().FirstOrDefault(n => ReferenceEquals(n, pointing) || edge.Link.Id == IdOfTie(n));
    }

    /// <summary>
    ///     Puts the notes of a row next to what they are on, whatever the links put there; of several notes on one side the
    ///     last one is the nearest, as Graphviz places them for PlantUML.
    /// </summary>
    /// <param name="ordered">The other units of the row in their order.</param>
    /// <param name="notes">The units of the notes, in the order of the diagram.</param>
    /// <param name="beside">The unit that every note is on, and whether the note stands before it.</param>
    /// <returns>All units in row order.</returns>
    private static List<Unit> PutNotesBeside(List<Unit> ordered, IEnumerable<Unit> notes, Dictionary<Unit, (Unit Target, bool Before)> beside)
    {
        var row = new LinkedList<Unit>(ordered);
        var places = new Dictionary<Unit, LinkedListNode<Unit>>(ReferenceEqualityComparer.Instance);
        for (var place = row.First; place is not null; place = place.Next)
        {
            places[place.Value] = place;
        }

        foreach (var note in notes)
        {
            // (a note can be on another one, which can come later in a state diagram)
            var waiting = new Stack<Unit>();
            for (var unit = note; !places.ContainsKey(unit); unit = beside[unit].Target)
            {
                waiting.Push(unit);
            }

            foreach (var unit in waiting)
            {
                var (target, before) = beside[unit];
                places[unit] = before ? row.AddBefore(places[target], unit) : row.AddAfter(places[target], unit);
            }
        }

        return [.. row];
    }

    /// <summary>
    ///     Decides whether a node is a cluster that contains another node.
    /// </summary>
    /// <param name="outer">The node.</param>
    /// <param name="inner">The other node.</param>
    /// <returns>True when it is.</returns>
    private static bool IsAround(SvekNode outer, SvekNode inner) => outer is SvekCluster cluster && IsInside(inner, cluster);

    /// <summary>
    ///     Gets the space between two neighbors of a row: <see cref="NoteGap"/> between a note and its entity,
    ///     <see cref="NoteStackGap"/> between two notes of one entity, and the space between neighbors otherwise.
    /// </summary>
    /// <param name="a">The first unit.</param>
    /// <param name="b">The unit after it.</param>
    /// <returns>The space.</returns>
    private double SpaceBetween(Unit a, Unit b)
    {
        var (ta, tb) = ((a.Node as SvekNote)?.Target, (b.Node as SvekNote)?.Target);
        if (ReferenceEquals(ta, b.Node) || ReferenceEquals(tb, a.Node))
        {
            return NoteGap;
        }

        return ta is not null && ReferenceEquals(ta, tb) ? NoteStackGap : NodeSep;
    }

    /// <summary>
    ///     Gets the space a label slot needs between two units of a row.
    /// </summary>
    /// <param name="slot">The slot, or null.</param>
    /// <param name="leftToRight">Whether the row is stacked (a left to right diagram).</param>
    /// <returns>The extent of the slot along the row plus <see cref="RowLabelSpace"/>, or zero.</returns>
    private static double SlotExtent(LabelSlot? slot, bool leftToRight)
    {
        if (slot is null)
        {
            return 0;
        }

        return (leftToRight ? slot.Height : slot.Width) + RowLabelSpace;
    }

    /// <summary>
    ///     Keeps room at the units for the qualifiers of their links: on the two sides that face the other ranks, or the
    ///     neighbors for a link inside a row, and all around for a link without a rank and one from a node to itself.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="inRow">The edges between two units of a row.</param>
    /// <param name="leftToRight">Whether the ranks go from left to right.</param>
    private static void ReserveQualifiers(ScopeWork work, HashSet<EdgeWork> inRow, bool leftToRight)
    {
        foreach (var edge in work.Edges)
        {
            var around = edge.Link.NoRank || ReferenceEquals(edge.RepFrom, edge.RepTo);
            var beside = inRow.Contains(edge) != leftToRight;
            foreach (var (node, text) in new[] { (edge.RepFrom, edge.TailQualifier), (edge.RepTo, edge.HeadQualifier) })
            {
                if (text is not null && work.UnitsByNode.TryGetValue(node, out var unit))
                {
                    var (width, height) = QualifierSize(text);
                    unit.MarginX = Math.Max(unit.MarginX, beside || around ? width : 0);
                    unit.MarginY = Math.Max(unit.MarginY, !beside || around ? height : 0);
                }
            }
        }
    }

    /// <summary>
    ///     Orders the units of a row: every one-rank link's first end before its second, the earliest unit of the
    ///     diagram first among those that are free, and the earliest remaining one when the links form a cycle (Kahn's
    ///     topological order, linear in the units and links).
    /// </summary>
    /// <param name="members">The units of the row, in the order of the diagram.</param>
    /// <param name="flat">The one-rank links of the scope.</param>
    /// <param name="index">The index of every unit in the scope.</param>
    /// <returns>The units in row order.</returns>
    private static List<Unit> OrderRow(List<Unit> members, List<(Unit Left, Unit Right, EdgeWork Edge)> flat, Dictionary<Unit, int> index)
    {
        var position = new Dictionary<Unit, int>(ReferenceEqualityComparer.Instance);
        for (var k = 0; k < members.Count; k++)
        {
            position[members[k]] = k;
        }

        var incoming = new int[members.Count];
        var successors = members.Select(_ => new List<int>()).ToArray();
        foreach (var (left, right, _) in flat)
        {
            if (position.TryGetValue(left, out var l) && position.TryGetValue(right, out var r) && l != r)
            {
                successors[l].Add(r);
                incoming[r]++;
            }
        }

        var free = new PriorityQueue<int, int>();
        for (var k = 0; k < members.Count; k++)
        {
            if (incoming[k] == 0)
            {
                free.Enqueue(k, index[members[k]]);
            }
        }

        var placed = new bool[members.Count];
        var ordered = new List<Unit>(members.Count);
        var cursor = 0;
        while (ordered.Count < members.Count)
        {
            int next;
            if (free.Count > 0)
            {
                next = free.Dequeue();
                if (placed[next])
                {
                    continue;
                }
            }
            else
            {
                // A cycle: the earliest unit not yet placed breaks it
                while (placed[cursor])
                {
                    cursor++;
                }

                next = cursor;
            }

            placed[next] = true;
            ordered.Add(members[next]);
            foreach (var successor in successors[next])
            {
                incoming[successor]--;
                if (incoming[successor] == 0 && !placed[successor])
                {
                    free.Enqueue(successor, index[members[successor]]);
                }
            }
        }

        return ordered;
    }

    /// <summary>
    ///     Adds the leaf nodes of a scope's graph: every row once, at the place of its first unit, and every unit that is
    ///     not in a row.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private static void AddGraphNodes(ScopeWork work)
    {
        var added = new HashSet<Row>(ReferenceEqualityComparer.Instance);
        foreach (var unit in work.Units)
        {
            var (id, width, height, parent) = unit.Row is { } row ? (row.Id, row.Width, row.Height, row.Parent) : (unit.Id, unit.OuterWidth, unit.OuterHeight, unit.Parent);
            if (unit.Row is null || added.Add(unit.Row))
            {
                work.Graph.SetNode(id, new DagreNode { Width = width, Height = height });
                work.Graph.SetParent(id, parent);
            }
        }
    }

    /// <summary>
    ///     Adds the dagre edges of the links that dagre routes (all but the links inside a row and the links without a
    ///     rank).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private void AddGraphEdges(ScopeWork work)
    {
        foreach (var edge in work.Edges.Where(e => !e.Straight))
        {
            var (v, fromCompound) = GraphNode(work, edge.RepFrom);
            var (w, toCompound) = GraphNode(work, edge.RepTo);
            (edge.FromCompound, edge.ToCompound) = (fromCompound, toCompound);
            work.Graph.SetEdge(edge.Reversed ? w : v, edge.Reversed ? v : w, edge.Label, edge.Name);

            // A link without a rank between the same two nodes keeps clear of this one
            CountPair(work, edge);
        }
    }

    /// <summary>
    ///     Gets the graph node that a link to a node of a scope connects: its unit or the row of its unit, or the anchor
    ///     of a compound cluster (added on first use).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The representative of the link's end.</param>
    /// <returns>The graph id, and the compound cluster when the link ends at one.</returns>
    private (string Id, Compound? Compound) GraphNode(ScopeWork work, SvekNode node)
    {
        if (work.UnitsByNode.TryGetValue(node, out var unit))
        {
            return (unit.Row?.Id ?? unit.Id, null);
        }

        var compound = work.Compounds.First(c => ReferenceEquals(c.Cluster, node));
        if (compound.Anchor is null)
        {
            compound.Anchor = "a" + _ids[node][1..];
            // A box of 1: dagre cannot clip a route to a box without size
            work.Graph.SetNode(compound.Anchor, new DagreNode { Width = 1, Height = 1 });
            work.Graph.SetParent(compound.Anchor, compound.Id);
        }

        return (compound.Anchor, compound);
    }

    /// <summary>
    ///     Measures the label slot of a link: its label with a margin, its icon, and its direction triangle, and the note
    ///     on the link beside it.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>The slot, or null for a link without label or note.</returns>
    private LabelSlot? MeasureSlot(SvekLink link)
    {
        var style = _diagram.Theme[SkinElement.SvekArrow];
        (TextBlock? text, var icon, var labelW, var labelH) = link.Label is null ? default : MeasureLabel(link);
        var arrow = text is not null && link.LabelArrow != LinkLabelArrow.None;
        var arrowSize = arrow ? style.FontSize : 0;
        var (textW, textH) = text is null
            ? (0.0, 0.0)
            : (labelW + (2 * LabelMargin) + arrowSize, Math.Max(labelH + (2 * LabelMargin), arrowSize));

        _linkNotes.TryGetValue(link, out var note);
        var noteText = note is null ? null : MeasureNote(note);
        var (noteW, noteH) = noteText is null ? (0.0, 0.0) : (noteText.Width + NoteMarginLeft + NoteMarginRight, noteText.Height + (2 * NoteMarginY));
        if (text is null && note is null)
        {
            return null;
        }

        // The note goes on its side of the label, centered on it
        var position = note?.Position ?? NotePosition.Bottom;
        var horizontal = position is NotePosition.Left or NotePosition.Right;
        var width = horizontal ? textW + noteW : Math.Max(textW, noteW);
        var height = horizontal ? Math.Max(textH, noteH) : textH + noteH;
        var textBox = position switch
        {
            NotePosition.Left => new SceneRect(noteW, (height - textH) / 2, textW, textH),
            NotePosition.Right => new SceneRect(0, (height - textH) / 2, textW, textH),
            NotePosition.Top => new SceneRect((width - textW) / 2, noteH, textW, textH),
            _ => new SceneRect((width - textW) / 2, 0, textW, textH),
        };
        var noteBox = position switch
        {
            NotePosition.Left => new SceneRect(0, (height - noteH) / 2, noteW, noteH),
            NotePosition.Right => new SceneRect(textW, (height - noteH) / 2, noteW, noteH),
            NotePosition.Top => new SceneRect((width - noteW) / 2, 0, noteW, noteH),
            _ => new SceneRect((width - noteW) / 2, textH, noteW, noteH),
        };

        // A sign in the middle of the line keeps the label off on every side
        var shield = link.Middle == LinkMiddle.None ? 0 : MiddleShield;
        SceneRect Inner(SceneRect box) => box with { X = box.X + shield, Y = box.Y + shield };
        return new LabelSlot(width + (2 * shield), height + (2 * shield), text, icon, Inner(textBox), arrowSize, note, noteText, Inner(noteBox));
    }

    /// <summary>
    ///     Turns the dagre routes of a scope into the routes of its links.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    private void RouteEdges(ScopeWork work)
    {
        foreach (var edge in work.Edges.Where(e => !e.Synthetic))
        {
            _meter.Charge(edge.Points.Count + work.Units.Count + 1);
            var points = RowRoute(work, edge) ?? edge.Points.ToList();
            if (edge.Reversed && !edge.Straight)
            {
                points.Reverse();
            }

            var link = edge.Link;
            var self = ReferenceEquals(edge.RepFrom, edge.RepTo);
            if (points.Count == 2 && !self)
            {
                points = AvoidUnits(work, edge, points);
            }

            if (edge.Straight && !self)
            {
                points = SpreadParallel(work, edge, points);
            }

            if (!edge.Straight && !self)
            {
                SnapRowEnds(work, edge, points);
            }

            // A link to a compound cluster ends at its border; a label that dagre placed inside the cluster moves to
            // the part of the route outside it
            IReadOnlyList<SvekPoint> route = points;
            if (edge.FromCompound is { } fromCompound)
            {
                route = SvekGeometry.CutAtBox(route, fromCompound.Box, atEnd: false);
                edge.LabelCenter = edge.LabelCenter is { } c && SvekGeometry.Contains(ClipShape.Rectangle, fromCompound.Box, c) ? null : edge.LabelCenter;
            }

            if (edge.ToCompound is { } toCompound)
            {
                route = SvekGeometry.CutAtBox(route, toCompound.Box, atEnd: true);
                edge.LabelCenter = edge.LabelCenter is { } c && SvekGeometry.Contains(ClipShape.Rectangle, toCompound.Box, c) ? null : edge.LabelCenter;
            }

            points = route.ToList();
            ClipEnds(work, edge, points, self);
            edge.Placed = new WLink(link, points) { Drawn = link.Style != LinkStyle.Hidden };
        }

        // The qualifiers go between the entities and the lines, so the labels at the ends go beside what is left
        PlaceQualifiers(work);
        var qualifiers = work.Edges.Where(e => e.Placed is not null).SelectMany(e => new[] { e.Placed!.TailQualifier, e.Placed.HeadQualifier }).OfType<WLabel>().ToList();
        foreach (var edge in work.Edges.Where(e => e.Placed is not null))
        {
            var (link, placed) = (edge.Link, edge.Placed!);
            placed.Tail = EndLabel(work, link.TailLabel, link.Location, placed.Route, qualifiers, atEnd: false);
            placed.Head = EndLabel(work, link.HeadLabel, link.Location, placed.Route, qualifiers, atEnd: true);
        }

        // The labels are placed once every route is known, so that each keeps clear of the lines of the other drawn
        // links as well as its own, and moves onto no other label: not onto the end labels, the places of the labels
        // still to be placed, or the labels already placed
        var routed = work.Edges.Where(e => e.Placed is not null).ToList();
        var lines = routed.Select(e => DrawnLines(e.Link, e.Placed!.Route)).ToList();
        var labels = routed.Select(e => LabelBox(e, e.Placed!.Route)).ToList();
        var ends = routed.SelectMany(e => new[] { e.Placed!.Tail?.Box, e.Placed.Head?.Box, e.Placed.TailQualifier?.Box, e.Placed.HeadQualifier?.Box }).OfType<SceneRect>().ToList();
        for (var k = 0; k < routed.Count; k++)
        {
            _meter.Charge(routed.Count);
            List<List<SvekPoint>> others = routed[k].Slot?.Text is null
                ? []
                : [.. routed.Select((e, i) => (e, i)).Where(p => p.i != k && p.e.Placed!.Drawn).SelectMany(p => lines[p.i])];
            List<SceneRect> blocked = [.. ends, .. labels.Where((_, i) => i != k).OfType<SceneRect>()];
            labels[k] = PlaceLabel(work, routed[k], lines[k], others, blocked);
        }
    }

    /// <summary>
    ///     Gets the route of a link that dagre does not route (straight between the centers of its ends, or from the
    ///     border of a cluster), or of a link from a node to itself (a loop at the right of the node: dagre loops it
    ///     around the whole unit, attached notes included).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <returns>The route, or null to keep dagre's.</returns>
    private static List<SvekPoint>? RowRoute(ScopeWork work, EdgeWork edge)
    {
        static SvekPoint Center(SceneRect r) => new(r.X + (r.Width / 2), r.Y + (r.Height / 2));
        if (edge.Straight)
        {
            var (from, to) = (BoxOf(work, edge.RepFrom), BoxOf(work, edge.RepTo));
            IReadOnlyList<SvekPoint> route = [Center(from), Center(to)];
            route = work.UnitsByNode.ContainsKey(edge.RepFrom) ? route : SvekGeometry.CutAtBox(route, from, atEnd: false);
            return [.. work.UnitsByNode.ContainsKey(edge.RepTo) ? route : SvekGeometry.CutAtBox(route, to, atEnd: true)];
        }

        if (ReferenceEquals(edge.RepFrom, edge.RepTo) && work.UnitsByNode.TryGetValue(edge.RepFrom, out var unit))
        {
            // A loop at the right of the node, each further loop of the node a little wider (as Graphviz draws them)
            var loops = work.Loops.TryGetValue(unit, out var count) ? count : 0;
            work.Loops[unit] = loops + 1;
            var box = unit.MainBox;
            var (right, middle) = (box.Right, box.Y + (box.Height / 2));
            var half = Math.Min(box.Height / 4, 12);
            var boxes = new[] { edge.TailQualifier, edge.HeadQualifier }.OfType<TextBlock>().Select(q => QualifierSize(q).Width).DefaultIfEmpty(0).Max();
            var reach = 18 + (12 * loops) + boxes;
            edge.LabelCenter = edge.Slot is { } slot ? new SvekPoint(right + reach + 8 + LabelOffset + (slot.Width / 2), middle) : null;
            return
            [
                new(right, middle - half), new(right + reach, middle - half - 6), new(right + reach + 8, middle),
                new(right + reach, middle + half + 6), new(right, middle + half),
            ];
        }

        return null;
    }

    /// <summary>
    ///     Gets the box of a node of a scope: of its unit, or of its compound cluster.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>The box.</returns>
    private static SceneRect BoxOf(ScopeWork work, SvekNode node) =>
        work.UnitsByNode.TryGetValue(node, out var unit) ? unit.MainBox : work.Compounds.First(c => ReferenceEquals(c.Cluster, node)).Box;

    /// <summary>
    ///     Replaces a straight route that crosses another node of the scope by an arc over the nodes it crosses (dagre
    ///     routes a link in one rank straight from end to end).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">The two points of the route.</param>
    /// <returns>The route: the two points, or the ends with the control point of the arc between them.</returns>
    private List<SvekPoint> AvoidUnits(ScopeWork work, EdgeWork edge, List<SvekPoint> points)
    {
        // The arc bulges up (left in a left to right diagram) far enough to clear the boxes it crossed
        var (a, b) = (points[0], points[1]);
        var crossed = Crossed(work, edge, a, b);
        return crossed.Count == 0 ? points : [a, ArcPoint(work, edge, a, b, crossed, 1, 0), b];
    }

    /// <summary>
    ///     Gets the control point of an arc between the centers of two units: beside the middle of the segment, or beside
    ///     the middle of the space between the two when a wide unit has that point inside its outline, where the line has
    ///     no direction to end on it (<see cref="ClipEnds"/>), or when an arc past a note would end over a wide unit.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <param name="crossed">The units that the arc must clear.</param>
    /// <param name="side">1 for an arc that bulges up (left in a left to right diagram), -1 for one to the other side.</param>
    /// <param name="extra">What the control point is farther away than the clearance.</param>
    /// <returns>The control point.</returns>
    private SvekPoint ArcPoint(ScopeWork work, EdgeWork edge, SvekPoint a, SvekPoint b, List<Unit> crossed, int side, double extra)
    {
        SvekPoint Beside(SvekPoint middle, SvekPoint normal)
        {
            var offset = Clearance(crossed, middle, normal) + extra;
            return new SvekPoint(middle.X + (offset * normal.X), middle.Y + (offset * normal.Y));
        }

        var up = UpNormal(a, b);
        var control = Beside(new SvekPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2), new SvekPoint(side * up.X, side * up.Y));
        if (OutlineOf(work, edge.RepFrom) is not { } from || OutlineOf(work, edge.RepTo) is not { } to)
        {
            return control;
        }

        var inside = SvekGeometry.Contains(from.Shape, from.Box, control) || SvekGeometry.Contains(to.Shape, to.Box, control);
        if (!inside && !crossed.Any(u => u.Node is SvekNote))
        {
            return control;
        }

        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        var (start, end) = leftToRight
            ? (Math.Min(from.Box.Bottom, to.Box.Bottom), Math.Max(from.Box.Y, to.Box.Y))
            : (Math.Min(from.Box.Right, to.Box.Right), Math.Max(from.Box.X, to.Box.X));
        var along = leftToRight ? control.Y : control.X;
        return !inside && along >= start && along <= end ? control
            : leftToRight ? Beside(new SvekPoint((a.X + b.X) / 2, (start + end) / 2), new SvekPoint(-side, 0))
            : Beside(new SvekPoint((start + end) / 2, (a.Y + b.Y) / 2), new SvekPoint(0, -side));
    }

    /// <summary>
    ///     Gets the units of a scope (but the ends of an edge) that a straight segment crosses.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <returns>The units.</returns>
    private static List<Unit> Crossed(ScopeWork work, EdgeWork edge, SvekPoint a, SvekPoint b)
    {
        var (from, to) = (work.UnitsByNode.GetValueOrDefault(edge.RepFrom), work.UnitsByNode.GetValueOrDefault(edge.RepTo));
        return work.Units
            .Where(u => !ReferenceEquals(u, from) && !ReferenceEquals(u, to) && SegmentHitsRect(a, b, u.Box))
            .ToList();
    }

    /// <summary>
    ///     Gets how far from the middle of a segment the control point of an arc must be, along a normal, for the arc to
    ///     clear units (twice the distance of their farthest corner plus a quarter of the rank space, as the curve reaches
    ///     half way to its control point).
    /// </summary>
    /// <param name="crossed">The units; none gives zero.</param>
    /// <param name="mid">The middle of the segment.</param>
    /// <param name="normal">The side the arc bulges to.</param>
    /// <returns>The distance of the control point.</returns>
    private double Clearance(List<Unit> crossed, SvekPoint mid, SvekPoint normal)
    {
        if (crossed.Count == 0)
        {
            return 0;
        }

        var reach = crossed
            .Select(u => u.Box)
            .SelectMany(r => new[] { (r.X, r.Y), (r.Right, r.Y), (r.X, r.Bottom), (r.Right, r.Bottom) })
            .Max(c => ((c.Item1 - mid.X) * normal.X) + ((c.Item2 - mid.Y) * normal.Y));
        return 2 * (Math.Max(0, reach) + (RankSep / 4));
    }

    /// <summary>
    ///     Gets the unit normal of a segment that points up (left in a left to right diagram), the side the arcs of a row
    ///     bulge to.
    /// </summary>
    /// <param name="a">The start.</param>
    /// <param name="b">The end.</param>
    /// <returns>The normal.</returns>
    private SvekPoint UpNormal(SvekPoint a, SvekPoint b)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        var normal = length == 0 ? new SvekPoint(0, -1) : new SvekPoint(-dy / length, dx / length);
        var down = _diagram.RankDir == SvekRankDir.LeftToRight ? normal.X > 0 : normal.Y > 0;
        return down ? new SvekPoint(-normal.X, -normal.Y) : normal;
    }

    /// <summary>
    ///     Keeps the straight links between the same two nodes apart: the first keeps its route, the further ones (and
    ///     every one beside a link that dagre routes) are arcs below and above it in turn, each pair
    ///     <see cref="ParallelArcStep"/> further out (dagre does not route these links).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">Its route: two points, or the ends with the control point of an arc.</param>
    /// <returns>The route.</returns>
    private List<SvekPoint> SpreadParallel(ScopeWork work, EdgeWork edge, List<SvekPoint> points)
    {
        var count = CountPair(work, edge);
        if (count == 0)
        {
            return points;
        }

        // Every second one bulges down (right in a left to right diagram), each pair a step further out, clear of the
        // units the straight line would cross on its side
        var (a, b) = (points[0], points[^1]);
        var side = count % 2 == 1 ? -1 : 1;
        return [a, ArcPoint(work, edge, a, b, Crossed(work, edge, a, b), side, ((count + 1) / 2) * ParallelArcStep), b];
    }

    /// <summary>
    ///     Counts a link between two nodes.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <returns>The number of links counted before it between the same nodes, in either direction.</returns>
    private int CountPair(ScopeWork work, EdgeWork edge)
    {
        var (from, to) = (_ids[edge.RepFrom], _ids[edge.RepTo]);
        var key = string.CompareOrdinal(from, to) <= 0 ? (from, to) : (to, from);
        var count = work.Pairs.GetValueOrDefault(key);
        work.Pairs[key] = count + 1;
        return count;
    }

    /// <summary>
    ///     Moves the ends of a route at a unit of a row onto the unit's own part of the row (dagre ends the route on the
    ///     border of the row, aimed at the row's center, which may be over a neighbor such as an attached note): the end
    ///     moves along the row's border in front of the unit, and the route continues to the unit's center, where
    ///     <see cref="ClipEnds"/> clips it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">The route; its ends may be replaced and extended.</param>
    private void SnapRowEnds(ScopeWork work, EdgeWork edge, List<SvekPoint> points)
    {
        if (points.Count < 2)
        {
            return;
        }

        var leftToRight = _diagram.RankDir == SvekRankDir.LeftToRight;
        if (edge.FromCompound is null && work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && from.Row is { } fromRow)
        {
            SnapEnd(points, from.MainBox, RowBounds(fromRow), leftToRight, atEnd: false);
        }

        if (edge.ToCompound is null && work.UnitsByNode.TryGetValue(edge.RepTo, out var to) && to.Row is { } toRow)
        {
            SnapEnd(points, to.MainBox, RowBounds(toRow), leftToRight, atEnd: true);
        }
    }

    /// <summary>
    ///     Gets the bounds of the units of a row.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <returns>The union of their boxes.</returns>
    private static SceneRect RowBounds(Row row) => row.Members.Select(m => m.Box).Aggregate((a, b) => a.Union(b));

    /// <summary>
    ///     Moves one end of a route in front of a unit of a row.
    /// </summary>
    /// <param name="points">The route.</param>
    /// <param name="main">The box of the unit's node.</param>
    /// <param name="row">The bounds of the row.</param>
    /// <param name="leftToRight">Whether the row is stacked (a left to right diagram).</param>
    /// <param name="atEnd">True for the last point, false for the first.</param>
    private static void SnapEnd(List<SvekPoint> points, SceneRect main, SceneRect row, bool leftToRight, bool atEnd)
    {
        var end = atEnd ? points[^1] : points[0];
        var center = new SvekPoint(main.X + (main.Width / 2), main.Y + (main.Height / 2));
        var inFront = leftToRight ? end.Y >= main.Y && end.Y <= main.Bottom : end.X >= main.X && end.X <= main.Right;
        if (inFront)
        {
            return;
        }

        // The end goes to the row's border in front of the unit, on the side it came from
        var nearX = end.X < center.X ? row.X : row.Right;
        var nearY = end.Y < center.Y ? row.Y : row.Bottom;
        var snapped = leftToRight ? new SvekPoint(nearX, center.Y) : new SvekPoint(center.X, nearY);
        var onBorder = SvekGeometry.Contains(ClipShape.Rectangle, main, snapped);
        if (atEnd)
        {
            points[^1] = snapped;
            if (!onBorder)
            {
                points.Add(center);
            }
        }
        else
        {
            points[0] = snapped;
            if (!onBorder)
            {
                points.Insert(0, center);
            }
        }
    }

    /// <summary>
    ///     Moves the ends of a route onto the outlines of the entities, notes, and clusters it connects (dagre ends it on
    ///     the box of the unit, which may hold attached notes, or a shape that is not a rectangle).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">The route; its ends are replaced.</param>
    /// <param name="self">Whether the link connects a node to itself.</param>
    private static void ClipEnds(ScopeWork work, EdgeWork edge, List<SvekPoint> points, bool self)
    {
        if (points.Count < 2)
        {
            return;
        }

        var fromShape = OutlineOf(work, edge.RepFrom);
        var toShape = OutlineOf(work, edge.RepTo);

        // A straight route aims at the centers, a longer one at the next point of the route
        static SvekPoint Center((ClipShape Shape, SceneRect Box)? s, SvekPoint fallback) =>
            s is { } o ? new SvekPoint(o.Box.X + (o.Box.Width / 2), o.Box.Y + (o.Box.Height / 2)) : fallback;
        var straight = points.Count == 2 && !self;
        var towardFrom = straight ? Center(toShape, points[^1]) : points[1];
        var towardTo = straight ? Center(fromShape, points[0]) : points[^2];
        if (fromShape is { } from && edge.FromCompound is null && !SvekGeometry.Contains(from.Shape, from.Box, towardFrom))
        {
            points[0] = SvekGeometry.Clip(from.Shape, from.Box, towardFrom);
        }

        if (toShape is { } to && edge.ToCompound is null && !SvekGeometry.Contains(to.Shape, to.Box, towardTo))
        {
            points[^1] = SvekGeometry.Clip(to.Shape, to.Box, towardTo);
        }
    }

    /// <summary>
    ///     Places the qualifiers of the links as PlantUML's <c>Kal</c>: a box at the point where the route meets its end,
    ///     on the outside of the entity, and the line begins at the other side of the box. The boxes on one side of an
    ///     entity are pushed apart around their mean (<c>SvekNode.fixHoverlap</c>), here with their lines and with the
    ///     ends of the other links there, and stay in front of the side as long as they fit.
    /// </summary>
    /// <remarks>
    ///     PlantUML decides the side before the layout: beside the entity for a link of length 1, else below the first and
    ///     above the second end. Here it is the side the route comes from, which is the same but in a left to right
    ///     diagram and for a link against the ranks, where PlantUML's box is partly over the entity.
    /// </remarks>
    /// <param name="work">The scope's work; the ends of its routes are moved.</param>
    private void PlaceQualifiers(ScopeWork work)
    {
        if (!work.Edges.Exists(e => (e.TailQualifier ?? e.HeadQualifier) is not null))
        {
            return;
        }

        var ends = new List<(EdgeWork Edge, bool AtEnd, TextBlock? Text, SvekNode Node, NotePosition Side)>();
        foreach (var edge in work.Edges.Where(e => e.Placed is { Route.Count: > 1 }))
        {
            var route = edge.Placed!.Route;
            ends.Add((edge, false, edge.TailQualifier, edge.RepFrom, SideOf(work, edge, edge.RepFrom, route[0], route[1])));
            ends.Add((edge, true, edge.HeadQualifier, edge.RepTo, SideOf(work, edge, edge.RepTo, route[^1], route[^2])));
        }

        _meter.Charge(ends.Count);
        foreach (var group in ends.GroupBy(e => (e.Node, e.Side)).Where(g => g.Any(e => e.Text is not null)))
        {
            var box = EndBox(work, group.Key.Node);
            var side = group.Key.Side;
            var across = side is NotePosition.Top or NotePosition.Bottom;
            var (start, stop) = across ? (box.X, box.Right) : (box.Y, box.Bottom);

            // Every box in front of the point where its link meets the entity, then apart from its neighbors
            var row = group.Select(e =>
            {
                var size = e.Text is null ? default : QualifierSize(e.Text);
                var half = (across ? size.Width : size.Height) / 2;
                var route = e.Edge.Placed!.Route;
                var point = e.AtEnd ? route[^1] : route[0];
                return (e.Edge, e.AtEnd, e.Text, Size: size, Half: half, Reach: e.Text is null ? 0 : half + QualifierGap, At: Math.Clamp(across ? point.X : point.Y, start + half, Math.Max(start + half, stop - half)));
            }).OrderBy(e => e.At).ToList();
            var at = row.Select(e => e.At).ToArray();
            for (var k = 1; k < at.Length; k++)
            {
                at[k] = at[k - 1] + Math.Max(row[k].At - row[k - 1].At, row[k - 1].Reach + row[k].Reach);
            }

            var shift = row.Average(e => e.At) - at.Average();
            var (first, last) = (at[0] + shift - row[0].Half, at[^1] + shift + row[^1].Half);
            shift += last - first > stop - start ? (start + stop - first - last) / 2 : Math.Max(0, start - first) - Math.Max(0, last - stop);
            for (var k = 0; k < at.Length; k++)
            {
                var (edge, atEnd, text, (width, height), _, _, _) = row[k];
                var middle = text is null ? Math.Clamp(at[k] + shift, start, stop) : at[k] + shift;

                // (half the outline of the box covers the one of the entity above it and left of it)
                var (outer, corner) = side switch
                {
                    NotePosition.Top => (new SvekPoint(middle, box.Y - height), new SvekPoint(middle - (width / 2), box.Y - height + 0.5)),
                    NotePosition.Bottom => (new SvekPoint(middle, box.Bottom + height), new SvekPoint(middle - (width / 2), box.Bottom)),
                    NotePosition.Left => (new SvekPoint(box.X - width, middle), new SvekPoint(box.X - width + 0.5, middle - (height / 2))),
                    _ => (new SvekPoint(box.Right + width, middle), new SvekPoint(box.Right, middle - (height / 2))),
                };
                var (placed, label) = (edge.Placed!, text is null ? null : new WLabel(text, new SceneRect(corner.X, corner.Y, width, height)));
                if (atEnd)
                {
                    (placed.HeadQualifier, placed.Route[^1]) = (label, outer);
                }
                else
                {
                    (placed.TailQualifier, placed.Route[0]) = (label, outer);
                }
            }
        }
    }

    /// <summary>
    ///     Gets the box of the outline that a link to a node ends on.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>The box.</returns>
    private static SceneRect EndBox(ScopeWork work, SvekNode node) => OutlineOf(work, node)?.Box ?? BoxOf(work, node);

    /// <summary>
    ///     Gets the side of a node that a link comes from: for a link that dagre routes to a unit, the one that faces the
    ///     ranks the route comes from, where room is kept; else the one nearest to the end of the route.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="node">The node.</param>
    /// <param name="end">The end of the route at the node.</param>
    /// <param name="next">The next point of the route.</param>
    /// <returns>The side.</returns>
    private NotePosition SideOf(ScopeWork work, EdgeWork edge, SvekNode node, SvekPoint end, SvekPoint next)
    {
        var box = EndBox(work, node);
        if (edge.Straight || ReferenceEquals(edge.RepFrom, edge.RepTo) || !work.UnitsByNode.ContainsKey(node))
        {
            return NearestSide(box, end);
        }

        return _diagram.RankDir == SvekRankDir.LeftToRight
            ? next.X < box.X + (box.Width / 2) ? NotePosition.Left : NotePosition.Right
            : next.Y < box.Y + (box.Height / 2) ? NotePosition.Top : NotePosition.Bottom;
    }

    /// <summary>
    ///     Gets the outline that a link to a node of a scope ends on.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The representative.</param>
    /// <returns>The outline, or null for a compound cluster (the route is cut at its border instead).</returns>
    private static (ClipShape Shape, SceneRect Box)? OutlineOf(ScopeWork work, SvekNode node)
    {
        if (!work.UnitsByNode.TryGetValue(node, out var unit))
        {
            return null;
        }

        var main = unit.MainBox;
        if (node is SvekEntity entity)
        {
            var clip = entity.Image.Clip;
            return (clip.Shape, new SceneRect(main.X + clip.Box.X, main.Y + clip.Box.Y, clip.Box.Width, clip.Box.Height));
        }

        return (ClipShape.Rectangle, main);
    }

    /// <summary>
    ///     Places the label slot of a link: at the center dagre gave it, or above the middle of the route of a link in one
    ///     rank (which dagre gives no label place), then moved away from the drawn curve of the route until the label
    ///     keeps <see cref="LabelClearance"/> from the lines of every drawn link and overlaps no unit and no other label;
    ///     the note on the link is placed in the slot.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge, with its placed link.</param>
    /// <param name="own">The lines of the link (<see cref="DrawnLines"/>).</param>
    /// <param name="others">The lines of the other drawn links of the scope.</param>
    /// <param name="blocked">The boxes of the other labels.</param>
    /// <returns>The box of the label text, or null for a link without one.</returns>
    private SceneRect? PlaceLabel(ScopeWork work, EdgeWork edge, List<List<SvekPoint>> own, List<List<SvekPoint>> others, List<SceneRect> blocked)
    {
        var placed = edge.Placed!;
        if (edge.Slot is not { } slot || placed.Route.Count < 2)
        {
            return null;
        }

        var center = edge.LabelCenter ?? BesideMiddle(placed.Route, slot);
        var (x, y) = (center.X - (slot.Width / 2), center.Y - (slot.Height / 2));
        SceneRect? placedBox = null;
        if (slot.Text is { } text)
        {
            // (dagre placed the label beside its own route, which the drawn curve no longer follows exactly)
            // No place was kept for the label of a link without a rank: it may go past the boxes at its ends, on either
            // side of the line
            var reach = LabelClearSteps;
            if (edge.Straight && edge.Link.NoRank)
            {
                var (from, to) = (BoxOf(work, edge.RepFrom), BoxOf(work, edge.RepTo));
                reach += (int)Math.Max(Math.Max(from.Width, from.Height), Math.Max(to.Width, to.Height)) / 2;
            }

            var shift = ClearOfLink(work, own, others, blocked, new SceneRect(x + slot.TextBox.X, y + slot.TextBox.Y, slot.TextBox.Width, slot.TextBox.Height), reach);
            if (shift is null && edge.Link.NoRank)
            {
                var other = BesideMiddle(placed.Route, slot, before: true);
                var (left, top) = (other.X - (slot.Width / 2), other.Y - (slot.Height / 2));
                shift = ClearOfLink(work, own, others, blocked, new SceneRect(left + slot.TextBox.X, top + slot.TextBox.Y, slot.TextBox.Width, slot.TextBox.Height), reach);
                (x, y) = shift is null ? (x, y) : (left, top);
            }

            (x, y) = (x + (shift?.X ?? 0), y + (shift?.Y ?? 0));
            var box = new SceneRect(x + slot.TextBox.X, y + slot.TextBox.Y, slot.TextBox.Width, slot.TextBox.Height);
            double? angle = null;
            if (slot.ArrowSize > 0)
            {
                var direction = NearestLegAngle(placed.Route, new SvekPoint(box.X + (box.Width / 2), box.Y + (box.Height / 2)));
                angle = edge.Link.LabelArrow == LinkLabelArrow.Backward ? direction + Math.PI : direction;
            }

            placed.Label = new WLabel(text, box) { ArrowAngle = angle, Icon = slot.Icon };
            placedBox = box;
        }

        if (slot.Note is { } note)
        {
            work.LinkNotes.Add(new WNote(note, slot.NoteText!, new SceneRect(x + slot.NoteBox.X, y + slot.NoteBox.Y, slot.NoteBox.Width, slot.NoteBox.Height)));
        }

        return placedBox;
    }

    /// <summary>
    ///     Gets the box of the label text of a link where it is first placed (<see cref="PlaceLabel"/>, before it is
    ///     moved clear of the lines).
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="route">The route of its link.</param>
    /// <returns>The box, or null for a link without a label text.</returns>
    private static SceneRect? LabelBox(EdgeWork edge, List<SvekPoint> route)
    {
        if (edge.Slot is not { Text: not null } slot || route.Count < 2)
        {
            return null;
        }

        var center = edge.LabelCenter ?? BesideMiddle(route, slot);
        return new SceneRect(center.X - (slot.Width / 2) + slot.TextBox.X, center.Y - (slot.Height / 2) + slot.TextBox.Y, slot.TextBox.Width, slot.TextBox.Height);
    }

    /// <summary>
    ///     Gets the lines a link draws: the curve of its route and the outlines of the decorations at its ends and of the
    ///     sign in its middle.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="route">Its route.</param>
    /// <returns>The lines, as polylines (closed outlines end at their first point).</returns>
    private static List<List<SvekPoint>> DrawnLines(SvekLink link, List<SvekPoint> route)
    {
        var lines = new List<List<SvekPoint>> { SvekGeometry.Flatten(route, CurveSteps) };
        var tail = SvekGeometry.Extremity(link.TailDecor, route[0], SvekGeometry.ArrivalAngle(route, atEnd: false));
        var head = SvekGeometry.Extremity(link.HeadDecor, route[^1], SvekGeometry.ArrivalAngle(route, atEnd: true));
        var middle = SvekGeometry.MiddleSign(link.Middle, SvekGeometry.Shorten(route, tail?.ContactLength ?? 0, head?.ContactLength ?? 0));
        foreach (var segments in (tail?.Parts ?? []).Concat(head?.Parts ?? []).Concat(middle).Select(p => p.Segments))
        {
            var outline = segments.Where(s => s.Kind != SceneSegmentKind.Close).Select(s => new SvekPoint(s.X, s.Y)).ToList();
            if (outline.Count > 0 && segments[^1].Kind == SceneSegmentKind.Close)
            {
                outline.Add(outline[0]);
            }

            lines.Add(outline);
        }

        return lines;
    }

    /// <summary>
    ///     Gets how far a label must move, away from the lines its link draws, to keep <see cref="LabelClearance"/> from
    ///     them and from the lines of the other drawn links and overlap no unit and no other label: one pixel at a time;
    ///     a label with no clear place within its reach stays where it was placed.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="lines">The lines of the link (<see cref="DrawnLines"/>); the first is its curve.</param>
    /// <param name="others">The lines of the other drawn links of the scope.</param>
    /// <param name="blocked">The boxes of the other labels.</param>
    /// <param name="box">The box of the label.</param>
    /// <param name="reach">The most pixels it moves.</param>
    /// <returns>The shift, or null when no place within reach is clear.</returns>
    private SvekPoint? ClearOfLink(ScopeWork work, List<List<SvekPoint>> lines, List<List<SvekPoint>> others, List<SceneRect> blocked, SceneRect box, int reach)
    {
        var center = new SvekPoint(box.X + (box.Width / 2), box.Y + (box.Height / 2));

        // Away from the nearest point of the lines, or, for a label centered on the curve, above a curve that runs
        // across and right of one that runs down (on a long way, only the curve tells the direction: a sign at an end
        // would send the label off to the side)
        var nearest = lines[0][0];
        foreach (var line in reach > LabelClearSteps ? lines.Take(1) : lines)
        {
            for (var k = 1; k < line.Count; k++)
            {
                var candidate = NearestOnSegment(center, line[k - 1], line[k]);
                if (Distance(center, candidate) < Distance(center, nearest))
                {
                    nearest = candidate;
                }
            }
        }

        var (ax, ay) = (center.X - nearest.X, center.Y - nearest.Y);
        var length = Math.Sqrt((ax * ax) + (ay * ay));
        if (length < 1e-9)
        {
            var angle = NearestLegAngle(lines[0], center);
            (ax, ay, length) = Math.Abs(Math.Sin(angle)) > Math.Abs(Math.Cos(angle)) ? (1.0, 0.0, 1.0) : (0.0, -1.0, 1.0);
        }

        (ax, ay) = (ax / length, ay / length);
        var points = lines.Sum(l => l.Count) + others.Sum(l => l.Count);
        for (var shift = 0; shift <= reach; shift++)
        {
            _meter.Charge(points + work.Units.Count + blocked.Count + 1);
            var moved = new SceneRect(box.X + (ax * shift), box.Y + (ay * shift), box.Width, box.Height);
            if (lines.Concat(others).All(l => DistanceToCurve(l, moved) >= LabelClearance - 1e-9)
                && !work.Units.Any(u => Overlaps(u.Box, moved)) && !blocked.Any(b => Overlaps(b, moved)))
            {
                return new SvekPoint(ax * shift, ay * shift);
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the distance from a rectangle to a polyline (zero when they touch or cross).
    /// </summary>
    /// <param name="curve">The points of the polyline.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>The distance.</returns>
    private static double DistanceToCurve(List<SvekPoint> curve, SceneRect box)
    {
        var best = double.PositiveInfinity;
        SvekPoint[] corners = [new(box.X, box.Y), new(box.Right, box.Y), new(box.X, box.Bottom), new(box.Right, box.Bottom)];
        for (var k = 1; k < curve.Count; k++)
        {
            var (a, b) = (curve[k - 1], curve[k]);
            if (SegmentHitsRect(a, b, box))
            {
                return 0;
            }

            best = Math.Min(best, Math.Min(DistanceToRect(a, box), DistanceToRect(b, box)));
            foreach (var corner in corners)
            {
                best = Math.Min(best, Distance(corner, NearestOnSegment(corner, a, b)));
            }
        }

        return best;
    }

    /// <summary>
    ///     Gets the distance from a point to a rectangle (zero inside it).
    /// </summary>
    /// <param name="p">The point.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>The distance.</returns>
    private static double DistanceToRect(SvekPoint p, SceneRect box)
    {
        var dx = Math.Max(0, Math.Max(box.X - p.X, p.X - box.Right));
        var dy = Math.Max(0, Math.Max(box.Y - p.Y, p.Y - box.Bottom));
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    /// <summary>
    ///     Gets the point of a segment nearest to a point.
    /// </summary>
    /// <param name="p">The point.</param>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <returns>The nearest point (the start for a segment without length).</returns>
    private static SvekPoint NearestOnSegment(SvekPoint p, SvekPoint a, SvekPoint b)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var squared = (dx * dx) + (dy * dy);
        if (squared == 0)
        {
            return a;
        }

        var t = Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / squared, 0, 1);
        return new SvekPoint(a.X + (t * dx), a.Y + (t * dy));
    }

    /// <summary>
    ///     Gets the center of a label beside the middle of a route: above a route that runs across, right of one that
    ///     runs down (the middle of a three-point route is the middle of its curve, not its control point). With a note on
    ///     the link it is left of an arc that bulges to the left, because the note that the arc passes is inside the arc.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="slot">The slot of the label.</param>
    /// <param name="before">Whether it goes to the other side: below, or left.</param>
    /// <returns>The center.</returns>
    private static SvekPoint BesideMiddle(List<SvekPoint> route, LabelSlot slot, bool before = false)
    {
        SvekPoint mid;
        double dx;
        double dy;
        if (route.Count == 3)
        {
            // The quadratic curve at its middle: (a + 2c + b) / 4, running along b - a
            mid = new SvekPoint((route[0].X + (2 * route[1].X) + route[2].X) / 4, (route[0].Y + (2 * route[1].Y) + route[2].Y) / 4);
            (dx, dy) = (route[2].X - route[0].X, route[2].Y - route[0].Y);
        }
        else
        {
            // The point halfway along the polyline, and the direction of its leg
            var total = 0.0;
            for (var k = 1; k < route.Count; k++)
            {
                total += Distance(route[k - 1], route[k]);
            }

            var half = total / 2;
            (mid, dx, dy) = (route[0], route[^1].X - route[0].X, route[^1].Y - route[0].Y);
            for (var k = 1; k < route.Count; k++)
            {
                var leg = Distance(route[k - 1], route[k]);
                if (half <= leg && leg > 0)
                {
                    var t = half / leg;
                    mid = new SvekPoint(route[k - 1].X + (t * (route[k].X - route[k - 1].X)), route[k - 1].Y + (t * (route[k].Y - route[k - 1].Y)));
                    (dx, dy) = (route[k].X - route[k - 1].X, route[k].Y - route[k - 1].Y);
                    break;
                }

                half -= leg;
                mid = route[k];
            }
        }

        if (Math.Abs(dy) <= Math.Abs(dx))
        {
            return new SvekPoint(mid.X, mid.Y - ((before ? -1 : 1) * ((slot.Height / 2) + LabelClearance)));
        }

        var aside = (slot.Width / 2) + LabelClearance;
        return new SvekPoint(before != (slot.Note is not null && route.Count == 3 && route[1].X < mid.X) ? mid.X - aside : mid.X + aside, mid.Y);
    }

    /// <summary>
    ///     Places a label near one end of a route: beside the line, just off the end, and moved along the line until it
    ///     no longer overlaps an entity or a qualifier of the scope (PlantUML moves end labels away from the nodes).
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="text">The label text, or null.</param>
    /// <param name="location">The location for the exception.</param>
    /// <param name="route">The route.</param>
    /// <param name="qualifiers">The placed qualifiers.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>The label, or null.</returns>
    private WLabel? EndLabel(ScopeWork work, string? text, PlantUmlLocation location, List<SvekPoint> route, List<WLabel> qualifiers, bool atEnd)
    {
        if (text is null || route.Count < 2)
        {
            return null;
        }

        var block = Measure(text, SkinElement.SvekArrow, location, TextMode.Full);
        var (w, h) = (block.Width + (2 * LabelMargin), block.Height + (2 * LabelMargin));

        // The direction into the line from the end, and the side of the label
        var end = atEnd ? route[^1] : route[0];
        var angle = SvekGeometry.ArrivalAngle(route, atEnd) + Math.PI;
        var along = new SvekPoint(Math.Cos(angle), Math.Sin(angle));
        var (ux, uy) = (along.X, along.Y);
        var across = new SvekPoint(uy, -ux);
        var halfAlong = ((Math.Abs(along.X) * w) + (Math.Abs(along.Y) * h)) / 2;
        var halfAcross = ((Math.Abs(across.X) * w) + (Math.Abs(across.Y) * h)) / 2;
        SceneRect BoxAt(double distance)
        {
            var (cx, cy) = (end.X + (along.X * distance) + (across.X * (halfAcross + LabelOffset)), end.Y + (along.Y * distance) + (across.Y * (halfAcross + LabelOffset)));
            return new SceneRect(cx - (w / 2), cy - (h / 2), w, h);
        }

        var distance = halfAlong + LabelMargin;
        var box = BoxAt(distance);
        for (var step = 0; step < 32 && (work.Units.Any(u => Overlaps(u.MainBox, box)) || qualifiers.Exists(q => Overlaps(q.Box, box))); step++)
        {
            _meter.Charge(work.Units.Count + qualifiers.Count + 1);
            distance += 2;
            box = BoxAt(distance);
        }

        return new WLabel(block, box);
    }

    /// <summary>
    ///     Gets the side of a box nearest to a point (PlantUML's <c>getOpaleStrategy</c>, left, right, top, bottom on
    ///     ties).
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="point">The point.</param>
    /// <returns>The side.</returns>
    private static NotePosition NearestSide(SceneRect box, SvekPoint point)
    {
        var right = Math.Abs(box.Right - point.X);
        var bottom = Math.Abs(box.Bottom - point.Y);
        var left = Math.Abs(box.X - point.X);
        var top = Math.Abs(box.Y - point.Y);
        if (left <= right && left <= bottom && left <= top)
        {
            return NotePosition.Left;
        }

        if (right <= bottom && right <= left && right <= top)
        {
            return NotePosition.Right;
        }

        return top <= right && top <= bottom && top <= left ? NotePosition.Top : NotePosition.Bottom;
    }

    /// <summary>
    ///     Gets the direction of the leg of a route nearest to a point.
    /// </summary>
    /// <param name="route">The route.</param>
    /// <param name="point">The point.</param>
    /// <returns>The angle of the leg in radians (y down).</returns>
    private static double NearestLegAngle(List<SvekPoint> route, SvekPoint point)
    {
        var best = double.PositiveInfinity;
        var angle = 0.0;
        for (var k = 1; k < route.Count; k++)
        {
            var (a, b) = (route[k - 1], route[k]);
            if (a == b)
            {
                continue;
            }

            var d = DistanceToSegment(point, a, b);
            if (d < best)
            {
                (best, angle) = (d, Math.Atan2(b.Y - a.Y, b.X - a.X));
            }
        }

        return angle;
    }

    /// <summary>
    ///     Decides whether a segment crosses the inside of a rectangle (Liang-Barsky clipping).
    /// </summary>
    /// <param name="a">The start.</param>
    /// <param name="b">The end.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>True when a part of the segment of positive length is inside.</returns>
    private static bool SegmentHitsRect(SvekPoint a, SvekPoint b, SceneRect box)
    {
        var (t0, t1) = (0.0, 1.0);
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        foreach (var (p, q) in new[] { (-dx, a.X - box.X), (dx, box.Right - a.X), (-dy, a.Y - box.Y), (dy, box.Bottom - a.Y) })
        {
            if (p == 0)
            {
                if (q <= 0)
                {
                    return false;
                }

                continue;
            }

            var r = q / p;
            if (p < 0)
            {
                t0 = Math.Max(t0, r);
            }
            else
            {
                t1 = Math.Min(t1, r);
            }
        }

        return t1 - t0 > 1e-9;
    }

    /// <summary>
    ///     Decides whether two rectangles overlap with an area.
    /// </summary>
    /// <param name="a">The first.</param>
    /// <param name="b">The second.</param>
    /// <returns>True when they do.</returns>
    private static bool Overlaps(SceneRect a, SceneRect b) =>
        a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    /// <summary>
    ///     Gets the distance between two points.
    /// </summary>
    /// <param name="a">The first.</param>
    /// <param name="b">The second.</param>
    /// <returns>The distance.</returns>
    private static double Distance(SvekPoint a, SvekPoint b) => Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)));

    /// <summary>
    ///     Gets the distance from a point to a segment.
    /// </summary>
    /// <param name="p">The point.</param>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <returns>The distance.</returns>
    private static double DistanceToSegment(SvekPoint p, SvekPoint a, SvekPoint b)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var t = Math.Clamp((((p.X - a.X) * dx) + ((p.Y - a.Y) * dy)) / ((dx * dx) + (dy * dy)), 0, 1);
        return Distance(p, new SvekPoint(a.X + (t * dx), a.Y + (t * dy)));
    }

    /// <summary>
    ///     The label slot of a link: what dagre reserves room for beside the link.
    /// </summary>
    /// <param name="Width">The width.</param>
    /// <param name="Height">The height.</param>
    /// <param name="Text">The label text, or null.</param>
    /// <param name="Icon">The icon left of the label text, or null.</param>
    /// <param name="TextBox">The box of the label (with its margin, triangle, and icon) in the slot.</param>
    /// <param name="ArrowSize">The size of the triangle at the left of the label, or zero.</param>
    /// <param name="Note">The note on the link, or null.</param>
    /// <param name="NoteText">The text of the note.</param>
    /// <param name="NoteBox">The box of the note in the slot.</param>
    private sealed record LabelSlot(double Width, double Height, TextBlock? Text, LabelIcon? Icon, SceneRect TextBox, double ArrowSize, SvekNote? Note, TextBlock? NoteText, SceneRect NoteBox);

    /// <summary>
    ///     The edge of a link in a scope's graph.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <param name="label">The dagre edge label.</param>
    /// <param name="reversed">Whether the edge runs from the second end to the first.</param>
    /// <param name="repFrom">The node that stands for the first end.</param>
    /// <param name="repTo">The node that stands for the second end.</param>
    private sealed class EdgeWork(SvekLink link, DagreEdge label, bool reversed, SvekNode repFrom, SvekNode repTo)
    {
        /// <summary>Gets the link.</summary>
        public SvekLink Link { get; } = link;

        /// <summary>Gets the dagre edge label.</summary>
        public DagreEdge Label { get; } = label;

        /// <summary>Gets a value indicating whether the edge runs from the second end to the first.</summary>
        public bool Reversed { get; } = reversed;

        /// <summary>Gets the node that stands for the first end.</summary>
        public SvekNode RepFrom { get; } = repFrom;

        /// <summary>Gets the node that stands for the second end.</summary>
        public SvekNode RepTo { get; } = repTo;

        /// <summary>Gets the label slot, or null.</summary>
        public LabelSlot? Slot { get; init; }

        /// <summary>Gets the qualifier at the first end, or null.</summary>
        public TextBlock? TailQualifier { get; init; }

        /// <summary>Gets the qualifier at the second end, or null.</summary>
        public TextBlock? HeadQualifier { get; init; }

        /// <summary>Gets the name of the dagre edge.</summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>Gets a value indicating whether the edge only keeps an attached note beside its entity (never drawn).</summary>
        public bool Synthetic { get; init; }

        /// <summary>Gets or sets the compound cluster the first end is, or null.</summary>
        public Compound? FromCompound { get; set; }

        /// <summary>Gets or sets the compound cluster the second end is, or null.</summary>
        public Compound? ToCompound { get; set; }

        /// <summary>Gets the minimum number of ranks the edge spans.</summary>
        public int MinLen { get; init; }

        /// <summary>
        ///     Gets or sets a value indicating whether the link is drawn straight between its ends, not by dagre: both
        ///     are in one row, or the link has no rank.
        /// </summary>
        public bool Straight { get; set; }

        /// <summary>Gets or sets the route dagre gave, in the direction of the dagre edge.</summary>
        public List<SvekPoint> Points { get; set; } = [];

        /// <summary>Gets or sets the label center dagre gave, or null.</summary>
        public SvekPoint? LabelCenter { get; set; }

        /// <summary>Gets or sets the placed link.</summary>
        public WLink? Placed { get; set; }
    }
}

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
    ///     (<see cref="PutNotesBeside"/>). The entities on a border have rows of their own.
    /// </summary>
    /// <remarks>
    ///     A row is one node of the graph, as wide as its units side by side with the space between neighbors (or the
    ///     label of the links between two of them) between them, and as high as the highest; only units with the same
    ///     compound parent form a row.
    /// </remarks>
    /// <param name="work">The scope's work.</param>
    /// <param name="sidesInRows">The sides of borders whose entities all make a row, not only those without a link.</param>
    private void FormRows(ScopeWork work, HashSet<(string? Cluster, BorderSide? Side)> sidesInRows)
    {
        work.Rows.Clear();
        work.SquareEdges.Clear();
        foreach (var unit in work.Units)
        {
            (unit.Row, unit.MarginX, unit.MarginY) = (null, 0, 0);
        }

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
            if (work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && work.UnitsByNode.TryGetValue(edge.RepTo, out var to) && from.Parent == to.Parent
                && from.Port is null && to.Port is null)
            {
                var (left, right) = edge.Reversed ? (to, from) : (from, to);
                flat.Add((left, right, edge));
                root[Find(index[left])] = Find(index[right]);
            }
        }

        // The entities of one side of a border that nothing is linked to need no node each: a cluster can have thousands
        var linked = work.Edges.SelectMany(e => new[] { e.RepFrom, e.RepTo }).ToHashSet<SvekNode>(ReferenceEqualityComparer.Instance);
        foreach (var side in work.Units.Where(u => u.Port is not null && (sidesInRows.Contains((u.Parent, u.Port.Border)) || !linked.Contains(u.Node))).GroupBy(u => (u.Parent, u.Port!.Border)))
        {
            foreach (var unit in side)
            {
                root[index[unit]] = index[side.First()];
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

        bool InRow(Unit a, Unit b) => Find(index[a]) == Find(index[b]);
        ReserveQualifiers(work, InRow, leftToRight);
        ReserveRowEnds(work, InRow, leftToRight);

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

            if (ordered.Where(u => u.Node is SvekPointNode).ToList() is { Count: > 0 } points)
            {
                // A point is in the middle of the row, so that the two halves of its link are one straight line
                var middle = points.Average(p => leftToRight ? p.RowY + (p.Height / 2) : p.RowX + (p.Width / 2));
                var before = Math.Max(0, offset - (2 * middle));
                offset = 2 * Math.Max(middle, offset - middle);
                foreach (var unit in ordered)
                {
                    (unit.RowX, unit.RowY) = leftToRight ? (unit.RowX, unit.RowY + before) : (unit.RowX + before, unit.RowY);
                }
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
    /// <param name="inRow">Decides whether two units are in one row.</param>
    /// <param name="leftToRight">Whether the ranks go from left to right.</param>
    private static void ReserveQualifiers(ScopeWork work, Func<Unit, Unit, bool> inRow, bool leftToRight)
    {
        foreach (var edge in work.Edges)
        {
            var around = edge.Link.NoRank || ReferenceEquals(edge.RepFrom, edge.RepTo);
            var beside = (work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && work.UnitsByNode.TryGetValue(edge.RepTo, out var to) && inRow(from, to)) != leftToRight;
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
    ///     topological order, linear in the units and links). In a row with a point, what follows a unit stands right after
    ///     it, so that the point is between the two elements of its link.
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

        var hasPoint = members.Exists(u => u.Node is SvekPointNode);
        var free = new PriorityQueue<int, (int, int)>();
        for (var k = 0; k < members.Count; k++)
        {
            if (incoming[k] == 0)
            {
                free.Enqueue(k, (0, index[members[k]]));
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
                    free.Enqueue(successor, (hasPoint ? -ordered.Count : 0, index[members[successor]]));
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
        if (_diagram.LineType == LineType.Curve)
        {
            ChooseRowSides(work);
        }

        // (a link without a rank goes round the others, so it comes after them; before it those that go beside their node)
        foreach (var edge in work.Edges.Where(e => !e.Synthetic).OrderBy(e => IsFree(e) ? 2 : ReferenceEquals(e.RepFrom, e.RepTo) ? 1 : 0))
        {
            _meter.Charge(edge.Points.Count + work.Units.Count + 1);
            var link = edge.Link;
            var points = RouteOf(work, edge);
            if (edge.FromShift != default || edge.ToShift != default)
            {
                // (a line beside the middle of its nodes must not run through another element)
                _meter.Charge(points.Count * work.Units.Count);
                if (points.Skip(1).Zip(points).Any(p => Crossed(work, edge, p.First, p.Second).Count > 0))
                {
                    (edge.FromShift, edge.ToShift) = (default, default);
                    points = RouteOf(work, edge);
                }
            }

            // (dagre leads several links that are not longer than the space between two ranks along one line: all but the
            // first become arcs, as between two nodes of a row)
            for (var tries = 0; tries < 4 && LiesOnTwin(work, edge, points); tries++)
            {
                _meter.Charge(2L * work.Edges.Count);
                (edge.Straight, edge.LabelCenter) = (true, null);
                work.Pairs[PairOf(edge)] = tries + work.Edges.Count(e => e.Placed is { Drawn: true } && PairOf(e) == PairOf(edge));
                points = RouteOf(work, edge);
            }

            edge.Placed = new WLink(link, points) { Drawn = link.Style != LinkStyle.Hidden };
        }

        // The qualifiers go between the entities and the lines, so the labels at the ends go beside what is left
        PlaceQualifiers(work);
        var qualifiers = work.Edges.Where(e => e.Placed is not null).SelectMany(e => new[] { e.Placed!.TailQualifier, e.Placed.HeadQualifier }).OfType<WLabel>().ToList();
        var routed = work.Edges.Where(e => e.Placed is not null).ToList();
        var lines = routed.Select(e => DrawnLines(e.Link, e.Placed!.Route, _diagram.LineType)).ToList();
        List<List<SvekPoint>> drawn = [.. routed.Zip(lines).Where(p => p.First.Placed!.Drawn).SelectMany(p => p.Second)];
        foreach (var (edge, own) in routed.Zip(lines))
        {
            var placed = edge.Placed!;
            (placed.Tail, placed.TailRole) = EndLabels(work, edge, qualifiers, drawn, own, atEnd: false);
            (placed.Head, placed.HeadRole) = EndLabels(work, edge, qualifiers, drawn, own, atEnd: true);
        }

        // The labels are placed once every route is known, so that each keeps clear of the lines of the other drawn
        // links as well as its own, and moves onto no other label: not onto the end labels, the places of the labels
        // still to be placed, or the labels already placed. Those of links without a rank, which have no place of their
        // own, come last and keep no other label away
        var labels = routed.Select(e => IsFree(e) ? null : LabelBox(e, e.Placed!.Route)).ToList();
        var ends = PlacedLabels(work);
        foreach (var k in Enumerable.Range(0, routed.Count).OrderBy(k => IsFree(routed[k])))
        {
            _meter.Charge(4L * routed.Count);
            var others = routed[k].Slot is null ? default : CurvesAndSigns(routed.Select((e, i) => (e, i)).Where(p => p.i != k && p.e.Placed!.Drawn).Select(p => lines[p.i]));
            List<SceneRect> blocked = [.. ends, .. labels.Where((_, i) => i != k).OfType<SceneRect>()];
            labels[k] = PlaceLabel(work, routed[k], lines[k], others, blocked);
        }
    }

    /// <summary>
    ///     Gets the route of a link: with its ends on the outlines of its nodes.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge of the link; the place of its label can change.</param>
    /// <returns>The route from the first end to the second.</returns>
    private List<SvekPoint> RouteOf(ScopeWork work, EdgeWork edge)
    {
        var self = ReferenceEquals(edge.RepFrom, edge.RepTo);
        var hasRow = (edge.TailRow ?? edge.HeadRow) is not null;
        var toRow = hasRow && !self;
        var hasCorners = edge.Corners is not null;
        var points = edge.Corners ?? (toRow ? RouteToRows(work, edge) : RowRoute(work, edge) ?? edge.Points.ToList());

        // (a route to a row and one with corners are in the order of the link)
        if (edge.Reversed && !edge.Straight && !hasRow && !hasCorners)
        {
            points.Reverse();
        }

        if (toRow || hasCorners)
        {
            // (it is where it should be)
        }
        else if (IsFree(edge))
        {
            points = FreeRoute(work, edge, points[0], points[^1]);
        }
        else if (!self)
        {
            if (points.Count > 1)
            {
                (points[0], points[^1]) = (Shifted(points[0], edge.FromShift), Shifted(points[^1], edge.ToShift));
            }

            points = points.Count == 2 ? AvoidUnits(work, edge, points) : points;
            if (edge.Straight)
            {
                points = RoundNames(work, edge, SpreadParallel(work, edge, points));
            }
            else
            {
                SnapRowEnds(work, edge, points);
                LeadPastNames(work, edge, points);
            }
        }

        // A link to a compound cluster ends at its border; a label that dagre placed inside the cluster moves to
        // the part of the route outside it
        IReadOnlyList<SvekPoint> route = points;
        if (edge.FromCompound is { } fromCompound && !(self && hasCorners))
        {
            route = SvekGeometry.CutAtBox(route, fromCompound.Box, atEnd: false);
            edge.LabelCenter = edge.LabelCenter is { } c && SvekGeometry.Contains(ClipShape.Rectangle, fromCompound.Box, c) ? null : edge.LabelCenter;
        }

        if (edge.ToCompound is { } toCompound && !(self && hasCorners))
        {
            route = SvekGeometry.CutAtBox(route, toCompound.Box, atEnd: true);
            edge.LabelCenter = edge.LabelCenter is { } c && SvekGeometry.Contains(ClipShape.Rectangle, toCompound.Box, c) ? null : edge.LabelCenter;
        }

        points = route.ToList();
        if (!hasCorners)
        {
            ClipEnds(work, edge, points, self);
            RemoveCoveredCorners(edge, points);
        }

        return points;
    }

    /// <summary>
    ///     Decides whether a link lies on another one between the same two nodes that has its route, for most of its
    ///     length. One with corners or from a row has to stay where it is, and so has one from a node to a frame around it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="points">Its route.</param>
    /// <returns>True when it does.</returns>
    private bool LiesOnTwin(ScopeWork work, EdgeWork edge, List<SvekPoint> points)
    {
        if (points.Count < 2 || edge.Corners is not null || (edge.TailRow ?? edge.HeadRow) is not null || edge.Link.Style == LinkStyle.Hidden
            || ReferenceEquals(edge.RepFrom, edge.RepTo) || IsAround(edge.RepFrom, edge.RepTo) || IsAround(edge.RepTo, edge.RepFrom))
        {
            return false;
        }

        _meter.Charge(work.Edges.Count);
        var (pair, curve) = (PairOf(edge), PointsAlong(points));
        return work.Edges.Where(e => e.Placed is { Drawn: true, Route.Count: > 1 } && PairOf(e) == pair).Select(e => CurveOf(work, e)).Any(other =>
        {
            _meter.Charge(other.Count);
            return new[] { 1, 2, 3 }.Count(k => curve[curve.Count * k / 4] is var p && DistanceToCurve(other, new SceneRect(p.X, p.Y, 0, 0)) < TwinDistance) > 1;
        });
    }

    /// <summary>
    ///     Decides whether a link is one that may move nothing (<c>norank</c>), for which dagre keeps no place.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>True when it is.</returns>
    private static bool IsFree(EdgeWork edge) => edge.Straight && edge.Link.NoRank;

    /// <summary>
    ///     Decides whether a link has a note on it for which dagre keeps no place: in a row, or where the place was in a
    ///     cluster that the link ends at.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <returns>True when it has.</returns>
    private static bool IsNoteWithoutPlace(EdgeWork edge) => edge is { Slot.Note: not null, LabelCenter: null };

    /// <summary>
    ///     Routes a link without a rank: straight for the first one between two nodes, else, or when that crosses another
    ///     node or has no clear place for its label, the flattest arc on either side that does better. Where every arc
    ///     crosses something, it is the one that crosses least.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="a">The start of the route.</param>
    /// <param name="b">The end of the route.</param>
    /// <returns>The route.</returns>
    private List<SvekPoint> FreeRoute(ScopeWork work, EdgeWork edge, SvekPoint a, SvekPoint b)
    {
        // What it costs to cross every box: the other nodes, the clusters around neither end, and the places dagre keeps
        // for labels
        var places = work.Edges.Where(e => e is { LabelCenter: not null, Slot: not null })
            .Select(e => new SceneRect(e.LabelCenter!.Value.X - (e.Slot!.Width / 2), e.LabelCenter.Value.Y - (e.Slot.Height / 2), e.Slot.Width, e.Slot.Height)).ToList();
        (SceneRect Box, double Cost)[] boxes =
        [
            .. work.Units.Where(u => !ReferenceEquals(u.Node, edge.RepFrom) && !ReferenceEquals(u.Node, edge.RepTo)).Select(u => (Grow(u.Whole, LabelClearance), CrossedNode)),
            .. FrameBoxes(work, edge, whole: true).Select(b => (Grow(b, LabelClearance), CrossedFrame)),
            .. places.Select(p => (p, CrossedLabel)),
        ];
        List<SceneRect> taken = [.. places, .. FrameBoxes(work, edge, whole: false)];
        var all = work.Units.Select(u => u.Whole).Append(new SceneRect(a.X, a.Y, 0, 0)).Append(new SceneRect(b.X, b.Y, 0, 0)).Aggregate((r, s) => r.Union(s));

        // An arc that bends near one of its own nodes may go back into it, or lie flat on its side
        var own = new[] { edge.RepFrom, edge.RepTo }.Select(n => EndOutline(work, n)).Select(o => (o.Shape, Box: Grow(o.Box, 2))).ToList();

        // The middles of the other links between the two nodes: no link may lie on another one
        var twins = work.Edges
            .Where(e => !ReferenceEquals(e, edge) && (ReferenceEquals(e.RepFrom, edge.RepFrom) ? ReferenceEquals(e.RepTo, edge.RepTo) : ReferenceEquals(e.RepFrom, edge.RepTo) && ReferenceEquals(e.RepTo, edge.RepFrom)))
            .Select(e => e.Placed?.Route ?? []).Where(r => r.Count > 1).Select(PointsAlong).Select(p => p[p.Count / 2]).ToList();
        var others = edge.Slot is null ? ([], []) : CurvesAndSigns(work.Edges.Where(e => e.Placed is { Drawn: true, Route.Count: > 1 }).Select(e => DrawnLines(e.Link, e.Placed!.Route, _diagram.LineType)));
        _meter.Charge(others.Curves.Sum(l => l.Count) + others.Signs.Sum(l => l.Count));

        // (these lists are new for every link: those of the last one are not kept)
        _lineBounds.Clear();
        var count = CountPair(work, edge);
        var (mid, up, first) = (new SvekPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2), UpNormal(a, b), count % 2 == 1 ? -1 : 1);
        var start = (count + 1) / 2 * ParallelArcStep;
        List<SvekPoint> best = [a, b];
        var least = double.PositiveInfinity;

        // An even arc first; one that leans to one of its ends passes some gaps between two nodes that no even one does
        foreach (var lean in new[] { 0, -0.4, 0.4 }.TakeWhile(l => l == 0 || least >= CrossedFrame))
        {
            // (the curve goes out half as far as its control point)
            var inside = true;
            for (var offset = start; inside && offset / 2 < least; offset = Math.Max(FreeArcStep, offset * 1.1))
            {
                inside = offset == start;
                foreach (var side in offset == 0 ? [first] : new[] { first, -first })
                {
                    _meter.Charge(boxes.Length + (CurveSteps * (twins.Count + 1)));
                    List<SvekPoint> route = offset == 0 ? [a, b] :
                        [a, new(mid.X + (side * offset * up.X) + (lean * (b.X - a.X)), mid.Y + (side * offset * up.Y) + (lean * (b.Y - a.Y))), b];
                    var drawn = route.ToList();
                    ClipEnds(work, edge, drawn, self: false);
                    var curve = SvekGeometry.Flatten(drawn, CurveSteps, _diagram.LineType);
                    if (offset > start && curve.Exists(p => DistanceToRect(p, all) > FreeArcRoom))
                    {
                        continue;
                    }

                    inside = true;
                    var cost = (offset / 2) + (CrossedNode * own.Count(o => curve.Skip(2).SkipLast(2).Any(p => SvekGeometry.Contains(o.Shape, o.Box, p)))) + (twins.Exists(t => DistanceToCurve(curve, new SceneRect(t.X, t.Y, 0, 0)) < ParallelArcStep / 4) ? 1000 * CrossedNode : 0);
                    for (var k = 0; k < boxes.Length && cost < least; k++)
                    {
                        cost += Crosses(curve, boxes[k].Box) ? boxes[k].Cost : 0;
                    }

                    if (cost < least && edge.Slot is { } slot)
                    {
                        cost += FreePlace(work, slot, drawn, [curve], others, taken, [], [LabelClearance], least - cost).Cost;
                    }

                    if (cost < least)
                    {
                        (best, least) = (route, cost);
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    ///     Gets the boxes of what the compound clusters draw that is in the way of a link without a rank.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="whole">
    ///     Whether to give only the clusters around neither end. Else, for a label, a cluster around one of them gives its
    ///     border and its header too.
    /// </param>
    /// <returns>The boxes.</returns>
    private IEnumerable<SceneRect> FrameBoxes(ScopeWork work, EdgeWork edge, bool whole)
    {
        _meter.Charge(work.Compounds.Count);
        foreach (var (cluster, box) in work.Compounds.Where(c => c.Cluster.Image is { Padding: > 0 }).Select(c => (c.Cluster, c.Box)))
        {
            if (!IsAround(cluster, edge.RepFrom) && !IsAround(cluster, edge.RepTo))
            {
                if (!whole || !(ReferenceEquals(cluster, edge.RepFrom) || ReferenceEquals(cluster, edge.RepTo)))
                {
                    yield return box;
                }
            }
            else if (!whole)
            {
                var (header, border) = (cluster.Image!.HeaderHeight + FrameBorder, FrameBorder);
                yield return box with { Height = header };
                yield return box with { Y = box.Bottom - border, Height = border };
                yield return box with { Width = border };
                yield return box with { X = box.Right - border, Width = border };
            }
        }
    }

    /// <summary>
    ///     Gets points along the curve of a link that has its route, for the links that are routed after it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge, with its placed link.</param>
    /// <returns>The points, the same list each time.</returns>
    private List<SvekPoint> CurveOf(ScopeWork work, EdgeWork edge)
    {
        if (!work.Curves.TryGetValue(edge, out var curve))
        {
            curve = PointsAlong(edge.Placed!.Route);
            _meter.Charge(curve.Count);
            work.Curves.Add(edge, curve);
        }

        return curve;
    }

    /// <summary>
    ///     Gets points along the curve of a route, a straight one too (whose curve has no points between its ends).
    /// </summary>
    /// <param name="route">The route; at least two points.</param>
    /// <returns>The points.</returns>
    private List<SvekPoint> PointsAlong(List<SvekPoint> route) => SvekGeometry.Flatten(
        route.Count > 2 ? route : [route[0], new((route[0].X + route[1].X) / 2, (route[0].Y + route[1].Y) / 2), route[1]], CurveSteps, _diagram.LineType);

    /// <summary>
    ///     Decides whether a polyline crosses a rectangle.
    /// </summary>
    /// <param name="curve">The points of the polyline.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>True when it does.</returns>
    private static bool Crosses(List<SvekPoint> curve, SceneRect box)
    {
        for (var k = 1; k < curve.Count; k++)
        {
            if (IsNear(curve[k - 1], curve[k], box) && SegmentHitsRect(curve[k - 1], curve[k], box))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Decides whether the rectangle around a segment overlaps another one (a quick test before an exact one).
    /// </summary>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>True when it does.</returns>
    private static bool IsNear(SvekPoint a, SvekPoint b, SceneRect box) =>
        (a.X < box.Right || b.X < box.Right) && (a.X > box.X || b.X > box.X) && (a.Y < box.Bottom || b.Y < box.Bottom) && (a.Y > box.Y || b.Y > box.Y);

    /// <summary>
    ///     Makes a rectangle larger on every side.
    /// </summary>
    /// <param name="box">The rectangle.</param>
    /// <param name="by">How much.</param>
    /// <returns>The larger one.</returns>
    private static SceneRect Grow(SceneRect box, double by) => new(box.X - by, box.Y - by, box.Width + (2 * by), box.Height + (2 * by));

    /// <summary>
    ///     Gets the route of a link that dagre does not route (straight between the centers of its ends, or from the
    ///     border of a cluster), or of a link from a node to itself (a loop at the right of the node: dagre loops it
    ///     around the whole unit, attached notes included). A loop that something is in the way of goes to the side of the
    ///     node with the least in its way, unless it has a row or a qualifier.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <returns>The route, or null to keep dagre's.</returns>
    private List<SvekPoint>? RowRoute(ScopeWork work, EdgeWork edge)
    {
        if (edge.Straight)
        {
            var (from, to) = (BoxOf(work, edge.RepFrom), BoxOf(work, edge.RepTo));
            IReadOnlyList<SvekPoint> route = [CenterOf(from), CenterOf(to)];
            route = work.UnitsByNode.ContainsKey(edge.RepFrom) ? route : SvekGeometry.CutAtBox(route, from, atEnd: false);
            return [.. work.UnitsByNode.ContainsKey(edge.RepTo) ? route : SvekGeometry.CutAtBox(route, to, atEnd: true)];
        }

        if (ReferenceEquals(edge.RepFrom, edge.RepTo) && work.UnitsByNode.TryGetValue(edge.RepFrom, out var unit))
        {
            // A loop at the right of the node, each further loop of the node a little wider (as Graphviz draws them)
            var loops = work.Loops.TryGetValue(unit, out var count) ? count : 0;
            work.Loops[unit] = loops + 1;
            var box = unit.MainBox;
            var middle = box.Y + (box.Height / 2);
            var half = Math.Min(box.Height / 4, 12);
            var (start, stop) = (middle - half, middle + half);
            var rows = LoopRows(edge, box, half);
            if (rows is not null)
            {
                (start, stop) = rows.Value;
                middle = (start + stop) / 2;
            }

            var bend = start <= stop ? 6 : -6;
            var boxes = new[] { edge.TailQualifier, edge.HeadQualifier }.OfType<TextBlock>().Select(q => QualifierSize(q).Width).DefaultIfEmpty(0).Max();
            var reach = 18 + (12 * loops) + boxes;
            SvekPoint At(NotePosition side, double along, double away) => side switch
            {
                NotePosition.Left => new(box.X - away, along),
                NotePosition.Top => new(box.X + (box.Width / 2) + along - middle, box.Y - away),
                NotePosition.Bottom => new(box.X + (box.Width / 2) + along - middle, box.Bottom + away),
                _ => new(box.Right + away, along),
            };
            List<SvekPoint> Loop(NotePosition side) => [At(side, start, 0), At(side, start - bend, reach), At(side, middle, reach + 8), At(side, stop + bend, reach), At(side, stop, 0)];
            SvekPoint? Label(NotePosition side) => edge.Slot is not { } slot ? null
                : At(side, middle, reach + 8 + LabelOffset + ((side is NotePosition.Top or NotePosition.Bottom ? slot.Height : slot.Width) / 2));
            var best = NotePosition.Right;
            var least = rows is null && boxes == 0 ? InTheWay(work, edge, Loop(best), Label(best)) : 0;
            foreach (var side in new[] { NotePosition.Left, NotePosition.Bottom, NotePosition.Top }.TakeWhile(_ => least > 0))
            {
                var here = InTheWay(work, edge, Loop(side), Label(side));
                (best, least) = here < least ? (side, here) : (best, least);
            }

            edge.LabelCenter = Label(best);
            return Loop(best);
        }

        return null;
    }

    /// <summary>
    ///     Counts what is in the way of a link from a node to itself.
    /// </summary>
    /// <param name="work">The scope's work; the links with a route count.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="route">A route for it, whose ends can be moved onto the outline of the node.</param>
    /// <param name="center">Where the center of its label slot is first placed beside that route, if it has one.</param>
    /// <returns>
    ///     The number of lines that cross it, but for the other links from the node to itself, ten for each other node and
    ///     for the name of its own port, and ten when its label is on a node wherever it goes beside the route.
    /// </returns>
    private int InTheWay(ScopeWork work, EdgeWork edge, List<SvekPoint> route, SvekPoint? center)
    {
        var curve = PointsAlong(route);
        var around = curve.Select(p => new SceneRect(p.X, p.Y, 0, 0)).Aggregate((r, s) => r.Union(s));
        _meter.Charge(work.Edges.Count + work.Units.Count);

        // (the label only counts where nothing beside the loop is free for it, with the ends where they will be drawn)
        var isHidden = false;
        if (center is { } first && IsOnNode(first))
        {
            ClipEnds(work, edge, route, self: true);
            isHidden = IsOnNode(FreePlace(work, edge.Slot!, route, DrawnLines(edge.Link, route, _diagram.LineType), ([], []), [], [], LabelSpaces, double.PositiveInfinity).Center);
        }

        var nodes = work.Units.Count(u => ReferenceEquals(u.Node, edge.RepFrom) ? u.NameBox is { } name && Crosses(curve, name) : Crosses(curve, u.Whole));
        return (10 * nodes) + (isHidden ? 10 : 0) + work.Edges.Count(e =>
        {
            if (e.Placed is not { Drawn: true, Route.Count: > 1 } || (ReferenceEquals(e.RepFrom, edge.RepFrom) && ReferenceEquals(e.RepTo, edge.RepFrom)))
            {
                return false;
            }

            var line = CurveOf(work, e);
            var isNear = Crosses(line, around);
            _meter.Charge(isNear ? line.Count * curve.Count / 4 : line.Count / 8);
            return isNear && curve.Exists(p => DistanceToCurve(line, new SceneRect(p.X, p.Y, 0, 0)) < 1);
        });

        bool IsOnNode(SvekPoint c) => IsCovered(work, [], [], new SceneRect(c.X - (edge.Slot!.Width / 2), c.Y - (edge.Slot.Height / 2), edge.Slot.Width, edge.Slot.Height));
    }

    /// <summary>
    ///     Gets where a link from an entity to itself starts and stops when it has an end at a row: between two rows, or from
    ///     one of them to the entity itself.
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="box">The box of the entity.</param>
    /// <param name="half">Half the height of such a link without a row.</param>
    /// <returns>The two heights, or null for a link without a row.</returns>
    private static (double Start, double Stop)? LoopRows(EdgeWork edge, SceneRect box, double half)
    {
        if ((edge.TailRow ?? edge.HeadRow) is not { Row: { } row })
        {
            return null;
        }

        double At(RowEnd? end) => end is { Row: { } r } ? box.Y + r.Y + (r.Height / 2) : double.NaN;
        var (start, stop) = (At(edge.TailRow), At(edge.HeadRow));
        var other = box.Y + row.Y + (row.Height / 2);
        other += other + (2 * half) < box.Bottom ? 2 * half : -2 * half;

        // (a further one goes round the first)
        other -= (edge.TailRow ?? edge.HeadRow)!.Shift;
        var (up, down) = (edge.TailRow?.Shift ?? 0, edge.HeadRow?.Shift ?? 0);
        (up, down) = start == stop && up == down ? (-4, 4) : (up, down);
        return double.IsNaN(start) ? (other, stop + down) : double.IsNaN(stop) ? (start + up, other) : (start + up, stop + down);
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
    ///     no direction to end on it (<see cref="ClipEnds"/>), or when an arc past a note or to the point of an
    ///     association would end over a wide unit. (At a point, half of the extra keeps it in front of a low unit.)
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

        var toPoint = crossed.Count == 0 && (edge.RepFrom is SvekPointNode || edge.RepTo is SvekPointNode);
        extra = toPoint ? extra / 2 : extra;
        var up = UpNormal(a, b);
        var control = Beside(new SvekPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2), new SvekPoint(side * up.X, side * up.Y));
        if (OutlineOf(work, edge.RepFrom) is not { } from || OutlineOf(work, edge.RepTo) is not { } to)
        {
            return control;
        }

        var inside = SvekGeometry.Contains(from.Shape, from.Box, control) || SvekGeometry.Contains(to.Shape, to.Box, control);
        if (!inside && !toPoint && !crossed.Any(u => u.Node is SvekNote))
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
            .Select(u => u.Whole)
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
    ///     <see cref="ParallelArcStep"/> further out, and less when there are many (dagre does not route these links).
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
        _meter.Charge(work.Edges.Count);
        var pair = PairOf(edge);
        var step = Math.Min(ParallelArcStep, ParallelArcRoom / work.Edges.Count(e => PairOf(e) == pair));
        return [a, ArcPoint(work, edge, a, b, Crossed(work, edge, a, b), side, ((count + 1) / 2) * step), b];
    }

    /// <summary>
    ///     Counts a link between two nodes.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge of the link.</param>
    /// <returns>The number of links counted before it between the same nodes, in either direction.</returns>
    private int CountPair(ScopeWork work, EdgeWork edge)
    {
        var key = PairOf(edge);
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
        if (edge.FromCompound is null && edge.TailRow is null && work.UnitsByNode.TryGetValue(edge.RepFrom, out var from) && from.Row is { } fromRow)
        {
            SnapEnd(points, from.MainBox, RowBounds(fromRow), leftToRight, edge.FromShift, atEnd: false);
        }

        if (edge.ToCompound is null && edge.HeadRow is null && work.UnitsByNode.TryGetValue(edge.RepTo, out var to) && to.Row is { } toRow)
        {
            SnapEnd(points, to.MainBox, RowBounds(toRow), leftToRight, edge.ToShift, atEnd: true);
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
    /// <param name="shift">How far from the middle of the node the link ends.</param>
    /// <param name="atEnd">True for the last point, false for the first.</param>
    private static void SnapEnd(List<SvekPoint> points, SceneRect main, SceneRect row, bool leftToRight, SvekPoint shift, bool atEnd)
    {
        var end = atEnd ? points[^1] : points[0];
        var center = Shifted(CenterOf(main), shift);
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
    ///     the box of the unit, which may hold attached notes, or a shape that is not a rectangle). An end at a row stays.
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
        static SvekPoint Center((ClipShape Shape, SceneRect Box)? s, SvekPoint shift, SvekPoint fallback) =>
            s is { } o ? Shifted(CenterOf(o.Box), shift) : fallback;
        static SvekPoint Clip(ClipShape shape, SceneRect box, SvekPoint shift, SvekPoint toward)
        {
            if (shift == default)
            {
                return SvekGeometry.Clip(shape, box, toward);
            }

            // (halves the line from beside the center until its end is on the outline)
            var (inside, outside) = (Center((shape, box), shift, toward), toward);
            for (var k = 0; k < 30; k++)
            {
                var middle = new SvekPoint((inside.X + outside.X) / 2, (inside.Y + outside.Y) / 2);
                (inside, outside) = SvekGeometry.Contains(shape, box, middle) ? (middle, outside) : (inside, middle);
            }

            return inside;
        }

        var straight = points.Count == 2 && !self;
        var towardFrom = straight ? Center(toShape, edge.ToShift, points[^1]) : points[1];
        var towardTo = straight ? Center(fromShape, edge.FromShift, points[0]) : points[^2];
        if (fromShape is { } from && edge.FromCompound is null && edge.TailRow is null && !SvekGeometry.Contains(from.Shape, from.Box, towardFrom))
        {
            points[0] = Clip(from.Shape, from.Box, edge.FromShift, towardFrom);
        }

        if (toShape is { } to && edge.ToCompound is null && edge.HeadRow is null && !SvekGeometry.Contains(to.Shape, to.Box, towardTo))
        {
            points[^1] = Clip(to.Shape, to.Box, edge.ToShift, towardTo);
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

        // (the ends at each row are a group of their own, so that every box stays in front of its row)
        var ends = new List<(EdgeWork Edge, bool AtEnd, TextBlock? Text, SvekNode Node, NotePosition Side, SceneRect? Row)>();
        foreach (var edge in work.Edges.Where(e => e.Placed is { Route.Count: > 1 }))
        {
            var route = edge.Placed!.Route;
            ends.Add((edge, false, edge.TailQualifier, edge.RepFrom, SideOf(work, edge, edge.RepFrom, edge.TailRow, route[1]), edge.TailRow?.Row));
            ends.Add((edge, true, edge.HeadQualifier, edge.RepTo, SideOf(work, edge, edge.RepTo, edge.HeadRow, route[^2]), edge.HeadRow?.Row));
        }

        _meter.Charge(ends.Count);
        var before = ends.Select(e => e.Edge).Distinct().ToDictionary(e => e, e => e.Placed!.Route.ToList());
        var boxed = new List<(EdgeWork Edge, bool AtEnd, NotePosition Side, SceneRect Box)>();
        foreach (var group in ends.GroupBy(e => (e.Node, e.Side, e.Row)).Where(g => g.Any(e => e.Text is not null)))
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
                var end = e.AtEnd ? route[^1] : route[0];
                var point = across ? end.X : end.Y;
                return (e.Edge, e.AtEnd, e.Text, Size: size, Half: half, Reach: e.Text is null ? 0 : half + QualifierGap, Point: point, At: Math.Clamp(point, start + half, Math.Max(start + half, stop - half)));
            }).OrderBy(e => e.Point).ToList();
            double[] Fit()
            {
                var places = row.Select(e => e.At).ToArray();
                double Apart(int k) => row[k - 1].Reach + row[k].Reach;
                for (var k = 1; k < places.Length; k++)
                {
                    places[k] = places[k - 1] + Math.Max(row[k].At - row[k - 1].At, Apart(k));
                }

                var shift = row.Average(e => e.At) - places.Average();
                shift += Math.Max(0, start - (places[0] + shift - row[0].Half));
                for (var k = places.Length - 1; k >= 0; k--)
                {
                    places[k] = Math.Min(places[k] + shift, k == places.Length - 1 ? stop - row[k].Half : places[k + 1] - Apart(k + 1));
                }

                // (a side that is too short: over both its ends alike)
                var over = Math.Max(0, start - (places[0] - row[0].Half));
                return places.Select(p => p + (over / 2)).ToArray();
            }

            // An end without a box is at the entity itself: where the side is too short for the row, such ends stand
            // together between the boxes, so that no box hides them
            var at = Fit();
            int[] Bare() => Enumerable.Range(0, at.Length).Where(k => row[k].Text is null).ToArray();
            if (Bare() is [var low, .., var high] && at[high] - at[low] > stop - start)
            {
                row = row.Select((e, k) => (End: e, Group: e.Text is null ? 1 : k < row.Count / 2 ? 0 : 2)).OrderBy(e => e.Group).Select(e => e.End).ToList();
                at = Fit();
            }

            var bare = Bare();
            var inside = bare.Length == 0 ? 0 : Math.Max(Math.Min(0, stop - at[bare[^1]]), start - at[bare[0]]);
            for (var k = 0; k < at.Length; k++)
            {
                var (edge, atEnd, text, (width, height), _, _, _, _) = row[k];
                var middle = at[k] + inside;

                // (half the outline of the box covers the one of the entity above it and left of it)
                var (outer, corner) = side switch
                {
                    NotePosition.Top => (new SvekPoint(middle, box.Y - height), new SvekPoint(middle - (width / 2), box.Y - height + 0.5)),
                    NotePosition.Bottom => (new SvekPoint(middle, box.Bottom + height), new SvekPoint(middle - (width / 2), box.Bottom)),
                    NotePosition.Left => (new SvekPoint(box.X - width, middle), new SvekPoint(box.X - width + 0.5, middle - (height / 2))),
                    _ => (new SvekPoint(box.Right + width, middle), new SvekPoint(box.Right, middle - (height / 2))),
                };
                var placed = edge.Placed!;
                placed.Route[atEnd ? ^1 : 0] = outer;
                if (text is not null)
                {
                    var label = new WLabel(text, new SceneRect(corner.X, corner.Y, width, height));
                    (placed.TailQualifier, placed.HeadQualifier) = atEnd ? (placed.TailQualifier, label) : (label, placed.HeadQualifier);
                    boxed.Add((edge, atEnd, side, label.Box));
                }
            }
        }

        foreach (var (edge, route) in before)
        {
            FollowEnds(work, edge, route);
        }

        // (twice: what is done at one end of a short link may bend its other end)
        foreach (var (edge, atEnd, side, box) in boxed.Concat(boxed))
        {
            LeaveQualifier(edge.Placed!.Route, atEnd, atEnd ? edge.Link.HeadDecor : edge.Link.TailDecor, side, box);
        }

        foreach (var (edge, _) in before.Where(e => e.Key.Corners is not null))
        {
            KeepRightAngles(edge.Placed!.Route);
        }
    }

    /// <summary>
    ///     Moves the inner points of an arc and of a loop with their ends, so that they keep their form; an arc still
    ///     reaches both ends from outside.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge; its ends are where they stay.</param>
    /// <param name="before">Its route before the ends were moved.</param>
    private static void FollowEnds(ScopeWork work, EdgeWork edge, List<SvekPoint> before)
    {
        var route = edge.Placed!.Route;
        if (edge.Corners is not null)
        {
            if (route.Count == 2 && Math.Abs(route[0].X - route[1].X) > 0.01 && Math.Abs(route[0].Y - route[1].Y) > 0.01)
            {
                // (only one end of a straight line was moved: it goes over in the middle)
                var isDown = before[0].X == before[1].X;
                var (x, y) = ((route[0].X + route[1].X) / 2, (route[0].Y + route[1].Y) / 2);
                route.InsertRange(1, isDown ? [route[0] with { Y = y }, route[1] with { Y = y }] : [route[0] with { X = x }, route[1] with { X = x }]);
            }
            else if (route.Count > 2)
            {
                // The first piece and the last one stay upright or level
                route[1] = before[0].X == before[1].X ? route[1] with { X = route[0].X } : route[1] with { Y = route[0].Y };
                route[^2] = before[^1].X == before[^2].X ? route[^2] with { X = route[^1].X } : route[^2] with { Y = route[^1].Y };
            }
        }
        else if (edge.Straight && route.Count == 3)
        {
            var (dx, dy) = ((route[0].X + route[2].X - before[0].X - before[2].X) / 2, (route[0].Y + route[2].Y - before[0].Y - before[2].Y) / 2);
            var control = new SvekPoint(route[1].X + dx, route[1].Y + dy);

            // From a point inside one of its nodes the arc would come from there: it bends midway between the ends instead,
            // in the direction in which they are farther apart if it can
            var (width, height) = (Math.Abs(route[0].X - route[2].X), Math.Abs(route[0].Y - route[2].Y));
            var middle = new SvekPoint((route[0].X + route[2].X) / 2, (route[0].Y + route[2].Y) / 2);
            var (byX, byY) = (control with { X = middle.X }, control with { Y = middle.Y });
            var nodes = new[] { EndOutline(work, edge.RepFrom), EndOutline(work, edge.RepTo) };
            SvekPoint[] places = width > height ? [control, byX, byY, middle] : [control, byY, byX, middle];
            route[1] = places.FirstOrDefault(p => !nodes.Any(n => SvekGeometry.Contains(n.Shape, Grow(n.Box, 1), p)), control);
        }
        else if (ReferenceEquals(edge.RepFrom, edge.RepTo) && route.Count == 5)
        {
            var out6 = route[0].Y <= route[4].Y ? 6 : -6;
            route[1] = route[1] with { Y = route[0].Y - out6 };
            route[2] = route[2] with { Y = (route[0].Y + route[4].Y) / 2 };
            route[3] = route[3] with { Y = route[4].Y + out6 };
        }
    }

    /// <summary>
    ///     Leads a route out of the box of a qualifier, so that the box hides neither the line nor the shape at its end.
    /// </summary>
    /// <param name="route">The route; its end is at the middle of the outer side of the box.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <param name="decor">The shape at the end.</param>
    /// <param name="side">The side of the entity the box is on.</param>
    /// <param name="box">The box.</param>
    private void LeaveQualifier(List<SvekPoint> route, bool atEnd, LinkDecor decor, NotePosition side, SceneRect box)
    {
        var end = route[atEnd ? ^1 : 0];
        var (ox, oy) = side switch
        {
            NotePosition.Top => (0, -1),
            NotePosition.Bottom => (0, 1),
            NotePosition.Left => (-1, 0),
            _ => (1, 0),
        };
        var half = (ox == 0 ? box.Width : box.Height) / 2;
        var reach = (SvekGeometry.Extremity(decor, end, 0)?.ContactLength ?? 0) + QualifierGap;
        double Outward(SvekPoint p) => ((p.X - end.X) * ox) + ((p.Y - end.Y) * oy);
        double Aside(SvekPoint p) => ox == 0 ? p.X - end.X : p.Y - end.Y;
        bool Behind(double x, double y) => x > box.X + 1 && x < box.Right - 1 && y > box.Y + 1 && y < box.Bottom - 1;
        bool ShapeBehind(double angle) => (SvekGeometry.Extremity(decor, end, angle)?.Parts ?? [])
            .SelectMany(p => p.Segments).Any(s => s.Kind != SceneSegmentKind.Close && Behind(s.X, s.Y));

        // (a square or a socket goes over the end of the line, so it is behind the box whatever the line does)
        var over = ShapeBehind(Math.Atan2(-oy, -ox));
        bool Hidden()
        {
            _meter.Charge(route.Count);
            var line = route.Count == 2 ? Crosses(route, Grow(box, -1)) : SvekGeometry.Flatten(route, 2 * CurveSteps, _diagram.LineType).Any(p => Behind(p.X, p.Y));
            return line || (!over && ShapeBehind(SvekGeometry.ArrivalAngle(route, atEnd)));
        }

        // The border of the entity's row may be behind the box: from there the line would turn back
        while (route.Count > 2 && route[atEnd ? ^2 : 1] is var p && Outward(p) < reach - 1
            && (Math.Abs(Aside(p)) <= half + QualifierGap || Outward(route[atEnd ? ^3 : 2]) >= reach))
        {
            route.RemoveAt(atEnd ? route.Count - 2 : 1);
        }

        // A line that goes along the box or back to the entity begins straight out, and then goes round the corner; a
        // short straight one goes only half the way to its other end
        var next = route[atEnd ? ^2 : 1];
        reach = route.Count == 2 && Outward(next) > 0 ? Math.Min(reach, Outward(next) / 2) : reach;
        double[] asides = [0, Math.CopySign(half + QualifierGap, Aside(next))];
        for (var k = 0; k < asides.Length && Hidden(); k++)
        {
            route.Insert(atEnd ? route.Count - 1 - k : 1 + k, new SvekPoint(end.X + (ox * reach) + (Math.Abs(oy) * asides[k]), end.Y + (oy * reach) + (Math.Abs(ox) * asides[k])));
        }
    }

    /// <summary>
    ///     Gets the box of the outline that a link to a node ends on.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>The box.</returns>
    private static SceneRect EndBox(ScopeWork work, SvekNode node) => EndOutline(work, node).Box;

    /// <summary>
    ///     Gets the outline that a link to a node ends on, also to a compound cluster.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="node">The node.</param>
    /// <returns>The outline.</returns>
    private static (ClipShape Shape, SceneRect Box) EndOutline(ScopeWork work, SvekNode node) => OutlineOf(work, node) ?? (ClipShape.Rectangle, BoxOf(work, node));

    /// <summary>
    ///     Gets the side of a node that a link comes from: for a link that dagre routes to a unit, the one that faces the
    ///     ranks the route comes from, where room is kept; else the one the next point of the route is farthest from.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge.</param>
    /// <param name="node">The node.</param>
    /// <param name="row">The row that the link meets there, or null.</param>
    /// <param name="next">The next point of the route.</param>
    /// <returns>The side.</returns>
    private NotePosition SideOf(ScopeWork work, EdgeWork edge, SvekNode node, RowEnd? row, SvekPoint next)
    {
        if (row is not null)
        {
            return row.Right == false ? NotePosition.Left : NotePosition.Right;
        }

        var box = EndBox(work, node);
        if (edge.Straight || ReferenceEquals(edge.RepFrom, edge.RepTo) || !work.UnitsByNode.ContainsKey(node))
        {
            return new[]
            {
                (Side: NotePosition.Right, Space: next.X - box.Right), (Side: NotePosition.Left, Space: box.X - next.X),
                (Side: NotePosition.Bottom, Space: next.Y - box.Bottom), (Side: NotePosition.Top, Space: box.Y - next.Y),
            }.MaxBy(s => s.Space).Side;
        }

        return _diagram.RankDir == SvekRankDir.LeftToRight
            ? next.X < box.X + (box.Width / 2) ? NotePosition.Left : NotePosition.Right
            : next.Y < box.Y + (box.Height / 2) ? NotePosition.Top : NotePosition.Bottom;
    }

    /// <summary>
    ///     Gets the center of a box.
    /// </summary>
    /// <param name="r">The box.</param>
    /// <returns>The center.</returns>
    private static SvekPoint CenterOf(SceneRect r) => new(r.X + (r.Width / 2), r.Y + (r.Height / 2));

    /// <summary>
    ///     Moves a point.
    /// </summary>
    /// <param name="p">The point.</param>
    /// <param name="shift">How far.</param>
    /// <returns>The point.</returns>
    private static SvekPoint Shifted(SvekPoint p, SvekPoint shift) => new(p.X + shift.X, p.Y + shift.Y);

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
    ///     the note on the link is placed in the slot. A label or a note that something is still in the way of goes with
    ///     its slot to the best place along the line.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge, with its placed link.</param>
    /// <param name="own">The lines of the link (<see cref="DrawnLines"/>).</param>
    /// <param name="others">The lines of the other drawn links of the scope: their curves, and their arrow heads and other signs.</param>
    /// <param name="blocked">The boxes of the other labels.</param>
    /// <returns>The box of the label text, or null for a link without one.</returns>
    private SceneRect? PlaceLabel(ScopeWork work, EdgeWork edge, List<List<SvekPoint>> own, (List<List<SvekPoint>> Curves, List<List<SvekPoint>> Signs) others, List<SceneRect> blocked)
    {
        var placed = edge.Placed!;
        if (edge.Slot is not { } slot || placed.Route.Count < 2)
        {
            return null;
        }

        // (dagre placed the label beside its own route, which the drawn curve no longer follows exactly.) A note on a link
        // that dagre keeps no place for stays beside the middle of the line only where nothing is
        var center = edge.LabelCenter ?? BesideMiddle(placed.Route, slot);
        SceneRect At(SceneRect part) => part with { X = center.X - (slot.Width / 2) + part.X, Y = center.Y - (slot.Height / 2) + part.Y };
        List<List<SvekPoint>> lines = [.. others.Curves, .. others.Signs];
        List<SceneRect> boxes = [.. work.LinkNotes.Select(n => n.Box), .. FrameBoxes(work, edge, whole: false)];
        var isNote = IsNoteWithoutPlace(edge);
        var shift = IsFree(edge) || (slot.Text is null && !isNote) ? null
            : ClearOfLink(work, own, lines, isNote ? [.. blocked, .. boxes] : blocked, At(isNote ? new SceneRect(0, 0, slot.Width, slot.Height) : slot.TextBox));
        center = Shifted(center, shift ?? default);
        if (IsFree(edge) || (isNote && shift is null) || (placed.Drawn && (IsHidden(slot.TextBox) || IsHidden(slot.NoteBox))))
        {
            center = FreePlace(work, slot, placed.Route, own, others, blocked, boxes, LabelSpaces, double.PositiveInfinity).Center;
        }
        else if (placed.Drawn && slot.Text is not null && IsAstray(At(slot.TextBox)) && FreePlace(work, slot, placed.Route, own, others, blocked, boxes, LabelSpaces, OwnLine + 1) is { Cost: <= OwnLine } place)
        {
            // (on its own line at worst: there it still says whose label it is)
            center = place.Center;
        }

        SceneRect? placedBox = null;
        if (slot.Text is { } text)
        {
            var box = At(slot.TextBox);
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
            work.LinkNotes.Add(new WNote(note, slot.NoteText!, At(slot.NoteBox)));
        }

        return placedBox;

        bool IsHidden(SceneRect part) =>
            part.Width > 0 && IsCovered(work, [.. own, .. lines], [.. PlacedLabels(work), .. work.LinkNotes.Select(n => n.Box)], At(part));

        // (nearer to the curve of another link, so that a reader takes it for the label of that one)
        bool IsAstray(SceneRect box)
        {
            var distance = DistanceToCurve(own[0], box) - LabelMargin;
            return distance > 0 && LinesNear(others.Curves, Grow(box, distance)).Exists(l => DistanceToBox(l.A, l.B, box) < distance);
        }
    }

    /// <summary>
    ///     Decides whether a line runs through a label or a note, or whether it is on an element, the name of a port or
    ///     another label.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="lines">The lines.</param>
    /// <param name="labels">The boxes of the other labels.</param>
    /// <param name="box">The box of the label.</param>
    /// <returns>True when it is.</returns>
    private bool IsCovered(ScopeWork work, List<List<SvekPoint>> lines, List<SceneRect> labels, SceneRect box)
    {
        _meter.Charge(work.Units.Count + labels.Count);
        var inner = Grow(box, -LabelMargin);
        return LinesNear(lines, inner).Exists(l => SegmentHitsRect(l.A, l.B, inner)) || labels.Exists(b => Overlaps(b, inner))
            || work.Units.Exists(u => Overlaps(u.MainBox, inner) || (u.NameBox is { } name && Overlaps(name, inner)));
    }

    /// <summary>
    ///     Gets the boxes of the labels on links that have their place.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <returns>The boxes.</returns>
    private List<SceneRect> PlacedLabels(ScopeWork work)
    {
        _meter.Charge(4L * work.Edges.Count);
        return work.Edges.Select(e => e.Placed).OfType<WLink>()
            .SelectMany(p => new[] { p.Tail, p.Head, p.TailRole, p.HeadRole, p.TailQualifier, p.HeadQualifier, p.Label }).OfType<WLabel>().Select(l => l.Box).ToList();
    }

    /// <summary>
    ///     Finds a place for the label slot of a link anywhere along it: right beside its line, on either side, as near to its
    ///     middle as it is clear. There it is on no node and no other label, and no other line is nearer to it than its
    ///     own. Where no place is clear, it is one closer to the line, and then the one with the least in its way: that can
    ///     be a place on its own line, which still says whose label it is, but rather where the line crosses the text than
    ///     where it runs along it.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="slot">The slot.</param>
    /// <param name="route">The route of the link.</param>
    /// <param name="own">The lines of the link (<see cref="DrawnLines"/>).</param>
    /// <param name="others">The lines of the other drawn links of the scope: their curves, and their arrow heads and other signs.</param>
    /// <param name="texts">The boxes of the other labels.</param>
    /// <param name="boxes">The boxes of notes and frames to keep off.</param>
    /// <param name="spaces">The spaces it may leave to its line, the best first; 0 puts it on the line.</param>
    /// <param name="below">What the cost must be below: a dearer place is not searched for.</param>
    /// <returns>The center of the slot, and the cost of what is in its way: 0 for a clear place, infinite for none.</returns>
    private (SvekPoint Center, double Cost) FreePlace(ScopeWork work, LabelSlot slot, List<SvekPoint> route, List<List<SvekPoint>> own, (List<List<SvekPoint>> Curves, List<List<SvekPoint>> Signs) others, List<SceneRect> texts, List<SceneRect> boxes, double[] spaces, double below)
    {
        var curve = PointsAlong(route);
        var reach = Grow(curve.Select(p => new SceneRect(p.X, p.Y, 0, 0)).Aggregate((r, s) => r.Union(s)), slot.Width + slot.Height + (8 * LabelClearance));
        _meter.Charge(work.Units.Count + texts.Count + boxes.Count);
        var units = work.Units.Select(u => u.Whole).Where(u => Overlaps(u, reach)).ToList();
        var labels = texts.Concat(boxes).Where(b => Overlaps(b, reach)).ToList();

        // (a fifth of the height of the letters is empty above them, so two texts can be nearer than their boxes)
        var above = LabelMargin + (_diagram.Theme[SkinElement.SvekArrow].FontSize / 5);
        var letters = texts.Select(b => b with { Y = b.Y + Math.Min(above, b.Height / 5), Height = b.Height - Math.Min(above, b.Height / 5) }).Concat(boxes).Where(b => Overlaps(b, reach)).ToList();
        var curves = LinesNear(others.Curves, reach).Count;
        var lines = LinesNear(others.Signs, reach, more: true);
        var middle = curve.Count / 2;
        var best = BesideMiddle(route, slot);
        var least = below;

        // (close beside the line and on it only when every other place has more in its way than its own line)
        var places = spaces.TakeWhile(s => s >= LabelMargin || least > OwnLine)
            .SelectMany(s => Enumerable.Range(1, curve.Count - 2).OrderBy(k => Math.Abs(k - middle)).Select(k => (Space: s, K: k)));
        foreach (var (space, k) in places)
        {
            var (dx, dy, length) = (curve[k + 1].X - curve[k - 1].X, curve[k + 1].Y - curve[k - 1].Y, Distance(curve[k - 1], curve[k + 1]));
            if (length < 1e-9)
            {
                continue;
            }

            // Above a line that runs across and right of one that runs down, then the other side
            var (nx, ny) = (-dy / length, dx / length);
            var first = Math.Abs(nx) > Math.Abs(ny) ? Math.Sign(nx) : -Math.Sign(ny);
            var isTight = space is TightSpace;
            foreach (var side in space == 0 ? [first] : new[] { first, -first })
            {
                // (a curve that bends towards the label pushes it off a little, but then it is not close beside it)
                for (var push = space; push <= (isTight ? space : 4 * LabelClearance); push += LabelClearance / 2)
                {
                    _meter.Charge(curve.Count + ((units.Count + labels.Count) / 16));
                    var away = space == 0 ? 0 : side * (((Math.Abs(nx) * slot.Width) + (Math.Abs(ny) * slot.Height)) / 2 + push);
                    var center = new SvekPoint(curve[k].X + (away * nx), curve[k].Y + (away * ny));
                    var box = new SceneRect(center.X - (slot.Width / 2), center.Y - (slot.Height / 2), slot.Width, slot.Height);
                    var toCurve = DistanceToCurve(own[0], box);
                    var distance = toCurve < space - 1e-9 ? toCurve : own.Skip(1).Aggregate(toCurve, (d, l) => Math.Min(d, DistanceToCurve(l, box)));
                    if (distance < space - 1e-9)
                    {
                        continue;
                    }

                    var inner = Grow(box, -LabelMargin);
                    var cost = (30000.0 * units.Count(u => Overlaps(u, box))) + (10000 * (isTight ? letters.Count(b => Overlaps(b, inner)) : labels.Count(b => Overlaps(b, box))))
                        + (space > 0 ? 0 : IsStruck(curve, slot, box) ? StruckLabel : OwnLine);

                    // (beside its own arrow head the label is farther from its line than from the head)
                    var fromCurve = Math.Max(distance, toCurve - LabelMargin);
                    var near = Grow(box, fromCurve);
                    var i = 0;
                    for (; i < lines.Count && cost < least; i++)
                    {
                        var (a, b) = lines[i];
                        if (IsNear(a, b, near))
                        {
                            var gap = DistanceToBox(a, b, box);
                            cost += gap == 0 && SegmentHitsRect(a, b, inner) ? 100 : gap < (i < curves ? fromCurve : distance) ? NearerLine : 0;
                        }
                    }

                    // (most of the segments only need the quick test)
                    _meter.Charge(i / 4);
                    if (cost < least)
                    {
                        (best, least) = (center, cost);
                    }

                    break;
                }

                if (least == 0)
                {
                    return (best, 0);
                }
            }
        }

        return (best, least < below ? least : double.PositiveInfinity);
    }

    /// <summary>
    ///     Decides whether a line runs along a label: over more than half of the width it is in the middle half of the height.
    /// </summary>
    /// <param name="curve">The points of the line.</param>
    /// <param name="slot">The slot of the label.</param>
    /// <param name="box">Where the slot is.</param>
    /// <returns>True when it does.</returns>
    private static bool IsStruck(List<SvekPoint> curve, LabelSlot slot, SceneRect box)
    {
        var text = slot.Text is null ? slot.NoteBox : slot.TextBox;
        var (left, middle) = (box.X + text.X, box.Y + text.Y + (text.Height / 2));
        return curve.Zip(curve.Skip(1), (a, b) =>
        {
            // (the piece above and below the text can be longer than the text)
            var (from, to) = (Math.Max(Math.Min(a.X, b.X), left), Math.Min(Math.Max(a.X, b.X), left + text.Width));
            return to > from && Math.Abs(a.Y + ((b.Y - a.Y) * (((from + to) / 2) - a.X) / (b.X - a.X)) - middle) < text.Height / 4 ? to - from : 0;
        }).Sum() > text.Width / 2;
    }

    /// <summary>
    ///     Gets the box of the label text of a link where it is first placed (<see cref="PlaceLabel"/>, before it is
    ///     moved clear of the lines).
    /// </summary>
    /// <param name="edge">The edge.</param>
    /// <param name="route">The route of its link.</param>
    /// <returns>The box, or null for a link without a label text.</returns>
    private SceneRect? LabelBox(EdgeWork edge, List<SvekPoint> route)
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
    /// <param name="type">How the route is drawn.</param>
    /// <returns>The lines, as polylines (closed outlines end at their first point).</returns>
    private static List<List<SvekPoint>> DrawnLines(SvekLink link, List<SvekPoint> route, LineType type)
    {
        var lines = new List<List<SvekPoint>> { type == LineType.Curve ? SvekGeometry.Flatten(route, CurveSteps) : route };
        var tail = SvekGeometry.Extremity(link.TailDecor, route[0], SvekGeometry.ArrivalAngle(route, atEnd: false));
        var head = SvekGeometry.Extremity(link.HeadDecor, route[^1], SvekGeometry.ArrivalAngle(route, atEnd: true));
        var middle = SvekGeometry.MiddleSign(link.Middle, SvekGeometry.Shorten(route, tail?.ContactLength ?? 0, head?.ContactLength ?? 0), type);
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
    ///     Sorts the lines of links (<see cref="DrawnLines"/>): only the curve of a link says whose label is beside it.
    /// </summary>
    /// <param name="links">The lines of each link.</param>
    /// <returns>The curves, and the outlines of the arrow heads and other signs.</returns>
    private static (List<List<SvekPoint>> Curves, List<List<SvekPoint>> Signs) CurvesAndSigns(IEnumerable<List<List<SvekPoint>>> links)
    {
        var (curves, signs) = (new List<List<SvekPoint>>(), new List<List<SvekPoint>>());
        foreach (var lines in links)
        {
            curves.Add(lines[0]);
            signs.AddRange(lines.Skip(1));
        }

        return (curves, signs);
    }

    /// <summary>
    ///     Gets how far a label must move, away from the lines its link draws, to keep <see cref="LabelClearance"/> from
    ///     them and from the lines of the other drawn links and overlap no unit and no other label: one pixel at a time;
    ///     at most <see cref="LabelClearSteps"/>.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="lines">The lines of the link (<see cref="DrawnLines"/>); the first is its curve.</param>
    /// <param name="others">The lines of the other drawn links of the scope.</param>
    /// <param name="blocked">The boxes of the other labels.</param>
    /// <param name="box">The box of the label.</param>
    /// <returns>The shift, or null when no place within reach is clear.</returns>
    private SvekPoint? ClearOfLink(ScopeWork work, List<List<SvekPoint>> lines, List<List<SvekPoint>> others, List<SceneRect> blocked, SceneRect box)
    {
        var center = new SvekPoint(box.X + (box.Width / 2), box.Y + (box.Height / 2));

        // Away from the nearest point of the lines, or, for a label centered on the curve, above a curve that runs
        // across and right of one that runs down
        var nearest = lines[0][0];
        foreach (var line in lines)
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
        List<List<SvekPoint>> all = [.. lines, .. others];

        // (a line with corners can have a clear place beside another piece of it)
        return FirstClear(work, all, blocked, box, Enumerable.Range(0, LabelClearSteps + 1).Select(s => new SvekPoint(ax * s, ay * s)))
            ?? (_diagram.LineType == LineType.Curve ? null : FirstClear(work, all, blocked, box, PlacesAlong(lines[0], box)));
    }

    /// <summary>
    ///     Gets the first place where a label keeps a distance to all lines and is on no unit, no name of a port and no
    ///     other label.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="lines">The lines.</param>
    /// <param name="blocked">The boxes of the other labels.</param>
    /// <param name="box">The box of the label.</param>
    /// <param name="shifts">How far it moves to each place.</param>
    /// <param name="clearance">The distance to the lines.</param>
    /// <returns>The shift, or null when no place is clear.</returns>
    private SvekPoint? FirstClear(ScopeWork work, List<List<SvekPoint>> lines, List<SceneRect> blocked, SceneRect box, IEnumerable<SvekPoint> shifts, double clearance = LabelClearance)
    {
        // Only what is near the places is measured again at each of them
        var places = shifts.Select(s => (Shift: s, Box: new SceneRect(box.X + s.X, box.Y + s.Y, box.Width, box.Height))).ToList();
        var reach = Grow(places.Aggregate(box, (r, p) => r.Union(p.Box)), clearance);
        _meter.Charge(work.Units.Count + blocked.Count);
        var near = LinesNear(lines, reach);
        var taken = work.Units.SelectMany(u => new[] { u.Box, u.NameBox }).OfType<SceneRect>().Concat(blocked).Where(b => Overlaps(b, reach)).ToList();
        foreach (var (shift, place) in places)
        {
            // (a comparison takes about 2 ns, and a unit stands for 30 ns)
            _meter.Charge(((near.Count + taken.Count) / 16) + 1);
            var around = Grow(place, clearance);
            if (!taken.Exists(b => Overlaps(b, place)) && !near.Exists(l => IsNear(l.A, l.B, around) && DistanceToBox(l.A, l.B, place) < clearance - 1e-9))
            {
                return shift;
            }
        }

        return null;
    }

    /// <summary>
    ///     Collects the pieces of polylines that are near a rectangle, in the one list of the layout.
    /// </summary>
    /// <param name="lines">The polylines.</param>
    /// <param name="reach">The rectangle.</param>
    /// <param name="more">Whether the pieces of the last call stay, before the new ones.</param>
    /// <returns>The pieces, until the next call.</returns>
    private List<(SvekPoint A, SvekPoint B)> LinesNear(List<List<SvekPoint>> lines, SceneRect reach, bool more = false)
    {
        if (!more)
        {
            _nearLines.Clear();
        }

        _meter.Charge(lines.Count);
        foreach (var line in lines)
        {
            if (!_lineBounds.TryGetValue(line, out var bounds))
            {
                _meter.Charge(line.Count);
                bounds = line.Select(p => new SceneRect(p.X, p.Y, 0, 0)).Aggregate((a, b) => a.Union(b));
                _lineBounds.Add(line, bounds);
            }

            if (!Overlaps(bounds, reach))
            {
                continue;
            }

            _meter.Charge(line.Count / 8);
            for (var k = 1; k < line.Count; k++)
            {
                if (IsNear(line[k - 1], line[k], reach))
                {
                    _nearLines.Add((line[k - 1], line[k]));
                }
            }
        }

        return _nearLines;
    }

    /// <summary>
    ///     Gets the distance from a rectangle to a polyline (zero when they touch or cross).
    /// </summary>
    /// <param name="curve">The points of the polyline.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>The distance.</returns>
    private static double DistanceToCurve(List<SvekPoint> curve, SceneRect box)
    {
        var best = curve.Count > 1 ? DistanceToBox(curve[0], curve[1], box) : double.PositiveInfinity;
        for (var k = 2; k < curve.Count && best > 0; k++)
        {
            if (IsNear(curve[k - 1], curve[k], Grow(box, best)))
            {
                best = Math.Min(best, DistanceToBox(curve[k - 1], curve[k], box));
            }
        }

        return best;
    }

    /// <summary>
    ///     Gets the distance from a rectangle to a segment (zero when they touch or cross).
    /// </summary>
    /// <param name="a">The start of the segment.</param>
    /// <param name="b">The end of the segment.</param>
    /// <param name="box">The rectangle.</param>
    /// <returns>The distance.</returns>
    private static double DistanceToBox(SvekPoint a, SvekPoint b, SceneRect box)
    {
        if (SegmentHitsRect(a, b, box))
        {
            return 0;
        }

        var best = Math.Min(DistanceToRect(a, box), DistanceToRect(b, box));
        ReadOnlySpan<SvekPoint> corners = [new(box.X, box.Y), new(box.Right, box.Y), new(box.X, box.Bottom), new(box.Right, box.Bottom)];
        foreach (var corner in corners)
        {
            best = Math.Min(best, Distance(corner, NearestOnSegment(corner, a, b)));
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
    /// <returns>The center.</returns>
    private SvekPoint BesideMiddle(List<SvekPoint> route, LabelSlot slot)
    {
        SvekPoint mid;
        double dx;
        double dy;
        if (route.Count == 3 && _diagram.LineType == LineType.Curve)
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
            return new SvekPoint(mid.X, mid.Y - (slot.Height / 2) - LabelClearance);
        }

        var aside = (slot.Width / 2) + LabelClearance;
        return new SvekPoint(slot.Note is not null && route.Count == 3 && route[1].X < mid.X ? mid.X - aside : mid.X + aside, mid.Y);
    }

    /// <summary>
    ///     Places the label and the role at one end of a link. The role stands where a label does, or on the other side of
    ///     the line when there is one (PlantUML's <c>RoleLabels</c>), and has a hollow icon for a visibility character.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="edge">The edge, with its placed link.</param>
    /// <param name="qualifiers">The placed qualifiers.</param>
    /// <param name="drawn">The lines of all drawn links.</param>
    /// <param name="own">The lines of this link (<see cref="DrawnLines"/>).</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <returns>The label and the role, or null for none.</returns>
    private (WLabel? Label, WLabel? Role) EndLabels(ScopeWork work, EdgeWork edge, List<WLabel> qualifiers, List<List<SvekPoint>> drawn, List<List<SvekPoint>> own, bool atEnd)
    {
        var (link, route) = (edge.Link, edge.Placed!.Route);
        var (label, role, row) = atEnd ? (link.HeadLabel, link.HeadRole, edge.HeadRow) : (link.TailLabel, link.TailRole, edge.TailRow);
        if (route.Count < 2 || (label is null && role is null))
        {
            return (null, null);
        }

        // (the label may touch the arrow head of its own link)
        _meter.Charge(2L * drawn.Count);
        List<List<SvekPoint>> lines = edge.Placed.Drawn ? [.. drawn.Except(own), own[0]] : [];
        var others = PlacedLabels(work);

        // (in front of a row the line soon turns up or down: the label goes to the side where it does not)
        var other = row is not null && TurnOf(route, atEnd) == (row.Right == false ? 1 : -1);
        WLabel? Place(TextBlock text, LabelIcon? icon, double width, double height, bool otherSide)
        {
            var placed = EndLabel(work, text, width, height, route, qualifiers, atEnd, otherSide, lines, others);
            placed.Icon = icon;
            others.Add(placed.Box);
            return placed;
        }

        WLabel? PlaceRole(string text)
        {
            var (block, icon, width, height) = MeasureMarked(text, link.Location, TextMode.Full);
            return Place(block, icon, width, height, other ^ label is not null);
        }

        var block = label is null ? null : Measure(label, SkinElement.SvekArrow, link.Location, TextMode.Full);
        return (block is null ? null : Place(block, null, block.Width, block.Height, other), role is null ? null : PlaceRole(role));
    }

    /// <summary>
    ///     Places a label near one end of a route: beside the line, just off the end, and moved along the line until it
    ///     no longer overlaps an entity or a qualifier of the scope (PlantUML moves end labels away from the nodes). Where
    ///     a line or another label covers it, it goes to the first clear place along the curve, on either side, and when
    ///     there is none, to the first one straight on from the end.
    /// </summary>
    /// <param name="work">The scope's work.</param>
    /// <param name="block">The label text.</param>
    /// <param name="width">The width of the label.</param>
    /// <param name="height">The height of the label.</param>
    /// <param name="route">The route.</param>
    /// <param name="qualifiers">The placed qualifiers.</param>
    /// <param name="atEnd">True for the second end, false for the first.</param>
    /// <param name="otherSide">Whether the label goes to the other side of the line.</param>
    /// <param name="lines">The lines to keep clear of, the curve of the link last; none for a link that is not drawn.</param>
    /// <param name="others">The boxes of the labels that have their place.</param>
    /// <returns>The label.</returns>
    private WLabel EndLabel(ScopeWork work, TextBlock block, double width, double height, List<SvekPoint> route, List<WLabel> qualifiers, bool atEnd, bool otherSide, List<List<SvekPoint>> lines, List<SceneRect> others)
    {
        var (w, h) = (width + (2 * LabelMargin), height + (2 * LabelMargin));

        // The direction into the line from the end, and the side of the label
        var end = atEnd ? route[^1] : route[0];
        var angle = SvekGeometry.ArrivalAngle(route, atEnd) + Math.PI;
        var along = new SvekPoint(Math.Cos(angle), Math.Sin(angle));
        var first = (((Math.Abs(along.X) * w) + (Math.Abs(along.Y) * h)) / 2) + LabelMargin;
        SceneRect Beside(SvekPoint point, SvekPoint direction, int side = 1)
        {
            var across = otherSide ? new SvekPoint(-direction.Y, direction.X) : new SvekPoint(direction.Y, -direction.X);
            var aside = side * ((((Math.Abs(across.X) * w) + (Math.Abs(across.Y) * h)) / 2) + LabelOffset);
            return new SceneRect(point.X + (across.X * aside) - (w / 2), point.Y + (across.Y * aside) - (h / 2), w, h);
        }

        SceneRect BoxAt(double distance, int side = 1) => Beside(new SvekPoint(end.X + (along.X * distance), end.Y + (along.Y * distance)), along, side);
        var distance = first;
        var box = BoxAt(distance);
        for (var step = 0; step < 32 && (work.Units.Any(u => Overlaps(u.MainBox, box) || (u.NameBox is { } name && Overlaps(name, box))) || qualifiers.Exists(q => Overlaps(q.Box, box))); step++)
        {
            _meter.Charge(work.Units.Count + qualifiers.Count + 1);
            distance += 2;
            box = BoxAt(distance);
        }

        if (IsCovered(work, lines, others, box))
        {
            var curve = lines is [.., var last] ? last : route;
            curve = atEnd ? [.. curve.AsEnumerable().Reverse()] : curve;
            var steps = Enumerable.Range(0, LabelClearSteps + 1).Select(step => first + step).ToList();
            _meter.Charge(steps.Count * curve.Count / 4);
            var points = steps.Select(step => PointAlong(curve, step)).ToList();
            var places = new[] { 1, -1 }.SelectMany(side => points.Select(p => Beside(p.Point, p.Direction, side)))
                .Concat(new[] { 1, -1 }.SelectMany(side => steps.Select(step => BoxAt(step, side))));
            var shift = FirstClear(work, lines, others, box, places.Select(p => new SvekPoint(p.X - box.X, p.Y - box.Y)), LabelMargin) ?? default;
            box = box with { X = box.X + shift.X, Y = box.Y + shift.Y };
        }

        return new WLabel(block, box);
    }

    /// <summary>
    ///     Gets the point of a line at a distance from its start, measured along it. Behind its end it goes straight on.
    /// </summary>
    /// <param name="line">The points of the line; at least two.</param>
    /// <param name="distance">The distance.</param>
    /// <returns>The point, and the direction of the line there (of length 1, or 0 when the line has no length there).</returns>
    private static (SvekPoint Point, SvekPoint Direction) PointAlong(List<SvekPoint> line, double distance)
    {
        var k = 1;
        for (; k < line.Count - 1 && distance > Distance(line[k - 1], line[k]); k++)
        {
            distance -= Distance(line[k - 1], line[k]);
        }

        var (a, length) = (line[k - 1], Distance(line[k - 1], line[k]));
        var (dx, dy) = length > 0 ? (line[k].X - a.X, line[k].Y - a.Y) : (0, 0);
        length = Math.Max(length, 1e-9);
        return (new SvekPoint(a.X + (dx * distance / length), a.Y + (dy * distance / length)), new SvekPoint(dx / length, dy / length));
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
        ReadOnlySpan<(double P, double Q)> sides = [(-dx, a.X - box.X), (dx, box.Right - a.X), (-dy, a.Y - box.Y), (dy, box.Bottom - a.Y)];
        foreach (var (p, q) in sides)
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

        /// <summary>Gets or sets a value indicating whether the edge runs from the second end to the first.</summary>
        public bool Reversed { get; set; } = reversed;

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

        /// <summary>Gets or sets where the link meets a row of its first end, or null.</summary>
        public RowEnd? TailRow { get; set; }

        /// <summary>Gets or sets where the link meets a row of its second end, or null.</summary>
        public RowEnd? HeadRow { get; set; }

        /// <summary>Gets or sets the number of links before this one between the same rows.</summary>
        public int Twin { get; set; }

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

        /// <summary>Gets or sets the route with corners, from the first end of the link to the second, or null.</summary>
        public List<SvekPoint>? Corners { get; set; }

        /// <summary>Gets or sets where the corners of a line between two neighbors are, as a part of the space for them.</summary>
        public double Share { get; set; } = 0.5;

        /// <summary>Gets or sets how far from the middle of its first node the link ends.</summary>
        public SvekPoint FromShift { get; set; }

        /// <summary>Gets or sets how far from the middle of its second node the link ends.</summary>
        public SvekPoint ToShift { get; set; }

        /// <summary>Gets or sets the label center dagre gave, or null.</summary>
        public SvekPoint? LabelCenter { get; set; }

        /// <summary>Gets or sets the placed link.</summary>
        public WLink? Placed { get; set; }
    }
}

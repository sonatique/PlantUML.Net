// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Svek;

/// <summary>
///     The notes of <see cref="SvekLayout"/> that are not beside their entity: PlantUML makes each a node of its own with
///     a link, which it draws as a pointer or as a dashed line; and the pointers of the notes on a row of an entity.
/// </summary>
internal sealed partial class SvekLayout
{
    /// <summary>
    ///     Replaces the notes on a cluster, the notes on a note with the notes they are on, and the notes in another
    ///     cluster than their entity by floating notes with a link to their target, as PlantUML's
    ///     <c>CommandFactoryNoteOnEntity</c> makes them for every note. The other notes stay attached.
    /// </summary>
    /// <remarks>
    ///     A note beside its entity stays there when it is on a row, also when another note is on it.
    /// </remarks>
    /// <param name="diagram">The diagram.</param>
    /// <returns>The diagram with the links, or the diagram itself when every note is beside its entity.</returns>
    private static SvekDiagram TieNotes(SvekDiagram diagram)
    {
        var targets = diagram.Notes.Select(n => n.Target).OfType<SvekNote>().ToHashSet<SvekNode>(ReferenceEqualityComparer.Instance);
        var tied = new Dictionary<SvekNode, SvekNote>(ReferenceEqualityComparer.Instance);
        foreach (var note in diagram.Notes)
        {
            var beside = note.Target is SvekEntity entity && (note.IsOnMember || !(targets.Contains(note) || note.KeepsLinks))
                && (note.Parent is null || Ancestors(entity).Contains(note.Parent, ReferenceEqualityComparer.Instance));
            if (note.Target is not null && !beside)
            {
                tied[note] = new SvekNote(note.Id, note.Text)
                {
                    Colors = note.Colors,
                    Parent = note.Parent,
                    Row = note.Row,
                    IsOnMember = note.IsOnMember,
                    Position = note.Position,
                    Location = note.Location,
                    IsHidden = note.IsHidden,
                    KeepsLinks = note.KeepsLinks,
                };
            }
        }

        if (tied.Count == 0)
        {
            return diagram;
        }

        var links = diagram.Links.ToList();
        foreach (var note in diagram.Notes.Where(tied.ContainsKey))
        {
            // (a note on a member always has its pointer)
            var (from, to, length) = NoteEnds(diagram.RankDir, note.Position, tied[note], tied.GetValueOrDefault(note.Target!) ?? note.Target!);
            links.Add(new SvekLink(IdOfTie(note), from, to)
            {
                Style = note.IsOnMember ? LinkStyle.Hidden : LinkStyle.Dashed,
                Length = length,
                Location = note.Location,
                IsHidden = from.IsHidden || to.IsHidden,
            });
        }

        return new SvekDiagram
        {
            Entities = diagram.Entities,
            Clusters = diagram.Clusters,
            Notes = diagram.Notes.Select(n => tied.GetValueOrDefault(n) ?? n).ToList(),
            Links = links,
            Constraints = diagram.Constraints,
            RankDir = diagram.RankDir,
            NodeSep = diagram.NodeSep,
            RankSep = diagram.RankSep,
            LineType = diagram.LineType,
            SquaresUnlinked = diagram.SquaresUnlinked,
            Theme = diagram.Theme,
            Location = diagram.Location,
        };
    }

    /// <summary>
    ///     Gets the ends and the length of the link between a note and what it is on: a note beside its target across the
    ///     ranks (left or right, top or bottom in a left to right diagram) shares its rank, the others are one rank before
    ///     (left, top) or after (right, bottom) it.
    /// </summary>
    /// <param name="rankDir">The rank direction.</param>
    /// <param name="position">The side of the target.</param>
    /// <param name="note">The note.</param>
    /// <param name="target">The target.</param>
    /// <returns>The first end, the second end, and the length.</returns>
    private static (SvekNode From, SvekNode To, int Length) NoteEnds(SvekRankDir rankDir, NotePosition position, SvekNote note, SvekNode target)
    {
        var across = rankDir == SvekRankDir.LeftToRight
            ? position is NotePosition.Top or NotePosition.Bottom
            : position is NotePosition.Left or NotePosition.Right;
        var length = across ? 1 : 2;
        return position is NotePosition.Left or NotePosition.Top ? (note, target, length) : (target, note, length);
    }

    /// <summary>
    ///     Gets the id of the link between a note and what it is on, which no link of a diagram has.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <returns>The id.</returns>
    private static string IdOfTie(SvekNote note) => "~" + note.Id;

    /// <summary>
    ///     Finds the floating notes that have exactly one link, to an entity, to a note on a member, or to a composite
    ///     state that no link crosses: PlantUML draws them with a pointer to that node instead of the link. It loses the
    ///     texts of the link then, so a link with a text stays a link here.
    /// </summary>
    private void FindPointerNotes()
    {
        var links = new Dictionary<SvekNode, (SvekLink First, int Count)>(ReferenceEqualityComparer.Instance);
        foreach (var link in _diagram.Links)
        {
            foreach (var note in new[] { link.From, link.To }.OfType<SvekNote>())
            {
                links[note] = links.TryGetValue(note, out var seen) ? (seen.First, seen.Count + 1) : (link, 1);
            }
        }

        // (every note has a link in PlantUML, also one that was written outside and stands beside its entity here)
        var crossed = _diagram.Links.SelectMany(l => Ancestors(l.From).Except(Ancestors(l.To)).Concat(Ancestors(l.To).Except(Ancestors(l.From))))
            .Concat(_diagram.Notes.Where(n => n.Target is not null).SelectMany(n => Ancestors(n.Target!).TakeWhile(c => !ReferenceEquals(c, n.Parent))))
            .ToHashSet();
        foreach (var (note, (link, count)) in links)
        {
            var other = ReferenceEquals(link.From, note) ? link.To : link.From;

            // (a note on a member keeps its pointer when another note is on it; its own link is the first)
            var isAlone = count == 1 && !((SvekNote)note).KeepsLinks;
            if ((isAlone || ((SvekNote)note).IsOnMember) && !HasTexts(link)
                && (other is SvekEntity or SvekNote { IsOnMember: true } || (other is SvekCluster { TakesPointers: true } cluster && !crossed.Contains(cluster))))
            {
                _pointerNotes[link] = (SvekNote)note;
            }
        }
    }

    /// <summary>
    ///     Decides whether a link has a label, a label, a role or a qualifier at one of its ends, or an end at a row: what
    ///     the pointer of a note cannot show.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>True when it has.</returns>
    private static bool HasTexts(SvekLink link) =>
        (link.Label ?? link.TailLabel ?? link.HeadLabel ?? link.TailRole ?? link.HeadRole ?? link.TailQualifier ?? link.HeadQualifier) is not null || (link.FromRow ?? link.ToRow) is not null;

    /// <summary>
    ///     Draws the notes of <see cref="_pointerNotes"/> as pointers to the other end of their link and hides the link: a
    ///     note on a row always, another one when its link is a short direct route, or when nothing is on the straight way.
    ///     Draws the links of the other notes straight where the layout has no route to the end itself: to a node in an
    ///     autonomous cluster, and from a note to the frame around it when no text stands beside the line.
    /// </summary>
    /// <param name="work">The scope's work, with the links routed in it.</param>
    /// <param name="frame">The placement of the scope.</param>
    private void PointNotes(ScopeWork work, Frame frame)
    {
        var edges = work.Edges.Where(e => !e.Synthetic && (e.Link.From is SvekNote || e.Link.To is SvekNote)).ToList();
        if (edges.Count == 0)
        {
            return;
        }

        // (an end can lie in an autonomous cluster of the scope)
        _meter.Charge(frame.Notes.Count + frame.Entities.Count + frame.Clusters.Count);
        var notes = frame.Notes.ToDictionary<WNote, SvekNode>(n => n.Note, ReferenceEqualityComparer.Instance);
        var boxes = notes.ToDictionary<KeyValuePair<SvekNode, WNote>, SvekNode, SceneRect>(n => n.Key, n => n.Value.Box, ReferenceEqualityComparer.Instance);
        frame.Entities.ForEach(e => boxes[e.Entity] = e.Box);
        frame.Clusters.ForEach(c => boxes[c.Cluster] = c.Box);
        foreach (var edge in edges)
        {
            _meter.Charge(work.Units.Count);
            var (link, placed) = (edge.Link, edge.Placed!);
            var points = _pointerNotes.TryGetValue(link, out var pointing);
            var noteAtStart = points ? ReferenceEquals(link.From, pointing) : link.From is SvekNote;
            var (note, other) = noteAtStart ? (notes[link.From], link.To) : (notes[link.To], link.From);
            if (other is SvekCluster around && IsInside(note.Note, around) && !HasTexts(link))
            {
                placed.Route = noteAtStart ? ToBorder(note.Box, boxes[other]) : [.. ToBorder(note.Box, boxes[other]).AsEnumerable().Reverse()];
                continue;
            }

            // (beside a stack of notes, the line goes to the one it is on)
            var isWhole = ReferenceEquals(edge.RepFrom, link.From) && ReferenceEquals(edge.RepTo, link.To) && !(edge.Straight && other is SvekNote { Row: not null });
            var straight = AttachedNote(note.Note, note.Text, note.Box, boxes[other]);
            if (!points)
            {
                placed.Route = isWhole ? placed.Route : noteAtStart ? [straight.Base, straight.Tip] : [straight.Tip, straight.Base];
                continue;
            }

            if (edge.Straight && note.Note.Row is null && HasNotesBetween(work.UnitsByNode[edge.RepFrom], work.UnitsByNode[edge.RepTo]))
            {
                PointPastNotes(note, isWhole ? OutlineOf(work, other)!.Value : (ClipShape.Rectangle, boxes[other]));
                placed.Drawn = false;
            }
            else if (note.Note.Row is null && isWhole && placed.Route is { Count: 2 or 3 } route)
            {
                note.Base = noteAtStart ? route[0] : route[^1];
                note.Tip = noteAtStart ? route[^1] : route[0];
                note.Side = NearestSide(note.Box, note.Base);
                placed.Drawn = false;
            }
            else if (note.Note.Row is not null || !isWhole || Crossed(work, edge, straight.Base, straight.Tip).Count == 0)
            {
                (note.Side, note.Base, note.Tip) = (straight.Side, straight.Base, straight.Tip);
                placed.Drawn = false;
            }
        }
    }

    /// <summary>
    ///     Gets the line from a note to the nearest side of the frame around it, but not to the top, where the title is.
    /// </summary>
    /// <param name="note">The box of the note.</param>
    /// <param name="frame">The box of the frame.</param>
    /// <returns>The two points, from the note.</returns>
    private static List<SvekPoint> ToBorder(SceneRect note, SceneRect frame)
    {
        var (cx, cy) = (note.X + (note.Width / 2), note.Y + (note.Height / 2));
        return new List<SvekPoint>[]
        {
            [new(note.X, cy), new(frame.X, cy)],
            [new(note.Right, cy), new(frame.Right, cy)],
            [new(cx, note.Bottom), new(cx, frame.Bottom)],
        }.MinBy(line => Math.Abs(line[0].X - line[1].X) + Math.Abs(line[0].Y - line[1].Y))!;
    }

    /// <summary>
    ///     Decides whether other notes stand between a note and what it is on in their row.
    /// </summary>
    /// <param name="note">The unit of the note.</param>
    /// <param name="target">The unit it is on.</param>
    /// <returns>True when they do.</returns>
    private static bool HasNotesBetween(Unit note, Unit target) =>
        note.Row is not null && ReferenceEquals(note.Row, target.Row) && Math.Abs(note.RowIndex - target.RowIndex) > 1;

    /// <summary>
    ///     Gives a note a pointer that passes above the notes between it and its target (left of them in a left to right
    ///     diagram), as the routes of Graphviz do: to the near corner of the target, from the top of the note when that is
    ///     lower, else from the side that faces the target. A higher note between them is drawn later and covers the pointer.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="target">The outline of the target.</param>
    private void PointPastNotes(WNote note, (ClipShape Shape, SceneRect Box) target)
    {
        var (box, to) = (note.Box, target.Box);
        if (_diagram.RankDir == SvekRankDir.LeftToRight)
        {
            var below = box.Y > to.Y;
            note.Tip = SvekGeometry.Clip(target.Shape, to, new SvekPoint(to.X, below ? to.Bottom : to.Y));
            (note.Side, note.Base) = note.Tip.X < box.X
                ? (NotePosition.Left, new SvekPoint(box.X, box.Y + (box.Height / 2)))
                : below ? (NotePosition.Top, new SvekPoint(note.Tip.X, box.Y)) : (NotePosition.Bottom, new SvekPoint(note.Tip.X, box.Bottom));
        }
        else
        {
            var after = box.X > to.X;
            note.Tip = SvekGeometry.Clip(target.Shape, to, new SvekPoint(after ? to.Right : to.X, to.Y));
            (note.Side, note.Base) = note.Tip.Y < box.Y
                ? (NotePosition.Top, new SvekPoint(box.X + (box.Width / 2), box.Y))
                : after ? (NotePosition.Left, new SvekPoint(box.X, note.Tip.Y)) : (NotePosition.Right, new SvekPoint(box.Right, note.Tip.Y));
        }
    }

    /// <summary>
    ///     Gives a note a pointer from its left or right side to the end of a row of an entity (<c>EntityImageTips</c>).
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="target">The box of the entity.</param>
    /// <param name="row">The row, relative to the entity.</param>
    private static void PointAtRow(WNote note, SceneRect target, SceneRect row)
    {
        var toRight = note.Box.X + (note.Box.Width / 2) < target.X + (target.Width / 2);
        note.Side = toRight ? NotePosition.Right : NotePosition.Left;
        note.Base = new SvekPoint(toRight ? note.Box.Right : note.Box.X, note.Box.Y + (note.Box.Height / 2));
        note.Tip = new SvekPoint(target.X + (toRight ? row.X : row.Right), target.Y + row.Y + (row.Height / 2));
    }
}

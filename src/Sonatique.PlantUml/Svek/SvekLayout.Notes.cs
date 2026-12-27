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
    /// <param name="diagram">The diagram.</param>
    /// <returns>The diagram with the links, or the diagram itself when every note is beside its entity.</returns>
    private static SvekDiagram TieNotes(SvekDiagram diagram)
    {
        var targets = diagram.Notes.Select(n => n.Target).OfType<SvekNote>().ToHashSet<SvekNode>(ReferenceEqualityComparer.Instance);
        var tied = new Dictionary<SvekNode, SvekNote>(ReferenceEqualityComparer.Instance);
        foreach (var note in diagram.Notes)
        {
            var beside = note.Target is SvekEntity entity && !targets.Contains(note)
                && (note.Parent is null || Ancestors(entity).Contains(note.Parent, ReferenceEqualityComparer.Instance));
            if (note.Target is not null && !beside)
            {
                tied[note] = new SvekNote(note.Id, note.Text) { Colors = note.Colors, Parent = note.Parent, Row = note.Row, Position = note.Position, Location = note.Location };
            }
        }

        if (tied.Count == 0)
        {
            return diagram;
        }

        var links = diagram.Links.ToList();
        foreach (var note in diagram.Notes.Where(tied.ContainsKey))
        {
            // (a note on a row always has its pointer)
            var (from, to, length) = NoteEnds(diagram.RankDir, note.Position, tied[note], tied.GetValueOrDefault(note.Target!) ?? note.Target!);
            links.Add(new SvekLink("~" + note.Id, from, to) { Style = note.Row is null ? LinkStyle.Dashed : LinkStyle.Hidden, Length = length, Location = note.Location });
        }

        return new SvekDiagram
        {
            Entities = diagram.Entities,
            Clusters = diagram.Clusters,
            Notes = diagram.Notes.Select(n => tied.GetValueOrDefault(n) ?? n).ToList(),
            Links = links,
            RankDir = diagram.RankDir,
            NodeSep = diagram.NodeSep,
            RankSep = diagram.RankSep,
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
    ///     Finds the floating notes that have exactly one link, to an entity or to a composite state that no link crosses:
    ///     PlantUML draws them with a pointer to that node instead of the link. It loses the texts of the link then, so a
    ///     link with a text stays a link here.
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
            if (count == 1 && !HasTexts(link)
                && (other is SvekEntity || (other is SvekCluster { TakesPointers: true } cluster && !crossed.Contains(cluster))))
            {
                _pointerNotes[link] = (SvekNote)note;
            }
        }
    }

    /// <summary>
    ///     Decides whether a link has a label or a label at one of its ends.
    /// </summary>
    /// <param name="link">The link.</param>
    /// <returns>True when it has.</returns>
    private static bool HasTexts(SvekLink link) => (link.Label ?? link.TailLabel ?? link.HeadLabel) is not null;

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

            var isWhole = ReferenceEquals(edge.RepFrom, link.From) && ReferenceEquals(edge.RepTo, link.To);
            var straight = AttachedNote(note.Note, note.Text, note.Box, boxes[other]);
            if (!points)
            {
                placed.Route = isWhole ? placed.Route : noteAtStart ? [straight.Base, straight.Tip] : [straight.Tip, straight.Base];
                continue;
            }

            if (note.Note.Row is null && isWhole && placed.Route is { Count: 2 or 3 } route)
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

// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The columns (the horizontal constraints and their solution), the group frames, the dividers, and the delays.
/// </content>
internal sealed partial class SequenceLayout
{
    /// <summary>
    ///     Solves the horizontal constraints: the x of every participant's life line, before the diagram is moved to its
    ///     margin.
    /// </summary>
    /// <returns>The x of every life line.</returns>
    private double[] SolveColumns()
    {
        var n = _columns.Length;

        // (in the order of PlantUML, which counts when the columns are solved in passes)
        var constraints = new List<Push>();
        if (n > 0)
        {
            constraints.Add(new Push(0, Edge, BesideOf(Edge)));
        }

        AddBoxConstraints(constraints);
        AddReferenceConstraints(constraints);
        for (var i = 1; i < n; i++)
        {
            constraints.Add(new Push(i, i - 1, BesideOf(i - 1) + _titleMargins[i - 1].Right + ColumnGap + _titleMargins[i].Left));
        }

        AddEventConstraints(constraints);
        var pairs = FindBeside();
        if (pairs.Count > 0 || constraints.Exists(c => c.To != c.ToOther || (c.FromOther >= c.To && c.Reference is null)))
        {
            return SolveInPasses(constraints, pairs);
        }

        // Every constraint points from a column (or from the left edge) to a later one: one pass in column order solves
        // them all
        var byTarget = constraints.ToLookup(c => c.To);
        var positions = new double[n + 1];
        for (var j = 0; j < n; j++)
        {
            var x = double.NegativeInfinity;
            foreach (var push in byTarget[j])
            {
                Tick();
                x = Math.Max(x, push.Least(positions));
            }

            positions[j] = x;
        }

        return positions[..n];
    }

    /// <summary>
    ///     Adds the constraints of the events: message lengths, self message loops, border messages, and group frames.
    /// </summary>
    /// <param name="constraints">The constraints.</param>
    private void AddEventConstraints(List<Push> constraints)
    {
        var groups = new List<GroupAnchors>();
        for (var i = 0; i < _info.Length; i++)
        {
            Tick();
            var info = _info[i];
            var group = groups.Count > 0 ? groups[^1] : null;
            switch (_model.Events[i])
            {
                case SequenceLifeEvent { Change.Participant: var p }:
                    group?.Add(p, info.LevelFrom > 0 ? -LiveDelta : 0, p, LiveDelta * info.LevelFrom, true);
                    break;
                case SequenceArrow message:
                    AddMessageConstraint(message, info, constraints);
                    if (group is null)
                    {
                        break;
                    }

                    var reach = ReachOf(message, info);

                    // (as in PlantUML, the last note at a message says what pushes the participants outside: a note on one
                    // side does it there only, and one above or below the message not at all)
                    var row = RowOf(i, 0, 0);
                    var loop = message is SequenceMessage { IsSelf: true } && row.Last is null;
                    group.Min.Add((reach.First, reach.First, row.DrawnLeft, loop || row.Last == NotePosition.Left));
                    group.Max.Add((reach.Last, reach.Last, row.DrawnRight, loop || row.Last == NotePosition.Right));
                    break;
                case SequenceNote { OnMessage: false } note:
                    if (info.IsMerged && !note.IsMerged)
                    {
                        AddMergedConstraints(i, constraints);
                    }

                    AddNoteAnchors(note, info, group);
                    break;
                case SequenceReference reference:
                    group?.Add(reference.First, -(_columns[reference.First].Width / 2) - info.Notes.Left, reference.Last, ReferenceRight(reference, info) + info.Notes.Right, true);
                    break;
                case SequenceGroupStart:
                    groups.Add(new GroupAnchors(info.TextWidth, info.Notes));
                    break;
                case SequenceDivider when group is not null:
                    group.Reach = Math.Max(group.Reach, DividerWidth(info));
                    break;
                case SequenceGroupEnd when group is not null:
                    groups.RemoveAt(groups.Count - 1);
                    CloseGroupAnchors(group, groups.Count > 0 ? groups[^1] : null, constraints);
                    break;
            }
        }
    }

    /// <summary>
    ///     Adds the constraint of a message: how far apart it keeps two columns.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="constraints">The constraints.</param>
    private void AddMessageConstraint(SequenceArrow message, EventInfo info, List<Push> constraints)
    {
        var reach = ReachOf(message, info);
        switch (message)
        {
            // (as in PlantUML, only a message at the left border needs its room)
            case SequenceBorderMessage border:
                if (border.Left)
                {
                    constraints.Add(new Push(border.Participant, Edge, reach.Left));
                }

                break;
            case SequenceMessage { IsSelf: true, HeadOnLeft: true, From: var p }:
                if (p > 0)
                {
                    constraints.Add(new Push(p, p - 1, (LiveDelta * _columns[p - 1].MaxLevel) + LoopWidth(info)));
                }

                break;
            case SequenceMessage { IsSelf: true, From: var p }:
                if (p + 1 < _columns.Length)
                {
                    constraints.Add(new Push(p + 1, p, reach.Right));
                }

                break;
            default:
                // (as in PlantUML, the activations of a sender on the left take no room of their own)
                var toLeft = reach.First == message.Ends.To;
                var levelRight = toLeft ? info.LevelFrom : info.LevelTo;
                constraints.Add(new Push(reach.Last, reach.First, info.TextWidth + MessageMargin + (toLeft ? LiveDelta * info.LevelTo : 0) + (levelRight > 0 ? LiveDelta : 0) - reach.Left - reach.Right));
                break;
        }
    }

    /// <summary>
    ///     Adds the extents of a note to the innermost group.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="group">The innermost group, or null.</param>
    private void AddNoteAnchors(SequenceNote note, EventInfo info, GroupAnchors? group)
    {
        if (group is null)
        {
            return;
        }

        // (as in PlantUML, notes that share a row push nothing outside the group)
        var (left, right) = SpanOf(note, info);
        group.Min.Add((note.First, note.Last, left, !info.IsMerged));
        group.Max.Add((note.First, note.Last, right, !info.IsMerged));
        if (note.IsSeveral)
        {
            // Both the note, in the middle of them, and their heads
            group.Add(note.First, -_columns[note.First].Width / 2, note.Last, _columns[note.Last].Width / 2, !info.IsMerged);
        }
        else if (note.Position != NotePosition.Right && !info.IsMerged)
        {
            group.Overhangs.Add((note.First, -left));
        }
    }

    /// <summary>
    ///     Adds the constraints of a closed group frame and passes its extents to the enclosing group.
    /// </summary>
    /// <remarks>
    ///     As PlantUML's sequence engine does: the participant right after the group's last participant is at least 25
    ///     pixels right of it and clears the frame's header and the drawn reach of the group's self messages and notes
    ///     by 9 pixels; the participant right before the group's first participant is at least 25 pixels left of it
    ///     and clears the reach of the group's loops and notes on the left. The header starts at the first participant,
    ///     less what the group's own notes stand out there. Messages do not push beyond that baseline. A nested group's
    ///     extents reach 25 pixels further on both sides.
    /// </remarks>
    /// <param name="group">The closed group.</param>
    /// <param name="parent">The enclosing group, or null.</param>
    /// <param name="constraints">The constraints.</param>
    private void CloseGroupAnchors(GroupAnchors group, GroupAnchors? parent, List<Push> constraints)
    {
        const double Clear = FrameMargin + FrameOuterRight;
        if (parent is not null && group.Reach > 0)
        {
            parent.Reach = Math.Max(parent.Reach, group.Reach + Clear + group.Notes.Right);
        }

        if (group.Min.Count == 0)
        {
            return;
        }

        var first = Math.Min(group.Min.Min(a => a.P), group.Max.Min(a => a.P));
        var last = Math.Max(group.Min.Max(a => a.P), group.Max.Max(a => a.P));
        var overhang = group.Overhangs.Where(a => a.P == first).Select(a => a.Width).DefaultIfEmpty(0).Max();
        var title = group.HeaderWidth - overhang + FrameOuterRight;
        if (last + 1 < _columns.Length)
        {
            constraints.Add(new Push(last + 1, last, Clear));
            constraints.Add(new Push(last + 1, first, title));
            constraints.AddRange(group.Max.Where(a => a.Stable).Select(a => new Push(last + 1, a.P, a.O + Clear) { FromOther = a.Other }));
            if (group.Reach > 0)
            {
                constraints.Add(new Push(last + 1, Edge, group.Reach + Clear));
            }
        }

        if (first > 0)
        {
            constraints.Add(new Push(first, first - 1, Clear));
            constraints.AddRange(group.Min.Where(a => a.Stable).Select(a => new Push(a.P, first - 1, Clear - a.O) { ToOther = a.Other }));
        }

        // (the notes at the end of a group stand outside its frame)
        parent?.Min.AddRange(group.Min.Select(a => (a.P, a.Other, a.O - Clear - group.Notes.Left, a.Stable)));
        parent?.Max.AddRange(group.Max.Select(a => (a.P, a.Other, a.O + Clear + group.Notes.Right, a.Stable)).Append((first, first, title + group.Notes.Right, true)));
    }

    /// <summary>
    ///     Places a group start: opens its frame.
    /// </summary>
    /// <param name="start">The group start.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="state">The row state.</param>
    private static void OpenGroup(SequenceGroupStart start, EventInfo info, RowState state)
    {
        // (as in PlantUML, a group beside a row starts where that row starts)
        var top = start.WithPrevious ? state.Top : state.Y;
        state.Groups.Add(new OpenFrame(start, info, top + FrameTopMargin, state.Y));
        state.Top = state.Y = top + info.Height;
        (state.Line, state.Notes) = (null, null);
    }

    /// <summary>
    ///     Places an <c>else</c>: a section separator in the innermost frame.
    /// </summary>
    /// <param name="otherwise">The event.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="state">The row state.</param>
    private static void PlaceElse(SequenceGroupElse otherwise, EventInfo info, RowState state)
    {
        if (state.Groups.Count > 0)
        {
            var frame = state.Groups[^1];
            frame.Sections.Add(new PlacedElse(state.Y + 1, info.Label, otherwise.Fill));
            frame.ElseWidth = Math.Max(frame.ElseWidth, info.Label?.Width ?? 0);
        }

        state.Advance(info.Height, 0, otherwise.WithPrevious);
    }

    /// <summary>
    ///     Places a group end: closes the innermost frame around its content, and places the notes at it.
    /// </summary>
    /// <param name="index">The index of the event.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The index of the last note at it.</returns>
    private int CloseGroup(int index, RowState state)
    {
        if (state.Groups.Count == 0)
        {
            return index;
        }

        var frame = state.Groups[^1];
        state.Groups.RemoveAt(state.Groups.Count - 1);
        var top = frame.Top - FrameTopMargin;
        if (frame.Body.Height is { } height)
        {
            state.Y = top + frame.Info.Height + height;
        }

        var hasContent = double.IsFinite(frame.MinX);
        var x = hasContent ? frame.MinX - FrameMargin : 0;
        var right = Math.Max(hasContent ? frame.MaxX + FrameMargin : x, x + frame.Info.TextWidth + FrameMargin);

        // (as in PlantUML, the label of a section widens the frame only, and has less room than the header)
        right = Math.Max(right, x + frame.ElseWidth + 10 - FrameOuterLeft);
        if (_frames.TryGetValue(frame.Start, out var known))
        {
            (x, right) = known;
        }

        var placed = new PlacedGroup(
            frame.Start,
            x,
            frame.Top,
            right - x,
            state.Y - frame.Top,
            frame.Info.Text!,
            frame.Info.Label,
            frame.Info.TabWidth,
            frame.Info.TabHeight,
            frame.Sections);
        state.Items.Add(placed);
        index = PlaceNotesBeside(index, x, right, frame.Top, state);
        state.Extent(x - FrameOuterLeft - frame.Info.Notes.Left, right + FrameOuterRight + frame.Info.Notes.Right);
        state.Y += FrameBottomMargin;
        state.AddToBody(0, state.Y - top, frame.Start.WithPrevious);
        state.Top = top;
        (state.Line, state.Notes) = (null, null);
        if (frame.Start.WithPrevious)
        {
            state.Y = Math.Max(state.Y, frame.Before);
        }

        return index;
    }

    /// <summary>
    ///     Places a divider row; its ends are set when the width of the diagram is known.
    /// </summary>
    /// <param name="info">Its measures.</param>
    /// <param name="state">The row state.</param>
    private static void PlaceDivider(EventInfo info, RowState state)
    {
        // (as in PlantUML, a divider needs its room at the left edge of the first participant, also in a group frame)
        state.Extent(0, DividerWidth(info));
        state.Items.Add(new PlacedDivider(info.Text, 0, 0, state.Y, info.Height, info.TextWidth, info.TextHeight));
        state.Advance(info.Height);
    }

    /// <summary>
    ///     Gets the width that a divider needs.
    /// </summary>
    /// <param name="info">Its measures.</param>
    /// <returns>The width.</returns>
    private static double DividerWidth(EventInfo info) => info.TextWidth + MessageMargin;

    /// <summary>
    ///     Places a delay row: dotted life lines and its text centered over the participants.
    /// </summary>
    /// <param name="delay">The delay.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="state">The row state.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <exception cref="PlantUmlException">Thrown when another delay starts and ends beside it.</exception>
    private static void PlaceDelay(SequenceDelay delay, EventInfo info, RowState state, double[] positions)
    {
        // (in groups side by side; as in PlantUML, of two delays that start at one y only the last one is on the life lines)
        const double Near = 1e-6;
        var (top, bottom) = (state.Y, state.Y + info.Height);
        var at = FirstDelay(state.Delays, top - Near);
        if (at < state.Delays.Count && state.Delays[at].Top < top + Near)
        {
            state.Delays.RemoveAt(at);
        }

        if ((at > 0 && state.Delays[at - 1].Bottom > top + Near) || (at < state.Delays.Count && state.Delays[at].Top < bottom - Near))
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.StatementUnsupported,
                "a delay cannot start beside another one that has not ended",
                delay.Location,
                "give both groups the same rows before their delays");
        }

        state.Delays.Insert(at, (top, bottom));
        if (positions.Length > 0)
        {
            // (as in PlantUML, a group goes around the middle of a delay without a text too)
            var (middle, half) = ((positions[0] + positions[^1]) / 2, (info.Text?.Width ?? 0) / 2);
            state.Extent(middle - half, middle + half);
            if (info.Text is { } text)
            {
                state.Items.Add(new PlacedDelay(text, middle - half, state.Y + 14));
            }
        }

        state.Advance(info.Height);
    }

    /// <summary>
    ///     Sets the ends of the dividers and the page breaks: from the left of the diagram to its right.
    /// </summary>
    /// <param name="state">The row state.</param>
    private void FinishDividers(RowState state)
    {
        for (var i = 0; i < state.Items.Count; i++)
        {
            state.Items[i] = state.Items[i] switch
            {
                PlacedDivider divider => divider with { X1 = state.MinX, X2 = state.MaxX - _edgeMoved },
                PlacedPageBreak page => page with { X1 = state.MinX, X2 = state.MaxX - _edgeMoved },
                var other => other,
            };
        }
    }

    /// <summary>
    ///     The horizontal extents of the content of a group, as anchors on life lines: a participant index and an
    ///     offset from its life line (or from the middle between it and another one).
    /// </summary>
    /// <param name="headerWidth">The width of the group's header.</param>
    /// <param name="notes">The widths of the notes at its end.</param>
    private sealed class GroupAnchors(double headerWidth, (double Left, double Right) notes)
    {
        /// <summary>Gets the widths of the notes at its end.</summary>
        public (double Left, double Right) Notes { get; } = notes;

        /// <summary>Gets the left extents (stable ones are self messages, notes, and nested headers).</summary>
        public List<(int P, int Other, double O, bool Stable)> Min { get; } = [];

        /// <summary>Gets the right extents (stable ones are self messages, notes, and nested headers).</summary>
        public List<(int P, int Other, double O, bool Stable)> Max { get; } = [];

        /// <summary>Gets how far the group's own notes stand out to the left of their participant: its title starts there.</summary>
        public List<(int P, double Width)> Overhangs { get; } = [];

        /// <summary>Gets or sets how far right of the left edge the dividers reach (0 without one).</summary>
        public double Reach { get; set; }

        /// <summary>Gets or sets the width of the header.</summary>
        public double HeaderWidth { get; set; } = headerWidth;

        /// <summary>
        ///     Adds the extents of one row.
        /// </summary>
        /// <param name="minP">The participant of the left extent.</param>
        /// <param name="minO">The offset of the left extent.</param>
        /// <param name="maxP">The participant of the right extent.</param>
        /// <param name="maxO">The offset of the right extent.</param>
        /// <param name="stable">Whether the extents push the participants outside the group.</param>
        public void Add(int minP, double minO, int maxP, double maxO, bool stable)
        {
            Min.Add((minP, minP, minO, stable));
            Max.Add((maxP, maxP, maxO, stable));
        }
    }

    /// <summary>
    ///     A group frame being placed.
    /// </summary>
    /// <param name="start">The group start.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="top">The top of the frame.</param>
    /// <param name="before">The end of the rows before the group.</param>
    private sealed class OpenFrame(SequenceGroupStart start, EventInfo info, double top, double before)
    {
        /// <summary>Gets the group start.</summary>
        public SequenceGroupStart Start { get; } = start;

        /// <summary>Gets the measures of the header.</summary>
        public EventInfo Info { get; } = info;

        /// <summary>Gets the top of the frame.</summary>
        public double Top { get; } = top;

        /// <summary>Gets the end of the rows before the group.</summary>
        public double Before { get; } = before;

        /// <summary>Gets the height of the rows in the frame.</summary>
        public BodyHeight Body { get; } = new();

        /// <summary>Gets the section separators.</summary>
        public List<PlacedElse> Sections { get; } = [];

        /// <summary>Gets or sets the width the widest section condition needs.</summary>
        public double ElseWidth { get; set; }

        /// <summary>Gets or sets the left of the content.</summary>
        public double MinX { get; set; } = double.PositiveInfinity;

        /// <summary>Gets or sets the right of the content.</summary>
        public double MaxX { get; set; } = double.NegativeInfinity;
    }

    /// <summary>
    ///     The height of the rows in a group frame. PlantUML adds it up beside the places of the rows, and the frame ends
    ///     there also when a row beside another one goes further down.
    /// </summary>
    private sealed class BodyHeight
    {
        /// <summary>The height of the rows before the current ones.</summary>
        private double _done;

        /// <summary>The height of the current rows one below the other.</summary>
        private double _sum;

        /// <summary>The height of the current rows side by side, above and below their line.</summary>
        private (double Above, double Below) _beside;

        /// <summary>Whether the current rows stand side by side, and whether any rows do.</summary>
        private (bool Now, bool Ever) _isBeside;

        /// <summary>
        ///     Gets the height, or null when no rows stand side by side: then it is that of the rows as they were placed.
        /// </summary>
        public double? Height => _isBeside.Ever ? _done + Current : null;

        /// <summary>Gets the height of the current rows.</summary>
        private double Current => _isBeside.Now ? _beside.Above + _beside.Below : _sum;

        /// <summary>
        ///     Adds a row.
        /// </summary>
        /// <param name="line">How far below its top its line is.</param>
        /// <param name="height">Its height.</param>
        /// <param name="beside">Whether it stands beside the row before it.</param>
        /// <param name="change">Whether it is a life change, which belongs to the row before it.</param>
        public void Add(double line, double height, bool beside, bool change)
        {
            if (!beside && !change)
            {
                (_done, _sum, _beside, _isBeside.Now) = (_done + Current, 0, default, false);
            }

            _sum += height;
            _beside = (Math.Max(_beside.Above, line), Math.Max(_beside.Below, height - line));
            _isBeside = (_isBeside.Now || beside, _isBeside.Ever || beside);
        }
    }
}

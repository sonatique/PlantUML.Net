// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The rows: messages, self messages, notes, and life changes, and the assembly of the geometry.
/// </content>
internal sealed partial class SequenceLayout
{
    /// <summary>
    ///     Places the heads, the rows of the events, the life lines, the tails, and the boxes.
    /// </summary>
    /// <param name="positions">The x of every life line.</param>
    /// <returns>The geometry.</returns>
    private SequenceGeometry PlaceRows(double[] positions)
    {
        var n = _columns.Length;
        var titles = _model.Boxes.Select(b => b.Title is null ? null : Text(b.Title, Theme[SkinElement.Box] with { Fill = b.Fill ?? Theme[SkinElement.Box].Fill }, b.Location)).ToArray();
        var titleHeight = titles.Length == 0 ? 0 : titles.Max(t => t?.Height ?? 0);
        var headTop = _model.Boxes.Count == 0 ? Margin : Margin + 1 + titleHeight + 4;
        var headHeight = n == 0 ? 0 : _columns.Max(c => c.Height);
        var headBottom = headTop + headHeight;

        var state = new RowState(n) { Y = headBottom + FirstRowGap };
        var (before, after) = BoxEdges();
        for (var p = 0; p < n; p++)
        {
            var half = _columns[p].Width / 2;
            state.Extent(positions[p] - half - before[p], positions[p] + Math.Max(half + after[p], LiveDelta * _columns[p].MaxLevel));
        }

        PlaceEvents(positions, state);

        var lifelineEnd = state.Y + LastRowGap;
        CloseActivations(state, positions, lifelineEnd);
        FinishDividers(state);

        var footbox = Theme.Footbox;
        var participants = new List<PlacedParticipant>(n);
        for (var p = 0; p < n; p++)
        {
            var column = _columns[p];
            participants.Add(new PlacedParticipant(
                _model.Participants[p],
                positions[p] - (column.Width / 2),
                positions[p],
                column.Width,
                column.Height,
                column.Text,
                column.Style,
                headBottom,
                footbox ? lifelineEnd : double.NaN));
        }

        var bottom = footbox ? lifelineEnd + headHeight : lifelineEnd;
        var boxes = PlaceBoxes(participants, titles, bottom);
        if (boxes.Count > 0)
        {
            bottom += 10;
            foreach (var box in boxes)
            {
                state.Extent(box.X, box.X + box.Width);
            }
        }

        FinishBorders(state);
        var lifelines = BuildLifelines(participants, state, headBottom, lifelineEnd);
        var minX = double.IsFinite(state.MinX) ? state.MinX : Margin;
        var maxX = double.IsFinite(state.MaxX) ? state.MaxX : minX;
        return new SequenceGeometry(
            participants,
            lifelines,
            state.Activations,
            state.Items,
            boxes,
            Margin - minX,
            maxX - minX + (2 * Margin),
            bottom + Margin);
    }

    /// <summary>
    ///     Places every event, row after row.
    /// </summary>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    private void PlaceEvents(double[] positions, RowState state)
    {
        var events = _model.Events;
        var i = 0;
        while (i < events.Count)
        {
            Tick();
            var info = _info[i];
            foreach (var (p, left, right) in info.LifeChanges)
            {
                state.Extent(positions[p] - left, positions[p] + right);
            }

            switch (events[i])
            {
                case SequenceArrow message:
                    i = PlaceMessage(message, i, positions, state);
                    break;
                case SequenceLifeEvent life:
                    ApplyChange(life.Change, state.Y, positions, state);
                    break;
                case SequenceNote note:
                    var height = PlaceNote(note, info, state.Y, positions, state);
                    state.Y += height;
                    break;
                case SequenceGroupStart start:
                    OpenGroup(start, info, state);
                    break;
                case SequenceGroupElse:
                    PlaceElse(info, state);
                    break;
                case SequenceGroupEnd:
                    CloseGroup(state);
                    break;
                case SequenceDivider:
                    PlaceDivider(info, state);
                    break;
                case SequenceDelay:
                    PlaceDelay(info, state, positions);
                    break;
                default:
                    state.Y += info.Height;
                    break;
            }

            i++;
        }
    }

    /// <summary>
    ///     Places a message with its life changes and the notes on its row.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="index">Its event index.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The index of the last event placed on the row.</returns>
    private int PlaceMessage(SequenceArrow message, int index, double[] positions, RowState state)
    {
        var info = _info[index];
        var reach = ReachOf(message, info);
        var (left, right) = (positions[reach.First], positions[reach.Last]);
        var top = state.Y;
        state.Extent(left - reach.Left, right + reach.Right, left - reach.DrawnLeft, right + reach.DrawnRight);
        var changeY = message is SequenceMessage { IsSelf: true } self
            ? PlaceSelf(self, info, reach, positions, state)
            : PlaceArrow(message, info, reach, positions, state);
        var height = info.Height;
        while (index + 1 < _model.Events.Count && _model.Events[index + 1] is SequenceNote { OnMessage: true } note)
        {
            index++;
            var noteInfo = _info[index];
            var (x, slack) = note.Position == NotePosition.Left
                ? (left - reach.NoteLeft - noteInfo.TextWidth, reach.Left - reach.DrawnLeft)
                : (right + reach.NoteRight, reach.Right - reach.DrawnRight);
            height = Math.Max(height, PlaceNoteBox(note, noteInfo, top, x, noteInfo.TextWidth, state, slack));
        }

        state.Y += height;
        PlaceChanges(message, changeY, positions, state);
        return index;
    }

    /// <summary>
    ///     Applies the life changes at a message.
    /// </summary>
    /// <remarks>
    ///     As in PlantUML: where a participant is both activated and deactivated at one message, only the first of the two
    ///     happens at the arrow, and the other one below the row (5 pixels lower for the end of an activation, which so
    ///     is never empty).
    /// </remarks>
    /// <param name="message">The message.</param>
    /// <param name="y">The y of the changes at its arrow.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state, already at the next row.</param>
    private void PlaceChanges(SequenceArrow message, double y, double[] positions, RowState state)
    {
        var first = new Dictionary<int, LifeAction>();
        foreach (var change in message.Changes)
        {
            Tick();
            if (change.Action != LifeAction.Destroy)
            {
                first.TryAdd(change.Participant, change.Action);
            }

            var changeY = (first.GetValueOrDefault(change.Participant, change.Action), change.Action) switch
            {
                (LifeAction.Activate, LifeAction.Deactivate) => state.Y + 5,
                (LifeAction.Deactivate, LifeAction.Activate) => state.Y,
                _ => y,
            };

            // (PlantUML ends a life line at a border message without a cross)
            ApplyChange(change, changeY, positions, state, message is SequenceMessage);
        }
    }

    /// <summary>
    ///     Places the arrow of a message between two participants, or between a participant and the border.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="reach">Its reach.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The y where its life changes happen.</returns>
    private double PlaceArrow(SequenceArrow message, EventInfo info, Reach reach, double[] positions, RowState state)
    {
        var (from, to) = message.Ends;
        var border = message as SequenceBorderMessage;
        var toLeft = border is null ? to < from : border.Left != border.FromBorder;
        var (levelLeft, levelRight) = toLeft ? (info.LevelTo, info.LevelFrom) : (info.LevelFrom, info.LevelTo);

        // The arrow meets the innermost activation box: its right edge on the left, its left edge on the right
        var xLeft = positions[reach.First] - reach.Left + (border is { Left: true } ? BorderInset(border) : LiveDelta * levelLeft);
        var xRight = positions[reach.Last] + reach.Right + (border is { Left: false } ? -BorderInset(border) : levelRight == 0 ? 0 : LiveDelta * (levelRight - 2));
        var top = state.Y;
        var below = Theme.ResponseBelowArrow && message.Arrow.Dotted;
        var arrowY = below ? top + 6 : top + info.TextHeight + 4;
        if (message.Hidden)
        {
            return arrowY + info.Slant.Right;
        }

        // Each further receiver has an arrow of its own, 2 pixels lower than the one before
        var more = message is SequenceMessage { MoreReceivers: var receivers } ? receivers : [];
        for (var i = 0; i < more.Length; i++)
        {
            Tick();
            var (sender, receiver) = (positions[from], positions[more[i]]);
            state.Items.Add(new PlacedMessage(message, Math.Min(sender, receiver), Math.Max(sender, receiver), arrowY + (2 * (i + 1)), receiver < sender, null, null, 0, 0)
            {
                Slant = SlantOf(message, receiver < sender),
            });
        }

        var textTop = below ? arrowY + 2 + ArrowClearance : top + 4;
        var leftHead = (toLeft ? message.Arrow.ToHead : message.Arrow.FromHead) != ArrowHead.None;
        var rightHead = (toLeft ? message.Arrow.FromHead : message.Arrow.ToHead) != ArrowHead.None;
        var textX = AlignText(xLeft, xRight, info.TextWidth, (leftHead, rightHead), toLeft);
        state.Items.Add(new PlacedMessage(message, xLeft, xRight, arrowY, toLeft, info.Label, info.Number, textX, textTop) { Slant = info.Slant });
        return arrowY + info.Slant.Right;
    }

    /// <summary>
    ///     Gets how far inside its border end an arrow stops, so that a circle there has room.
    /// </summary>
    /// <param name="border">The message.</param>
    /// <returns>The distance.</returns>
    private static double BorderInset(SequenceBorderMessage border) => (border.FromBorder ? border.Arrow.FromCircle : border.Arrow.ToCircle) ? 6 : 0;

    /// <summary>
    ///     Draws the arrows from and to the border out to the edges of the diagram, which are known at the end only.
    /// </summary>
    /// <param name="state">The row state.</param>
    private static void FinishBorders(RowState state)
    {
        for (var i = 0; i < state.Items.Count; i++)
        {
            if (state.Items[i] is PlacedMessage { Message: SequenceBorderMessage { Short: false } border } arrow)
            {
                state.Items[i] = border.Left
                    ? arrow with { XLeft = state.MinX + BorderInset(border) }
                    : arrow with { XRight = state.MaxX - BorderInset(border) };
            }
        }
    }

    /// <summary>
    ///     Gets the x of a message text by the message alignment.
    /// </summary>
    /// <param name="xLeft">The left end of the arrow.</param>
    /// <param name="xRight">The right end of the arrow.</param>
    /// <param name="width">The width of the text.</param>
    /// <param name="heads">Whether the arrow has a head at its left end and at its right end.</param>
    /// <param name="toLeft">Whether the arrow points to the left.</param>
    /// <returns>The x.</returns>
    private double AlignText(double xLeft, double xRight, double width, (bool Left, bool Right) heads, bool toLeft)
    {
        var setting = Theme.MessageAlign;
        var align = TextAlign.Left;
        if (setting.Equals("center", StringComparison.OrdinalIgnoreCase))
        {
            align = TextAlign.Center;
        }
        else if (setting.Equals("right", StringComparison.OrdinalIgnoreCase))
        {
            align = TextAlign.Right;
        }
        else if (setting.Equals("direction", StringComparison.OrdinalIgnoreCase))
        {
            align = toLeft ? TextAlign.Right : TextAlign.Left;
        }
        else if (setting.Equals("reverseDirection", StringComparison.OrdinalIgnoreCase))
        {
            align = toLeft ? TextAlign.Left : TextAlign.Right;
        }

        return align switch
        {
            TextAlign.Center => ((xLeft + xRight) / 2) - (width / 2),
            TextAlign.Right => xRight - (heads.Right ? 17 : 7) - width,
            _ => xLeft + (heads.Left ? 17 : 7),
        };
    }

    /// <summary>
    ///     Places the loop of a message from a participant to itself.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="reach">Its reach.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The y where its life changes happen.</returns>
    private static double PlaceSelf(SequenceMessage message, EventInfo info, Reach reach, double[] positions, RowState state)
    {
        var topY = state.Y + info.TextHeight + 4;
        var bottomY = topY + 13;
        if (!message.Hidden)
        {
            var life = positions[message.From];
            var (before, after) = (LiveDelta * info.LevelFrom, LiveDelta * info.LevelTo);
            double start, end, turn, textX;
            if (message.HeadOnLeft)
            {
                // The loop starts at the left edge of the activation boxes. (PlantUML's own steps: where a loop starts or
                // ends an activation inside another one, its ends are not on the edge of a box)
                var edge = life - (info.LevelFrom > 0 ? LiveDelta : 0);
                var inside = info.LevelFrom > 1 ? before - LiveDelta : 0;
                start = after > before ? edge : edge + inside;
                end = edge - 1 + (after.CompareTo(before) switch
                {
                    > 0 => info.LevelFrom > 0 ? before : -LiveDelta,
                    < 0 => info.LevelFrom == 1 ? LiveDelta : 0,
                    _ => inside,
                });
                turn = edge - SelfLoop;
                textX = life - reach.Left + 7;
            }
            else
            {
                var edge = life + Math.Max(before, after);
                start = life + before;
                end = life + after + (after < before ? 0 : 1);
                turn = edge + SelfLoop;
                textX = edge + 7;
            }

            state.Items.Add(new PlacedSelf(message, start, end, turn, topY, bottomY, info.LevelFrom, info.Label!, info.Number, textX, state.Y + 4));
        }

        // An activation starts where the loop comes back, and one ends where it leaves
        var ends = message.Changes.Any(c => c.Action == LifeAction.Deactivate) && message.Changes.All(c => c.Action != LifeAction.Activate);
        return ends ? topY : bottomY;
    }

    /// <summary>
    ///     Places a note on a row.
    /// </summary>
    /// <param name="note">The note (with its participants resolved).</param>
    /// <param name="info">Its measures.</param>
    /// <param name="top">The top of the row.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The height the note needs on the row.</returns>
    private double PlaceNote(SequenceNote note, EventInfo info, double top, double[] positions, RowState state)
    {
        var width = info.TextWidth;
        var (first, last) = (Math.Min(note.First, note.Last), Math.Max(note.First, note.Last));
        double x;
        var used = width;
        switch (note.Position)
        {
            case NotePosition.Left:
                x = positions[first] - width;
                break;
            case NotePosition.Right:
                x = positions[first] + (LiveDelta * info.LevelFrom);
                break;
            default:
                // (as PlantUML does, a note over 'B, A' with A before B is as wide as its text)
                if (note.First < note.Last)
                {
                    var span = positions[last] + (_columns[last].Width / 2) - (positions[first] - (_columns[first].Width / 2));
                    used = Math.Max(width, span);
                }

                x = ((positions[first] + positions[last]) / 2) - (used / 2);
                break;
        }

        return PlaceNoteBox(note, info, top, x, used, state);
    }

    /// <summary>
    ///     Places a note in its layout box: the outline is 5 pixels inside it, as wide and high as the text with its
    ///     paddings (in whole pixels, as PlantUML draws it).
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="top">The top of the row.</param>
    /// <param name="x">The left of the layout box.</param>
    /// <param name="used">The width of the layout box (wider than the note's own width for a note across participants).</param>
    /// <param name="state">The row state.</param>
    /// <param name="slack">The free space between the note and its message, which a group frame does not go around.</param>
    /// <returns>The height the note needs on the row.</returns>
    private static double PlaceNoteBox(SequenceNote note, EventInfo info, double top, double x, double used, RowState state, double slack = 0)
    {
        var text = info.Text!;
        var outlineX = x + 5;
        var outlineY = top + 5;
        var outlineWidth = Math.Floor(used - 10);
        var outlineHeight = Math.Floor(info.TextHeight);
        var shift = (used - info.TextWidth) / 2;
        var (textX, textY) = note.Shape switch
        {
            NoteShape.Hexagon => (12.0, 4.0),
            NoteShape.Box => (4.0, 4.0),
            _ => (6.0, 5.0),
        };
        state.Items.Add(new PlacedNote(note, outlineX, outlineY, outlineWidth, outlineHeight, text, outlineX + textX + shift, outlineY + textY));
        state.Extent(x, x + used, x + slack, x + used - slack);
        return info.Height;
    }

    /// <summary>
    ///     Applies a life change at a y: opens or closes an activation box, or destroys a life line.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="y">The y.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <param name="cross">Whether the end of a life line gets a cross.</param>
    private void ApplyChange(LifeChange change, double y, double[] positions, RowState state, bool cross = true)
    {
        var p = change.Participant;
        var open = state.Open[p];
        switch (change.Action)
        {
            case LifeAction.Activate:
                open.Add((y, change.Fill));
                break;
            case LifeAction.Deactivate when open.Count > 0:
                CloseActivation(p, y, positions, state);
                break;
            case LifeAction.Destroy:
                while (open.Count > 0)
                {
                    CloseActivation(p, y, positions, state);
                }

                // The life line ends with the row of the destroying message
                state.DestroyY[p] ??= y + 8;
                if (cross)
                {
                    state.Items.Add(new PlacedDestroy(positions[p], y));
                }

                break;
        }
    }

    /// <summary>
    ///     Closes the innermost open activation of a participant.
    /// </summary>
    /// <param name="p">The participant.</param>
    /// <param name="y">The y where it ends.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    private void CloseActivation(int p, double y, double[] positions, RowState state)
    {
        var open = state.Open[p];
        var level = open.Count;
        var (start, fill) = open[^1];
        open.RemoveAt(open.Count - 1);
        var x = positions[p] - LiveDelta + (LiveDelta * (level - 1));
        state.Activations.Add(new PlacedActivation(_model.Participants[p].Code, x, start, y, fill));
    }

    /// <summary>
    ///     Closes every open activation at the end of its life line.
    /// </summary>
    /// <param name="state">The row state.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="lifelineEnd">The y where the life lines end.</param>
    private void CloseActivations(RowState state, double[] positions, double lifelineEnd)
    {
        for (var p = 0; p < state.Open.Length; p++)
        {
            while (state.Open[p].Count > 0)
            {
                CloseActivation(p, state.DestroyY[p] ?? lifelineEnd, positions, state);
            }
        }

        // Outer boxes first, so nested ones are drawn over them
        state.Activations.Sort((a, b) => a.X.CompareTo(b.X));
    }

    /// <summary>
    ///     The state of the row placement.
    /// </summary>
    /// <param name="participants">The number of participants.</param>
    private sealed class RowState(int participants)
    {
        /// <summary>Gets or sets the top of the next row.</summary>
        public double Y { get; set; }

        /// <summary>Gets the placed events.</summary>
        public List<PlacedItem> Items { get; } = [];

        /// <summary>Gets the closed activation boxes.</summary>
        public List<PlacedActivation> Activations { get; } = [];

        /// <summary>Gets the open activations of every participant (start and fill), innermost last.</summary>
        public List<(double Y, Rgba32? Fill)>[] Open { get; } = Enumerable.Range(0, participants).Select(_ => new List<(double, Rgba32?)>()).ToArray();

        /// <summary>Gets the y where every participant's life line is destroyed, or null.</summary>
        public double?[] DestroyY { get; } = new double?[participants];

        /// <summary>Gets the delays (top and bottom).</summary>
        public List<(double Top, double Bottom)> Delays { get; } = [];

        /// <summary>Gets the open group frames, innermost last.</summary>
        public List<OpenFrame> Groups { get; } = [];

        /// <summary>Gets the left of everything placed.</summary>
        public double MinX { get; private set; } = double.PositiveInfinity;

        /// <summary>Gets the right of everything placed.</summary>
        public double MaxX { get; private set; } = double.NegativeInfinity;

        /// <summary>
        ///     Adds a horizontal extent to the diagram and to the innermost open frame.
        /// </summary>
        /// <param name="min">The left.</param>
        /// <param name="max">The right.</param>
        /// <param name="frameMin">The left as a group frame sees it (the drawn extent), or null for the same.</param>
        /// <param name="frameMax">The right as a group frame sees it (the drawn extent), or null for the same.</param>
        public void Extent(double min, double max, double? frameMin = null, double? frameMax = null)
        {
            MinX = Math.Min(MinX, min);
            MaxX = Math.Max(MaxX, max);
            if (Groups.Count > 0)
            {
                var frame = Groups[^1];
                frame.MinX = Math.Min(frame.MinX, frameMin ?? min);
                frame.MaxX = Math.Max(frame.MaxX, frameMax ?? max);
            }
        }
    }
}

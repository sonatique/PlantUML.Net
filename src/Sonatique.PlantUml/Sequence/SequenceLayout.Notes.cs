// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The notes at a message (beside, above and below it), at a reference and at the end of a group, and the notes at
///     participants that share a row.
/// </content>
/// <remarks>
///     PlantUML puts one note after the other around the message: a note beside it makes the row as high as itself, and one
///     above or below it adds its height and a gap. The line that rows side by side have in common, the bars, and the
///     measures between messages stay where they are without a note above the message; only what is drawn moves down.
///     PlantUML draws two notes at one side of a message over each other, or loses the first one. Here the second one stands
///     beside the first one, further out, as PlantUML does it at a loop.
/// </remarks>
internal sealed partial class SequenceLayout
{
    /// <summary>The space between a message and a note above or below it.</summary>
    private const double NoteGap = 10;

    /// <summary>
    ///     Finds the last note that belongs to an event.
    /// </summary>
    /// <param name="index">The index of the event.</param>
    /// <returns>The index of the last note, or of the event itself.</returns>
    private int EndOfNotes(int index)
    {
        while (index + 1 < _model.Events.Count && _model.Events[index + 1] is SequenceNote { OnMessage: true } or SequenceNote { IsMerged: true })
        {
            Tick();
            index++;
        }

        return index;
    }

    /// <summary>
    ///     Measures the row of a message with the notes at it, and places them.
    /// </summary>
    /// <param name="index">The event index of the message.</param>
    /// <param name="left">The x of the first participant.</param>
    /// <param name="right">The x of the last participant.</param>
    /// <param name="top">The top of the row.</param>
    /// <param name="state">The row state that the notes are added to, or null to measure only.</param>
    /// <returns>The row.</returns>
    private MessageRow RowOf(int index, double left, double right, double top = 0, RowState? state = null)
    {
        var (message, info) = ((SequenceArrow)_model.Events[index], _info[index]);
        var reach = ReachOf(message, info);
        var isLoop = message is SequenceMessage { IsSelf: true };
        var onLeft = message is SequenceMessage { HeadOnLeft: true };
        var row = new MessageRow(left - reach.Left, right + reach.Right, left - reach.DrawnLeft, right + reach.DrawnRight, info.Height)
        {
            BoxLeft = isLoop && onLeft ? left - reach.Left : left,
            BoxRight = isLoop && !onLeft ? right + reach.Right : right,
        };
        if (!isLoop && reach.First != reach.Last)
        {
            // (that long is the arrow anyway, except while the columns are still moving)
            row = row with { Right = Math.Max(row.Right, row.Left + info.TextWidth + MessageMargin) };
            row = row with { DrawnRight = row.Right };
        }

        var (outerLeft, outerRight) = (left - reach.NoteLeft, right + reach.NoteRight);
        var end = EndOfNotes(index);
        var above = 0.0;
        for (var i = index + 1; i <= end; i++)
        {
            above += ((SequenceNote)_model.Events[i]).Position == NotePosition.Top ? _info[i].Height + NoteGap : 0;
        }

        row = row with { Above = above };
        for (var i = index + 1; i <= end; i++)
        {
            Tick();
            var (note, measures) = ((SequenceNote)_model.Events[i], _info[i]);
            var (width, height) = (measures.TextWidth, measures.Height);
            switch (note.Position)
            {
                case NotePosition.Left:
                    outerLeft = (isLoop ? row.Left : outerLeft) - width;
                    Place(outerLeft, 0);
                    row = row with { Left = outerLeft, DrawnLeft = isLoop ? row.DrawnLeft - width : outerLeft, Height = Math.Max(row.Height, height), BoxLeft = outerLeft, Last = note.Position };
                    break;
                case NotePosition.Right:
                    outerRight = (isLoop ? row.Right : outerRight) + width;
                    Place(outerRight - width, 0);
                    row = row with { Right = outerRight, DrawnRight = isLoop ? row.DrawnRight + width : outerRight, Height = Math.Max(row.Height, height), BoxRight = outerRight, Last = note.Position };
                    break;
                default:
                    var (x, middle) = (row.Left, (row.Left + row.Right) / 2);
                    if (note.Position == NotePosition.Top)
                    {
                        above -= height + NoteGap;
                        Place(x, 0, (middle, info.Line + height + NoteGap, x + (width / 2), height - NoteGap));
                    }
                    else
                    {
                        Place(x, row.Height + NoteGap, (middle, info.Line, x + (width / 2), row.Height + NoteGap + 5));
                    }

                    var reached = Math.Max(row.Right, x + width);
                    row = row with { Right = reached, DrawnLeft = x, DrawnRight = reached, Height = row.Height + height + NoteGap, Last = note.Position };
                    break;
            }

            void Place(double x, double y, (double X1, double Y1, double X2, double Y2)? line = null)
            {
                if (state is not null)
                {
                    var from = top + above;
                    PlaceNoteBox(note, measures, from + y, x, width, state, line is var (x1, y1, x2, y2) ? (x1, from + y1, x2, from + y2) : null);
                }
            }
        }

        return row;
    }

    /// <summary>
    ///     Places the notes at a reference or at the end of a group: beside it, at its top.
    /// </summary>
    /// <param name="index">The index of the event.</param>
    /// <param name="left">The left of what the notes stand beside.</param>
    /// <param name="right">The right of it.</param>
    /// <param name="top">The top of the notes.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The index of the last note.</returns>
    private int PlaceNotesBeside(int index, double left, double right, double top, RowState state)
    {
        var end = EndOfNotes(index);
        for (var i = index + 1; i <= end; i++)
        {
            var (note, info) = ((SequenceNote)_model.Events[i], _info[i]);
            var isLeft = note.Position == NotePosition.Left;
            PlaceNoteBox(note, info, top, isLeft ? left - info.TextWidth : right, info.TextWidth, state);
            (left, right) = isLeft ? (left - info.TextWidth, right) : (left, right + info.TextWidth);
        }

        return end;
    }

    /// <summary>
    ///     Adds up the widths of the notes at a reference or at the end of a group.
    /// </summary>
    /// <param name="index">The index of the event.</param>
    /// <returns>The widths on both sides.</returns>
    private (double Left, double Right) NotesBeside(int index)
    {
        var (left, right) = (0.0, 0.0);
        for (var (i, end) = (index + 1, EndOfNotes(index)); i <= end; i++)
        {
            var width = _info[i].TextWidth;
            (left, right) = ((SequenceNote)_model.Events[i]).Position == NotePosition.Left ? (left + width, right) : (left, right + width);
        }

        return (left, right);
    }

    /// <summary>
    ///     Measures what the notes have to know of each other: the row that notes at participants share, and the room of the
    ///     notes at the end of a group.
    /// </summary>
    private void MeasureNoteRows()
    {
        var groups = new Stack<EventInfo>();
        for (var i = 0; i < _info.Length; i++)
        {
            Tick();
            switch (_model.Events[i])
            {
                case SequenceGroupStart:
                    groups.Push(_info[i]);
                    break;
                case SequenceGroupEnd when groups.TryPop(out var start):
                    start.Notes = NotesBeside(i);
                    break;
                case SequenceReference:
                    _info[i].Notes = NotesBeside(i);
                    break;
                case SequenceNote { OnMessage: false, IsMerged: false } when EndOfNotes(i) is var end && end > i:
                    MeasureMergedNotes(i, end);
                    break;
            }
        }
    }

    /// <summary>
    ///     Measures notes that share a row: notes at one side of a participant stand beside each other.
    /// </summary>
    /// <param name="first">The event index of the first note.</param>
    /// <param name="last">The event index of the last note.</param>
    private void MeasureMergedNotes(int first, int last)
    {
        var taken = new Dictionary<(int, NotePosition), double>();
        var height = 0.0;
        for (var i = first; i <= last; i++)
        {
            Tick();
            var (note, info) = ((SequenceNote)_model.Events[i], _info[i]);
            info.IsMerged = true;
            height = Math.Max(height, info.Height);
            if (note.Position is NotePosition.Left or NotePosition.Right)
            {
                var place = (note.First, note.Position);
                info.Offset = taken.GetValueOrDefault(place);
                taken[place] = info.Offset + info.TextWidth;
            }
        }

        // (the first one stands for the row)
        (_info[first].Height, _info[first].Line) = (height, height / 2);
    }

    /// <summary>
    ///     Gets where a note at participants is, measured from their life lines.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="info">Its measures.</param>
    /// <returns>Its left and its right, from the middle of its participants.</returns>
    private (double Left, double Right) SpanOf(SequenceNote note, EventInfo info)
    {
        var width = info.TextWidth;
        return note.Position switch
        {
            NotePosition.Left => (-width - info.Offset, -info.Offset),
            NotePosition.Right => ((LiveDelta * info.LevelFrom) + info.Offset, (LiveDelta * info.LevelFrom) + info.Offset + width),
            _ when note.IsSeveral && !info.IsMerged => (-WidthOver(note, info) / 2, WidthOver(note, info) / 2),
            _ => (-width / 2, width / 2),
        };
    }

    /// <summary>
    ///     Adds the constraints that keep notes on one row apart. As in PlantUML, notes at one participant are not.
    /// </summary>
    /// <param name="first">The event index of the first note.</param>
    /// <param name="constraints">The constraints.</param>
    private void AddMergedConstraints(int first, List<Push> constraints)
    {
        var end = EndOfNotes(first);
        for (var i = first; i <= end; i++)
        {
            for (var j = i + 1; j <= end; j++)
            {
                Tick(PushWork);
                var (a, b) = (i, j);
                if (((SequenceNote)_model.Events[a]).First > ((SequenceNote)_model.Events[b]).First)
                {
                    (a, b) = (b, a);
                }

                var (left, right) = ((SequenceNote)_model.Events[a], (SequenceNote)_model.Events[b]);
                if (left.First != right.First)
                {
                    constraints.Add(new Push(right.First, left.First, SpanOf(left, _info[a]).Right - SpanOf(right, _info[b]).Left) { ToOther = right.Last, FromOther = left.Last });
                }
            }
        }
    }

    /// <summary>
    ///     Places notes at participants that share a row.
    /// </summary>
    /// <param name="first">The event index of the first note.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The event index of the last note.</returns>
    private int PlaceMergedNotes(int first, double[] positions, RowState state)
    {
        var top = PlaceBeside(first, _info[first].Height, state);
        state.Notes = null;
        var end = EndOfNotes(first);
        for (var i = first; i <= end; i++)
        {
            var (note, info) = ((SequenceNote)_model.Events[i], _info[i]);
            var middle = (positions[note.First] + positions[note.Last]) / 2;
            var (left, right) = SpanOf(note, info);
            PlaceNoteBox(note, info, top, middle + left, info.TextWidth, state);
            state.Extent(middle + left, middle + right);
        }

        return end;
    }

    /// <summary>
    ///     The row of a message with the notes at it.
    /// </summary>
    /// <param name="Left">The left of the room that it takes.</param>
    /// <param name="Right">The right of it.</param>
    /// <param name="DrawnLeft">The left as a group frame sees it.</param>
    /// <param name="DrawnRight">The right as a group frame sees it.</param>
    /// <param name="Height">The height.</param>
    private readonly record struct MessageRow(double Left, double Right, double DrawnLeft, double DrawnRight, double Height)
    {
        /// <summary>Gets how far down the notes above the message move it.</summary>
        public double Above { get; init; }

        /// <summary>Gets the left of a loop on the left and of the notes on the left, which a box goes around.</summary>
        public double BoxLeft { get; init; }

        /// <summary>Gets the right of a loop on the right and of the notes on the right.</summary>
        public double BoxRight { get; init; }

        /// <summary>Gets the place of the last note, or null without one.</summary>
        public NotePosition? Last { get; init; }
    }
}

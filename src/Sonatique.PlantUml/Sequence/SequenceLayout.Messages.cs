// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The rows: messages, self messages, and notes, and the assembly of the geometry.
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
        var titleHeights = TitleHeights();
        var headTop = Margin + titleHeights.Values.DefaultIfEmpty(0).Max();
        var headHeight = n == 0 ? 0 : _columns.Max(c => c.Height);
        var headBottom = headTop + headHeight;

        var state = new RowState(n) { Y = headBottom + FirstRowGap, Top = headBottom + FirstRowGap };
        for (var p = 0; p < n; p++)
        {
            var half = _columns[p].Width / 2;
            state.Extent(positions[p] - half, positions[p] + Math.Max(half, LiveDelta * _columns[p].MaxLevel));
        }

        foreach (var box in _model.Boxes)
        {
            state.Extent(
                positions[box.First] - (_columns[box.First].Width / 2) - _titleMargins[box.First].Left,
                positions[box.Last] + (_columns[box.Last].Width / 2) + _titleMargins[box.Last].Right + BoxGap);
        }

        // (as in PlantUML, the diagram starts at its left edge also when every participant was pushed away from it)
        state.Extent(0, 0);
        PlaceEvents(positions, state, 0, _info.Length);

        // (a row beside a taller one can end above it; as in PlantUML, the text of a measure that starts above the life
        // lines makes them longer by that)
        var lowest = state.Items.Select(BottomOf).DefaultIfEmpty(0).Max();
        var above = state.Items.OfType<PlacedMeasure>().SelectMany(m => m.Text is null ? [] : DrawnParts(m.Text, m.TextTop)).Select(part => headBottom - part.Top).DefaultIfEmpty(0).Max();
        var lifelineEnd = Math.Max(state.Y, lowest + Math.Max(0, above)) + LastRowGap;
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
                state.Lives[p].CreatedY is null ? headBottom : double.NaN,
                footbox ? lifelineEnd : double.NaN));
        }

        var bottom = footbox ? lifelineEnd + headHeight : lifelineEnd;
        var boxes = PlaceBoxes(participants, titleHeights, bottom);
        bottom += boxes.Count > 0 ? 10 : 0;
        FinishBorders(state);
        var lifelines = FinishLives(positions, state, headBottom, lifelineEnd);
        var minX = double.IsFinite(state.MinX) ? state.MinX : Margin;
        var maxX = double.IsFinite(state.MaxX) ? state.MaxX : minX;
        var bodyRight = maxX;
        if (_frames.Count > 0 || (_model.Events.Count > 0 && _model.Events[^1] is SequenceMeasure)
            || _model.Events.Any(e => e is SequenceNote { IsSeveral: true } or SequenceNote { Position: NotePosition.Top or NotePosition.Bottom }))
        {
            // The text of a measure, what stands out of a frame that was read early, a note that grew with the columns, and
            // one above or below a message that is wider than the note beside it are still on the page, without a margin
            maxX = Math.Max(maxX, state.Items.Select(RightOf).Concat(boxes.Select(b => b.X + b.Width)).Max() - Margin);
        }

        return new SequenceGeometry(
            participants,
            lifelines,
            [.. state.Activations.OrderBy(a => a.X)],
            state.Items,
            boxes,
            PagesOf(state, headBottom, lifelineEnd, bodyRight, maxX - bodyRight),
            Margin - minX,
            maxX - minX + (2 * Margin),
            bottom + Margin)
        {
            Overhang = maxX - bodyRight,
        };
    }

    /// <summary>
    ///     Finds the pages between the page breaks.
    /// </summary>
    /// <param name="state">The row state with everything placed.</param>
    /// <param name="start">The y where the life lines start.</param>
    /// <param name="end">The y where the life lines end.</param>
    /// <param name="right">The right of the diagram without what stands out of it.</param>
    /// <param name="overhang">What stands out of it.</param>
    /// <returns>The pages from top to bottom.</returns>
    private List<SequencePage> PagesOf(RowState state, double start, double end, double right, double overhang)
    {
        // (a group beside another one can have a break above the one before it)
        var breaks = state.Items.OfType<PlacedPageBreak>().OrderBy(b => b.Top).ToList();
        var pages = new List<SequencePage>(breaks.Count + 1);
        for (var i = 0; i <= breaks.Count; i++)
        {
            // Every page has the heads, the life lines and the tails of all participants
            Tick(i == 0 ? 0 : PartWork * ((3 * _columns.Length) + _model.Boxes.Count));
            pages.Add(new SequencePage(
                i == 0 ? _model.Page.Title : breaks[i - 1].Break.Title,
                i == 0 ? _model.KeywordLocation : breaks[i - 1].Break.Location,
                i == 0 ? start : breaks[i - 1].Top,
                i == breaks.Count ? end : Math.Min(breaks[i].Top + PageBreakRow, end),
                breaks.Count == 0 ? overhang : 0));
        }

        // What goes on over several pages is drawn on each
        var ends = pages.ConvertAll(page => (page.Top, page.Bottom));
        foreach (var (top, bottom) in state.Activations.Select(a => (a.Y1, a.Y2))
            .Concat(state.Items.OfType<PlacedGroup>().Select(g => (g.Y, g.Y + g.Height)))
            .Concat(state.Items.OfType<PlacedMeasure>().Select(m => (m.Y1, m.Y2))))
        {
            Tick(PartWork * (ScenePages.FirstPage(ends, bottom) - ScenePages.FirstPage(ends, top)));
        }

        foreach (var item in overhang > 0 && breaks.Count > 0 ? state.Items : [])
        {
            var bottom = item is PlacedMeasure measure ? measure.TextTop + (measure.Text?.Lines is [var line, ..] ? line.Height - line.Descent : 0) : BottomOf(item);
            var last = ScenePages.FirstPage(ends, bottom);
            for (var i = item is PlacedGroup group ? ScenePages.FirstPage(ends, group.Y) : last; i <= last; i++)
            {
                pages[i] = pages[i] with { Overhang = Math.Max(pages[i].Overhang, RightOf(item) - Margin - right) };
            }
        }

        return pages;
    }

    /// <summary>
    ///     Gets the bottom of a placed event, as PlantUML measures what is drawn.
    /// </summary>
    /// <param name="item">The event.</param>
    /// <returns>The y.</returns>
    private double BottomOf(PlacedItem item)
    {
        return item switch
        {
            PlacedGroup group => group.Y + group.Height - 1,
            PlacedReference reference => reference.Y + reference.Height - 1,
            PlacedNote note => note.Y + note.Height - (note.Note.Shape == NoteShape.Box ? 1 : 0),
            PlacedDivider divider => divider.Top + ((divider.Height + divider.RectHeight) / 2) - 1,
            PlacedDelay delay => OfText(delay.Text, delay.Top),
            PlacedMeasure measure => Math.Max(Math.Max(measure.Y1 + 10, measure.Y2), measure.Text is null ? 0 : DrawnParts(measure.Text, measure.TextTop).Select(part => part.Bottom).Append(measure.TextTop).Max()),
            PlacedHead head => head.Top + _columns[head.Participant].Height - 2,
            PlacedDestroy destroy => destroy.Y + 9,
            PlacedSelf self => self.BottomY + OfHead(self.Message.Arrow.ToHead, 0),
            PlacedMessage message => Math.Max(OfArrow(message), message.Label is null ? 0 : OfText(message.Label, message.TextTop)),
            _ => 0,
        };

        static double OfText(TextBlock text, double top) => text.Lines.Count == 0 ? top : top + text.Height - text.Lines[^1].Descent + 1.5;

        static double OfArrow(PlacedMessage message)
        {
            var (from, to) = (message.Message.Arrow.FromHead, message.Message.Arrow.ToHead);
            var (left, right) = message.ToLeft ? (to, from) : (from, to);
            var length = message.XRight - message.XLeft;
            return message.ArrowY + Math.Max(
                message.Slant.Left + OfHead(left, Math.Atan2(message.Slant.Left, length)),
                message.Slant.Right + OfHead(right, Math.Atan2(message.Slant.Right, length)));
        }

        // (a filled head is measured as if the arrow were straight)
        static double OfHead(ArrowHead head, double angle) => head switch
        {
            ArrowHead.Filled or ArrowHead.HalfBottom => 4,
            ArrowHead.Open or ArrowHead.OpenHalfBottom => Math.Max(0, (4 * Math.Cos(angle)) - (10 * Math.Sin(angle))),
            ArrowHead.Cross => 5,
            _ => 0,
        };
    }

    /// <summary>
    ///     Gets the top and the bottom of each part of a text as PlantUML measures what it draws: a line may hold a table,
    ///     a tree, an icon or a rule.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="top">Its top.</param>
    /// <returns>The top and the bottom of each part.</returns>
    private static IEnumerable<(double Top, double Bottom)> DrawnParts(TextBlock text, double top) =>
        text.Draw(0, top, TextAlign.Left, string.Empty, line: TextRule.Hidden)
            .SelectMany(item => item is SceneText line ? line.TextBoxes(line.X, line.Baseline) : Scene.BoundsOf([item]) is { } box ? [box] : [])
            .Select(box => (box.Y, box.Bottom));

    /// <summary>
    ///     Gets the right of a placed event that can stand out of the diagram.
    /// </summary>
    /// <param name="item">The event.</param>
    /// <returns>The x.</returns>
    private static double RightOf(PlacedItem item)
    {
        return item switch
        {
            PlacedGroup group => group.X + group.Width,
            PlacedReference reference => reference.X + reference.Width,
            PlacedNote note => note.X + note.Width,
            PlacedSelf self => Math.Max(self.TurnX, OfText(self.TextX, self.Number, self.Label)),
            PlacedMeasure measure => measure.TextX + (measure.Text?.Width ?? 0),
            PlacedMessage message => Math.Max(message.XRight - 2, message.Label is null ? 0 : OfText(message.TextX, message.Number, message.Label)),
            _ => 0,
        };

        static double OfText(double x, TextBlock? number, TextBlock label) => x + (number is null ? 0 : number.Width + 4) + label.Width;
    }

    /// <summary>
    ///     Places the events, row after row.
    /// </summary>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <param name="i">The index of the first event.</param>
    /// <param name="end">The index after the last one.</param>
    private void PlaceEvents(double[] positions, RowState state, int i, int end)
    {
        var events = _model.Events;
        while (i < end)
        {
            Tick();
            var info = _info[i];
            state.Row += events[i] is SequenceLifeEvent ? 0 : 1;
            switch (events[i])
            {
                case SequenceArrow message:
                    i = PlaceMessage(message, i, positions, state);
                    break;
                case SequenceLifeEvent life:
                    var x = positions[life.Change.Participant];
                    state.Extent(x - (info.LevelFrom > 0 ? LiveDelta : 0), x + (LiveDelta * info.LevelFrom));
                    PlaceLifeEvent(life, info, positions, state);
                    state.Notes = null;
                    break;
                case SequenceNote when info.IsMerged:
                    state.LastMessage = -1;
                    i = PlaceMergedNotes(i, positions, state);
                    break;
                case SequenceNote note:
                    state.LastMessage = -1;
                    PlaceNote(note, info, PlaceBeside(i, info.Height, state), positions, state);
                    break;
                case SequenceGroupStart start:
                    OpenGroup(start, info, state);
                    break;
                case SequenceGroupElse otherwise:
                    PlaceElse(otherwise, info, state);
                    break;
                case SequenceGroupEnd:
                    i = CloseGroup(i, state);
                    break;
                case SequenceReference reference:
                    i = PlaceReference(reference, i, positions, state);
                    break;
                case SequenceDivider:
                    PlaceDivider(info, state);
                    break;
                case SequenceDelay delay:
                    PlaceDelay(delay, info, state, positions);
                    break;
                case SequencePageBreak page:
                    // (as in PlantUML, a group goes to the left edge of the diagram for it)
                    state.Extent(0, 0);
                    state.Items.Add(new PlacedPageBreak(page, 0, 0, state.Y));
                    state.Advance(info.Height);
                    break;
                case SequenceMeasure measure:
                    var (y1, y2) = (_info[measure.FromEvent].Place.Y, _info[measure.ToEvent].Place.Y);
                    var placed = new PlacedMeasure(measure, 0, Math.Min(y1, y2) + 2, Math.Max(y1, y2) - 2, info.Text);
                    state.Items.Add(placed.TextTop >= 0 ? placed : throw new PlantUmlException(
                        PlantUmlDiagnosticCodes.StatementUnsupported,
                        "the text of this arrow is so high that it starts above the diagram",
                        measure.Location,
                        "write the text in fewer lines"));
                    break;
                default:
                    // (a space leaves the common line of the rows as it is)
                    var line = state.Line;
                    state.Advance(info.Height);
                    state.Line = line;
                    break;
            }

            i++;
        }
    }

    /// <summary>
    ///     Places the row of a message or a note: below everything before it, or beside the row before it.
    /// </summary>
    /// <remarks>
    ///     Rows side by side have one line in common, which goes through the arrows and through the middle of the notes. The
    ///     first of them moves down when another one needs more room above the line.
    /// </remarks>
    /// <param name="index">The event index.</param>
    /// <param name="height">The height of the row.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The top of the row.</returns>
    private double PlaceBeside(int index, double height, RowState state)
    {
        var (item, line, previous) = (_model.Events[index], _info[index].Line, state.Y);
        if (!item.WithPrevious)
        {
            state.Line = (state.Y, LineOf(index));
        }

        var top = state.Line is var (origin, offset) ? origin + (offset - line) : state.Top;
        var notes = item.WithPrevious ? state.Notes ?? [] : [];
        if (item is SequenceNote note && !notes.Add(PlaceOf(note)))
        {
            // (as in PlantUML, a second note at one place stands below everything before it)
            top = state.Y;
        }

        state.Y = top + height;
        if (item.WithPrevious && state.Line is not null && _model.Events.ElementAtOrDefault(index + 1) is not SequenceNote { OnMessage: true })
        {
            // (as PlantUML does, a message with a note of its own forgets how far down the rows before it go)
            state.Y = Math.Max(state.Y, previous);
        }

        state.Top = top;
        state.Notes = item is SequenceNote ? notes : null;
        state.AddToBody(line, height, item.WithPrevious);
        return top;
    }

    /// <summary>
    ///     Finds how far the common line of the rows side by side is below the top of the highest of them.
    /// </summary>
    /// <param name="index">The event index of the first of them.</param>
    /// <returns>The distance.</returns>
    private double LineOf(int index)
    {
        var line = _info[index].Line;
        HashSet<(int, NotePosition, bool)>? notes = _model.Events[index] is SequenceNote first ? [PlaceOf(first)] : null;
        for (var i = index + 1; i < _model.Events.Count; i++)
        {
            Tick();
            switch (_model.Events[i])
            {
                case SequenceNote { OnMessage: true } or SequenceNote { IsMerged: true }:
                    continue;
                case SequenceArrow { WithPrevious: true }:
                    notes = null;
                    break;
                case SequenceNote { WithPrevious: true } note:
                    notes ??= [];
                    if (!notes.Add(PlaceOf(note)))
                    {
                        continue;
                    }

                    break;
                case SequenceLifeEvent or SequenceSpace:
                    notes = null;
                    continue;
                default:
                    return line;
            }

            line = Math.Max(line, _info[i].Line);
        }

        return line;
    }

    /// <summary>
    ///     Gets the place of a note: two notes at one place cannot stand side by side.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <returns>Its participant, its side, and whether it is over several participants.</returns>
    private static (int, NotePosition, bool) PlaceOf(SequenceNote note) => (note.First, note.Position, note.IsSeveral);

    /// <summary>
    ///     Places a message with the notes on its row.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="index">Its event index.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The index of the last event placed on the row.</returns>
    private int PlaceMessage(SequenceArrow message, int index, double[] positions, RowState state)
    {
        var info = _info[index];

        // (messages side by side are one for the life changes at them)
        var silent = message.WithPrevious && state.LastMessage >= 0;
        state.LastMessage = silent ? state.LastMessage : index;
        var reach = ReachOf(message, info);
        var (left, right) = (positions[reach.First], positions[reach.Last]);
        var row = RowOf(index, left, right);
        var top = PlaceBeside(index, row.Height, state);
        state.Extent(row.Left, row.Right, row.DrawnLeft, row.DrawnRight);
        info.Place = (top + info.Line, row.Left, row.Right);

        // (as in PlantUML, only what is drawn moves down for a note above the message, not its life changes)
        var changeY = message is SequenceMessage { IsSelf: true } self
            ? PlaceSelf(self, info, reach, top + row.Above, positions, state)
            : PlaceArrow(message, info, reach, top + row.Above, positions, state);
        RowOf(index, left, right, top, state);
        AddSteps(message, info, top, changeY - row.Above, silent, state);
        return EndOfNotes(index);
    }

    /// <summary>
    ///     Places the arrow of a message between two participants, or between a participant and the border.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="reach">Its reach.</param>
    /// <param name="top">The top of its row.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The y where its life changes happen.</returns>
    private double PlaceArrow(SequenceArrow message, EventInfo info, Reach reach, double top, double[] positions, RowState state)
    {
        var (from, to) = message.Ends;
        var border = message as SequenceBorderMessage;
        var toLeft = border is null ? to < from : border.Left != border.FromBorder;
        var (levelLeft, levelRight) = toLeft ? (info.LevelTo, info.LevelFrom) : (info.LevelFrom, info.LevelTo);

        // The arrow meets the innermost activation box: its right edge on the left, its left edge on the right
        var xLeft = positions[reach.First] - reach.Left + (border is { Left: true } ? BorderInset(border) : LiveDelta * levelLeft);
        var xRight = positions[reach.Last] + reach.Right + (border is { Left: false } ? -BorderInset(border) : levelRight == 0 ? 0 : LiveDelta * (levelRight - 2));
        var below = Theme.ResponseBelowArrow && message.Arrow.Dotted;
        var arrowY = top + info.Line;
        if (message is SequenceMessage { Creates: true })
        {
            state.Items.Add(new PlacedHead(to, toLeft ? LiveDelta * levelLeft : xRight - positions[to] - reach.Right, top));
        }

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
    ///     Draws the arrows from and to the border, and the partitions, out to the edges of the diagram, which are known at
    ///     the end only, and places the measures between the messages.
    /// </summary>
    /// <param name="state">The row state.</param>
    private void FinishBorders(RowState state)
    {
        for (var i = 0; i < state.Items.Count; i++)
        {
            if (state.Items[i] is PlacedMessage { Message: SequenceBorderMessage { Short: false } border } arrow)
            {
                arrow = border.Left
                    ? arrow with { XLeft = state.MinX + BorderInset(border) }
                    : arrow with { XRight = state.MaxX - BorderInset(border) };

                // (as in PlantUML, the text moves when a frame that was read early has no room for the whole arrow)
                var before = (PlacedMessage)state.Items[i];
                var missing = Math.Max(0, border.Left ? arrow.XLeft - before.XLeft : before.XRight - arrow.XRight);
                state.Items[i] = arrow with { TextX = arrow.TextX + AlignText(missing, -missing, 0, default, arrow.ToLeft) - AlignText(0, 0, 0, default, arrow.ToLeft) };
            }
            else if (state.Items[i] is PlacedMeasure measure)
            {
                state.Items[i] = measure with { X = (MiddleOf(measure.Measure.FromEvent, state) + MiddleOf(measure.Measure.ToEvent, state)) / 2 };
            }
            else if (state.Items[i] is PlacedGroup { Start.IsPartition: true } partition)
            {
                state.Items[i] = partition with { Outline = (state.MinX, state.MaxX - state.MinX) };
            }
        }
    }

    /// <summary>
    ///     Gets the middle of a placed message with the notes at it.
    /// </summary>
    /// <param name="index">Its event index.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The x.</returns>
    private double MiddleOf(int index, RowState state)
    {
        var (_, left, right) = _info[index].Place;

        // (as in PlantUML, a message at the left border without a note counts with its own length from there)
        var atBorder = _model.Events[index] is SequenceBorderMessage { Left: true, Short: false } && _model.Events[index + 1] is not SequenceNote { OnMessage: true };
        return ((left + right) / 2) + (atBorder ? state.MinX - left : 0);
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
    /// <param name="top">The top of its row.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <returns>The y where its life changes happen.</returns>
    private static double PlaceSelf(SequenceMessage message, EventInfo info, Reach reach, double top, double[] positions, RowState state)
    {
        var topY = top + info.TextHeight + 4;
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

            state.Items.Add(new PlacedSelf(message, start, end, turn, topY, bottomY, info.LevelFrom, info.Label!, info.Number, textX, top + 4));
        }

        // An activation starts where the loop comes back, and one ends where it leaves
        return info.AheadFrom is { Closes: true, Opens: false } ? topY : bottomY;
    }

    /// <summary>
    ///     Places a note on a row.
    /// </summary>
    /// <param name="note">The note (with its participants resolved).</param>
    /// <param name="info">Its measures.</param>
    /// <param name="top">The top of the row.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    private void PlaceNote(SequenceNote note, EventInfo info, double top, double[] positions, RowState state)
    {
        var middle = (positions[note.First] + positions[note.Last]) / 2;
        var (left, right) = SpanOf(note, info);
        if (!note.IsSeveral)
        {
            PlaceNoteBox(note, info, top, middle + left, info.TextWidth, state);
            state.Extent(middle + left, middle + right);
            return;
        }

        // (as PlantUML does, a note over 'B, A' with A before B is as wide as its text)
        var used = Math.Max(info.TextWidth, positions[note.Last] + (_columns[note.Last].Width / 2) - (positions[note.First] - (_columns[note.First].Width / 2)));
        PlaceNoteBox(note, info, top, middle - (used / 2), used, state);

        // (as in PlantUML, the room of a note over several participants is the one before the columns moved)
        var half = right;
        state.Extent(
            Math.Min(middle - half, positions[note.First] - (_columns[note.First].Width / 2)),
            Math.Max(middle + half, positions[note.Last] + (_columns[note.Last].Width / 2)));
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
    /// <param name="line">The line to its message, or null.</param>
    private static void PlaceNoteBox(SequenceNote note, EventInfo info, double top, double x, double used, RowState state, (double X1, double Y1, double X2, double Y2)? line = null)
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
        state.Items.Add(new PlacedNote(note, outlineX, outlineY, outlineWidth, outlineHeight, text, outlineX + textX + shift, outlineY + textY) { Line = line });
    }

    /// <summary>
    ///     The state of the row placement.
    /// </summary>
    /// <param name="participants">The number of participants.</param>
    private sealed class RowState(int participants)
    {
        /// <summary>Gets or sets the top of the next row.</summary>
        public double Y { get; set; }

        /// <summary>Gets or sets the top of the last row or group.</summary>
        public double Top { get; set; }

        /// <summary>
        ///     Gets or sets what another row beside the last one has to keep to: the top of the highest of them, and how far
        ///     below it their common line is; or null when it starts at the top of the last one.
        /// </summary>
        public (double Top, double Offset)? Line { get; set; }

        /// <summary>Gets or sets the places of the notes side by side right before the next event, or null.</summary>
        public HashSet<(int First, NotePosition Position, bool Several)>? Notes { get; set; }

        /// <summary>Gets the x of the left edge of the diagram when a group is read while the columns are moving, else null.</summary>
        public double? EarlyEdge { get; init; }

        /// <summary>Gets the placed events.</summary>
        public List<PlacedItem> Items { get; } = [];

        /// <summary>Gets the activation boxes.</summary>
        public List<PlacedActivation> Activations { get; } = [];

        /// <summary>Gets the life of every participant.</summary>
        public Life[] Lives { get; } = [.. Enumerable.Range(0, participants).Select(_ => new Life())];

        /// <summary>Gets or sets the number of the current row: life changes have none.</summary>
        public int Row { get; set; }

        /// <summary>Gets or sets the event index of the last message, or -1 when there is none or a note came after it.</summary>
        public int LastMessage { get; set; } = -1;

        /// <summary>Gets the delays (top and bottom).</summary>
        public List<(double Top, double Bottom)> Delays { get; } = [];

        /// <summary>Gets the open group frames, innermost last.</summary>
        public List<OpenFrame> Groups { get; } = [];

        /// <summary>Gets the left of everything placed.</summary>
        public double MinX { get; private set; } = double.PositiveInfinity;

        /// <summary>Gets the right of everything placed.</summary>
        public double MaxX { get; private set; } = double.NegativeInfinity;

        /// <summary>
        ///     Goes down past something that takes the whole width: a row after it starts below it, or at its top.
        /// </summary>
        /// <param name="height">The height.</param>
        /// <param name="line">Where its line is for the height of a group (PlantUML's own number for something without one).</param>
        /// <param name="beside">Whether it counts as a row beside the one before it, as a section of <c>par2</c> does.</param>
        public void Advance(double height, double line = -1, bool beside = false)
        {
            AddToBody(line, height, beside);
            Top = Y;
            Y += height;
            (Line, Notes) = (null, null);
        }

        /// <summary>
        ///     Adds a row to the height of the innermost open frame.
        /// </summary>
        /// <param name="line">How far below its top its line is.</param>
        /// <param name="height">Its height.</param>
        /// <param name="beside">Whether it stands beside the row before it.</param>
        /// <param name="change">Whether it is a life change, which belongs to the row before it.</param>
        public void AddToBody(double line, double height, bool beside, bool change = false)
        {
            if (Groups.Count > 0)
            {
                Groups[^1].Body.Add(line, height, beside, change);
            }
        }

        /// <summary>
        ///     Adds a horizontal extent to the innermost open frame, or to the diagram outside of them all.
        /// </summary>
        /// <param name="min">The left.</param>
        /// <param name="max">The right.</param>
        /// <param name="frameMin">The left as a group frame sees it (the drawn extent), or null for the same.</param>
        /// <param name="frameMax">The right as a group frame sees it (the drawn extent), or null for the same.</param>
        public void Extent(double min, double max, double? frameMin = null, double? frameMax = null)
        {
            if (Groups.Count > 0)
            {
                var frame = Groups[^1];
                frame.MinX = Math.Min(frame.MinX, frameMin ?? min);
                frame.MaxX = Math.Max(frame.MaxX, frameMax ?? max);
                return;
            }

            MinX = Math.Min(MinX, min);
            MaxX = Math.Max(MaxX, max);
        }
    }
}

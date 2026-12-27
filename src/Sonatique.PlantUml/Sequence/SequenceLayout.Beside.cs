// Portions derived from PlantUML (MIT); see NOTICES.md
namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The columns when rows stand side by side (what they need must not overlap), and when a group has a note over
///     several participants.
/// </content>
/// <remarks>
///     PlantUML pushes the row with the participant on the right past the end of the other one. It reads the end of a
///     message, and the frame of a group, once: while the columns are still moving, after every other constraint was
///     applied one time. So the order of the constraints counts here, and the frame of such a group is drawn as it was
///     read. That is why this runs PlantUML's own passes, and only for a diagram that needs them.
/// </remarks>
internal sealed partial class SequenceLayout
{
    /// <summary>Stands for the left edge of the diagram where a constraint names a participant.</summary>
    private const int Edge = -1;

    /// <summary>Stands for an x that does not move where a constraint names a participant.</summary>
    private const int Fixed = -2;

    /// <summary>The largest number of passes: PlantUML never ends where the columns do not come to rest long before.</summary>
    private const int MaxPasses = 1000;

    /// <summary>The work that a constraint between two rows counts for: each is kept, and read in every pass.</summary>
    private const int PushWork = 32;

    /// <summary>The left and the right of the group frames that were read before the columns came to rest.</summary>
    private readonly Dictionary<SequenceGroupStart, (double Left, double Right)> _frames = new(ReferenceEqualityComparer.Instance);

    /// <summary>How far the left edge of the diagram was pushed: PlantUML draws the dividers shorter by that.</summary>
    private double _edgeMoved;

    /// <summary>
    ///     Finds the rows and groups side by side that may overlap, outside every group (as in PlantUML, those inside a
    ///     group are not held apart).
    /// </summary>
    /// <returns>The event indexes of the left and of the right one, and of the later one of them.</returns>
    private List<(int Left, int Right, int Later)> FindBeside()
    {
        var pairs = new List<(int, int, int)>();
        var beside = new List<(int Index, int Participant)>();
        for (var i = 0; i < _info.Length; i = EndOf(i) + 1)
        {
            if (!_model.Events[i].WithPrevious)
            {
                beside.Clear();
            }

            var participant = AnchorOf(i);
            if (participant < 0)
            {
                continue;
            }

            foreach (var other in beside)
            {
                if (other.Participant != participant)
                {
                    Tick(PushWork);
                    pairs.Add(other.Participant < participant ? (other.Index, i, i) : (i, other.Index, i));
                }
            }

            beside.Add((i, participant));
        }

        return pairs;
    }

    /// <summary>
    ///     Finds the last event of a row (a message with the notes at it) or of a group.
    /// </summary>
    /// <param name="index">The event index of the first one.</param>
    /// <returns>The event index.</returns>
    private int EndOf(int index)
    {
        var depth = _model.Events[index] is SequenceGroupStart ? 1 : 0;
        while (index + 1 < _info.Length && (depth > 0 || _model.Events[index + 1] is SequenceNote { OnMessage: true }))
        {
            Tick();
            index++;
            depth += _model.Events[index] switch
            {
                SequenceGroupStart => 1,
                SequenceGroupEnd => -1,
                _ => 0,
            };
        }

        return index;
    }

    /// <summary>
    ///     Gets the participant that says which of two rows side by side is the left one: the sender, that of a note, or
    ///     the first such one in a group.
    /// </summary>
    /// <param name="index">The event index.</param>
    /// <returns>The index of the participant, or -1.</returns>
    private int AnchorOf(int index)
    {
        var end = _model.Events[index] is SequenceGroupStart ? EndOf(index) : index;
        for (; index <= end; index++)
        {
            Tick();
            switch (_model.Events[index])
            {
                case SequenceArrow message:
                    return message.Ends.From;
                case SequenceNote note:
                    return note.First;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Solves the horizontal constraints as PlantUML does, in passes over all of them.
    /// </summary>
    /// <param name="constraints">The constraints of the columns and of the events.</param>
    /// <param name="pairs">The rows side by side.</param>
    /// <returns>The x of every life line.</returns>
    /// <exception cref="PlantUmlException">Thrown when the rows cannot stand beside each other.</exception>
    private double[] SolveInPasses(List<Push> constraints, List<(int Left, int Right, int Later)> pairs)
    {
        // The left edge of the diagram moves too (a divider in a group pushes it): it is the last entry
        var x = new double[_columns.Length + 1];
        for (var i = 0; i < _columns.Length; i++)
        {
            x[i] = _starts[i] + (_columns[i].Width / 2);
        }

        // First the edges of the boxes, then the columns and the events
        var pushes = new List<Push> { new(0, Edge, _columns[0].Width / 2) };
        for (var b = 0; b < _model.Boxes.Count; b++)
        {
            var first = _model.Boxes[b].First;
            var before = first == 0 ? 0 : _columns[first - 1].Width / 2;
            pushes.Add(new Push(first, first - 1, before + (_columns[first].Width / 2) + BoxMargin + _boxMargins[b].Left));
        }

        pushes.AddRange(constraints);
        foreach (var push in pushes)
        {
            Tick();
            push.Apply(x);
        }

        foreach (var (left, right, later) in pairs)
        {
            var end = RightOf(left, x);
            foreach (var (to, other, at) in LeftOf(right))
            {
                Tick(PushWork);
                var push = end with { To = to, ToOther = other, Delta = end.Delta - at, Row = later };
                push.Apply(x);
                pushes.Add(push);
            }
        }

        var row = 0;
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            var moved = false;
            foreach (var push in pushes)
            {
                Tick();
                if (push.Apply(x))
                {
                    moved = true;
                    row = push.Row > 0 ? push.Row : row;
                }
            }

            if (!moved)
            {
                _edgeMoved = x[^1];
                foreach (var (start, frame) in _frames.ToArray())
                {
                    _frames[start] = (frame.Left - _edgeMoved, frame.Right - _edgeMoved);
                }

                return [.. x[..^1].Select(p => p - _edgeMoved)];
            }
        }

        throw new PlantUmlException(
            PlantUmlDiagnosticCodes.StatementUnsupported,
            "this cannot stand beside the row before it: each of them would push the other one to the right without end",
            _model.Events[row].Location,
            "remove the '&' before it");
    }

    /// <summary>
    ///     Gets how far a row or a group reaches to the right.
    /// </summary>
    /// <param name="index">Its event index.</param>
    /// <param name="x">The current x of every life line, then of the left edge.</param>
    /// <returns>A constraint from its right end.</returns>
    private Push RightOf(int index, double[] x)
    {
        var info = _info[index];
        switch (_model.Events[index])
        {
            case SequenceNote { Position: NotePosition.Left } note:
                return new Push(0, note.First, 0);
            case SequenceNote { Position: NotePosition.Right } note:
                return new Push(0, note.First, (LiveDelta * info.LevelFrom) + info.TextWidth);
            case SequenceNote note when note.First == note.Last:
                return new Push(0, note.First, info.TextWidth / 2);
            case SequenceNote note:
                var middle = (x[note.First] + x[note.Last]) / 2;
                return new Push(0, Fixed, Math.Max(middle + (WidthOver(note, info) / 2), x[note.Last] + (_columns[note.Last].Width / 2)));
            case SequenceArrow message:
                var reach = ReachOf(message, info);
                if (NoteAt(index, NotePosition.Right) is { } atRight)
                {
                    return new Push(0, reach.Last, reach.NoteRight + atRight.TextWidth);
                }

                return reach.First == reach.Last
                    ? new Push(0, reach.Last, reach.Right)
                    : new Push(0, Fixed, Math.Max(x[reach.Last] + reach.Right, x[reach.First] - reach.Left + info.TextWidth + MessageMargin));
            case SequenceGroupStart start:
                var edge = x[^1];
                if (!_frames.ContainsKey(start))
                {
                    // The groups in it are read with it
                    Tick(_columns.Length);
                    var state = new RowState(_columns.Length);
                    PlaceEvents([.. x[..^1].Select(p => p - edge)], state, index, EndOf(index) + 1);
                    foreach (var group in state.Items.OfType<PlacedGroup>())
                    {
                        _frames.TryAdd(group.Start, (group.X + edge, group.X + group.Width + edge));
                    }
                }

                return new Push(0, Fixed, _frames[start].Right + FrameOuterRight);
            default:
                throw new InvalidOperationException("only a row or a group stands beside another one");
        }
    }

    /// <summary>
    ///     Gets what moves when a row or a group moves to the right.
    /// </summary>
    /// <param name="index">Its event index.</param>
    /// <returns>Each point: the two participants that it is in the middle of (or twice the same), and its distance from it.</returns>
    private List<(int To, int Other, double At)> LeftOf(int index)
    {
        var points = new List<(int, int, double)>();
        var (end, margin, empty) = (EndOf(index), 0.0, false);
        for (; index <= end; index++)
        {
            Tick();
            var info = _info[index];
            switch (_model.Events[index])
            {
                case SequenceGroupStart:
                    margin += FrameMargin + FrameOuterLeft;
                    empty = true;
                    break;
                case SequenceGroupEnd:
                    if (empty)
                    {
                        points.Add((Edge, Edge, FrameMargin - margin));
                    }

                    margin -= FrameMargin + FrameOuterLeft;
                    empty = false;
                    break;
                case SequenceArrow message:
                    var reach = ReachOf(message, info);
                    var left = margin > 0 ? reach.DrawnLeft : reach.Left;
                    if (NoteAt(index, NotePosition.Left) is { } atLeft)
                    {
                        left += reach.NoteLeft - reach.Left + atLeft.TextWidth;
                    }

                    Add(reach.First, reach.First, -left);
                    break;
                case SequenceNote { OnMessage: false } note:
                    if (note.Position == NotePosition.Over && note.First != note.Last)
                    {
                        Add(note.First, note.Last, -WidthOver(note, info) / 2);
                        Add(note.First, note.First, -_columns[note.First].Width / 2);
                        break;
                    }

                    Add(note.First, note.First, note.Position switch
                    {
                        NotePosition.Left => -info.TextWidth,
                        NotePosition.Right => LiveDelta * info.LevelFrom,
                        _ => -info.TextWidth / 2,
                    });
                    break;
                case SequenceLifeEvent { Change.Participant: var p }:
                    Add(p, p, info.LevelFrom > 0 ? -LiveDelta : 0);
                    break;
                case SequenceDivider:
                    Add(Edge, Edge, 0);
                    break;
                case SequenceDelay:
                    Add(0, _columns.Length - 1, -(info.Text?.Width ?? 0) / 2);
                    break;
            }
        }

        return points;

        void Add(int to, int other, double at)
        {
            empty = false;
            points.Add((to, other, at - margin));
        }
    }

    /// <summary>
    ///     Gets the last note at a message on one side: PlantUML reads the room of that one only.
    /// </summary>
    /// <param name="index">The event index of the message.</param>
    /// <param name="side">The side.</param>
    /// <returns>Its measures, or null.</returns>
    private EventInfo? NoteAt(int index, NotePosition side)
    {
        EventInfo? found = null;
        for (index++; index < _info.Length && _model.Events[index] is SequenceNote { OnMessage: true } note; index++)
        {
            found = note.Position == side ? _info[index] : found;
        }

        return found;
    }

    /// <summary>
    ///     Gets the width of a note over several participants as it was before the columns moved.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="info">Its measures.</param>
    /// <returns>The width.</returns>
    private double WidthOver(SequenceNote note, EventInfo info) =>
        Math.Max(info.TextWidth, _starts[note.Last] + _columns[note.Last].Width - _starts[note.First]);

    /// <summary>
    ///     A constraint: a point is at least so far right of a participant (each of both may be the middle of two).
    /// </summary>
    /// <param name="To">The participant that is held away.</param>
    /// <param name="From">The participant that it is held away from, <see cref="Edge"/>, or <see cref="Fixed"/>.</param>
    /// <param name="Delta">The distance, or the x when that is fixed.</param>
    private readonly record struct Push(int To, int From, double Delta)
    {
        /// <summary>Gets the second participant when the middle of two is held away; else the same.</summary>
        public int ToOther { get; init; } = To;

        /// <summary>Gets the second participant when it is held away from the middle of two; else the same.</summary>
        public int FromOther { get; init; } = From;

        /// <summary>Gets the event index of the later one of two rows side by side, or 0.</summary>
        public int Row { get; init; }

        /// <summary>
        ///     Gets the least x that the constraint allows.
        /// </summary>
        /// <param name="x">The x of every life line, then of the left edge.</param>
        /// <returns>The x.</returns>
        public double Least(double[] x) => From == Fixed ? Delta : ((x[At(From, x)] + x[At(FromOther, x)]) / 2) + Delta;

        /// <summary>
        ///     Moves what is held away when it is too far left.
        /// </summary>
        /// <param name="x">The x of every life line, then of the left edge.</param>
        /// <returns>Whether it moved.</returns>
        public bool Apply(double[] x)
        {
            var (to, other) = (At(To, x), At(ToOther, x));
            var missing = Least(x) - ((x[to] + x[other]) / 2);
            if (missing <= 1e-6)
            {
                return false;
            }

            // (as in PlantUML, both participants move by the half, so the middle of two is there only after some passes)
            x[to] += missing / 2;
            x[other] += missing / 2;
            return true;
        }

        /// <summary>
        ///     Gets the entry of a participant or of the left edge.
        /// </summary>
        /// <param name="participant">The participant, or <see cref="Edge"/>.</param>
        /// <param name="x">The x of every life line, then of the left edge.</param>
        /// <returns>The index.</returns>
        private static int At(int participant, double[] x) => participant < 0 ? x.Length - 1 : participant;
    }
}

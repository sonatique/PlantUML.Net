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
        while (index + 1 < _info.Length && (depth > 0 || _model.Events[index + 1] is SequenceNote { OnMessage: true } or SequenceNote { IsMerged: true }))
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
    ///     the first such one in a group. (As in PlantUML, a reference and a note across all participants say nothing.)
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
                case SequenceNote { OnMessage: false, IsAcross: false } note:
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

        var pushes = constraints.ToList();
        foreach (var push in pushes)
        {
            Tick();
            push.Apply(x);
            if (push.Reference is { } reference)
            {
                _info[reference].Offset = x[push.To];
            }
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
            case SequenceNote when info.IsMerged:
                var right = double.NegativeInfinity;
                for (var (i, end) = (index, EndOf(index)); i <= end; i++)
                {
                    var merged = (SequenceNote)_model.Events[i];
                    right = Math.Max(right, ((x[merged.First] + x[merged.Last]) / 2) + SpanOf(merged, _info[i]).Right);
                }

                return new Push(0, Fixed, right);
            case SequenceNote { IsSeveral: false } note:
                return new Push(0, note.First, SpanOf(note, info).Right);
            case SequenceNote note:
                var middle = (x[note.First] + x[note.Last]) / 2;
                return new Push(0, Fixed, Math.Max(middle + (WidthOver(note, info) / 2), x[note.Last] + (_columns[note.Last].Width / 2)));
            case SequenceArrow message:
                // (a note on the left does not change where the row ends, and one on the right of a loop stands beside the
                // widest of the notes above and below it)
                var reach = ReachOf(message, info);
                var (last, isStacked) = NotesButLeft(index);
                return (reach.First == reach.Last ? !isStacked : last == NotePosition.Right)
                    ? new Push(0, reach.Last, RowOf(index, 0, 0).Right)
                    : new Push(0, Fixed, RowOf(index, x[reach.First], x[reach.Last]).Right);
            case SequenceGroupStart start:
                var edge = x[^1];
                if (!_frames.ContainsKey(start))
                {
                    // The groups in it are read with it
                    Tick(_columns.Length);
                    var state = new RowState(_columns.Length) { EarlyEdge = edge };
                    PlaceEvents([.. x[..^1].Select(p => p - edge)], state, index, EndOf(index) + 1);
                    foreach (var group in state.Items.OfType<PlacedGroup>())
                    {
                        _frames.TryAdd(group.Start, (group.X + edge, group.X + group.Width + edge));
                    }
                }

                return new Push(0, Fixed, _frames[start].Right + FrameOuterRight + info.Notes.Right);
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
        var starts = new Stack<double>();
        for (; index <= end; index++)
        {
            Tick();
            var info = _info[index];
            switch (_model.Events[index])
            {
                case SequenceGroupStart:
                    starts.Push(margin);
                    margin += FrameMargin + FrameOuterLeft + info.Notes.Left;
                    empty = true;
                    break;
                case SequenceGroupEnd:
                    if (empty)
                    {
                        points.Add((Edge, Edge, FrameMargin - margin));
                    }

                    margin = starts.Pop();
                    empty = false;
                    break;
                case SequenceArrow message:
                    var first = ReachOf(message, info).First;
                    var row = RowOf(index, 0, 0);
                    Add(first, first, margin > 0 ? row.DrawnLeft : row.Left);
                    break;
                case SequenceReference reference:
                    Add(reference.First, reference.First, -(_columns[reference.First].Width / 2) - info.Notes.Left);
                    break;
                case SequenceNote { OnMessage: false } note:
                    Add(note.First, note.Last, SpanOf(note, info).Left);
                    if (note.IsSeveral && !info.IsMerged)
                    {
                        Add(note.First, note.First, -_columns[note.First].Width / 2);
                    }

                    break;
                case SequenceLifeEvent { Change.Participant: var p }:
                    Add(p, p, info.LevelFrom > 0 ? -LiveDelta : 0);
                    break;
                case SequenceDivider or SequencePageBreak:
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
    ///     Reads the notes at a message that are not on its left.
    /// </summary>
    /// <param name="index">The event index of the message.</param>
    /// <returns>The place of the last one, or null without such a note, and whether one stands above or below the message.</returns>
    private (NotePosition? Last, bool IsStacked) NotesButLeft(int index)
    {
        var (last, isStacked) = ((NotePosition?)null, false);
        for (var end = EndOfNotes(index); end > index; end--)
        {
            var position = ((SequenceNote)_model.Events[end]).Position;
            last ??= position == NotePosition.Left ? null : position;
            isStacked |= position is NotePosition.Top or NotePosition.Bottom;
        }

        return (last, isStacked);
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

        /// <summary>Gets the event index of a reference that only notes where its participant is by now, or null.</summary>
        public int? Reference { get; init; }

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

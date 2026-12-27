// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The life of the participants: the activation bars, the crosses, and the parts of the life lines.
/// </content>
/// <remarks>
///     As in PlantUML, every message and every life change of a participant is a step: a y and the activation level from
///     there on. A bar goes from the first step at its level to the first step below it, so where the steps lie decides
///     everything: a change right after a message is at its arrow, and any other one at the top of the next row.
/// </remarks>
internal sealed partial class SequenceLayout
{
    /// <summary>The work of one drawn part of a bar or of a life line: it bounds how many parts a diagram has.</summary>
    internal const long PartWork = 500;

    /// <summary>
    ///     Finds out what the life changes right after a message do to one of its ends.
    /// </summary>
    /// <param name="index">The event index of the message.</param>
    /// <param name="participant">The participant.</param>
    /// <param name="level">Its activation level before the message.</param>
    /// <returns>The changes.</returns>
    private Ahead LookAhead(int index, int participant, int level)
    {
        var ahead = new Ahead(level, level, null, false, false, false);
        var (near, own, opened, closed, colored) = (true, true, false, false, true);
        for (var i = index + 1; i < _model.Events.Count && _model.Events[i] is not SequenceArrow { WithPrevious: false } && (near || own); i++)
        {
            Tick();
            if (_model.Events[i] is SequenceArrow)
            {
                // The changes at the messages beside this one are at its arrow too
                own = colored = false;
                continue;
            }

            if (_model.Events[i] is not SequenceLifeEvent life)
            {
                // Changes below something else than a note are not at the arrow
                near &= _model.Events[i] is SequenceNote;
                continue;
            }

            colored &= life.AtMessage;
            if (life.Change.Participant != participant || !life.AtMessage)
            {
                continue;
            }

            var opens = life.Change.Action == LifeAction.Activate;
            ahead = ahead with { Opens = ahead.Opens || (own && opens), Closes = ahead.Closes || (own && life.Change.Action == LifeAction.Deactivate) };
            if (!near)
            {
                continue;
            }

            // Of both kinds of change only the first one happens at the arrow; the arrow meets every bar that opens
            opened |= opens;
            closed |= !opens;
            ahead = ahead with
            {
                Open = ahead.Open + (opens ? 1 : 0),
                After = (opened, closed) switch
                {
                    (true, true) => ahead.After,
                    (true, false) => ahead.After + 1,
                    _ => Math.Max(0, ahead.After - 1),
                },
                Fill = opens && colored && ahead.Open == level ? life.Change.Fill : ahead.Fill,
                Destroyed = ahead.Destroyed || (own && life.Change.Action == LifeAction.Destroy),
            };
        }

        return ahead;
    }

    /// <summary>
    ///     Gets the level of the bars that a note right of a participant starts at: the bars that open right after it at
    ///     the message above it count.
    /// </summary>
    /// <param name="index">The event index of the note.</param>
    /// <param name="participant">The participant.</param>
    /// <param name="level">Its activation level before the note.</param>
    /// <returns>The level.</returns>
    private int LevelBeside(int index, int participant, int level)
    {
        for (var i = index + 1; i < _model.Events.Count && _model.Events[i] is SequenceLifeEvent or SequenceNote; i++)
        {
            Tick();
            if (_model.Events[i] is SequenceLifeEvent { AtMessage: true, Change: { Action: LifeAction.Activate } change } && change.Participant == participant)
            {
                level++;
            }
        }

        return level;
    }

    /// <summary>
    ///     Adds the steps of a placed message at both its ends.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="top">The top of its row.</param>
    /// <param name="y">The y of the life changes at it.</param>
    /// <param name="silent">Whether it stands beside another message, which has the step.</param>
    /// <param name="state">The row state.</param>
    private static void AddSteps(SequenceArrow message, EventInfo info, double top, double y, bool silent, RowState state)
    {
        var (from, to) = message.Ends;
        if (to != from)
        {
            AddStep(from, info.AheadFrom);
            AddStep(to, info.AheadTo);
        }
        else if (message is SequenceBorderMessage || info.AheadTo is not { Opens: false, Closes: false, Destroyed: false })
        {
            // (as in PlantUML, a loop where no bar starts or ends has no step)
            AddStep(to, info.AheadTo);
        }

        if (message is SequenceMessage { Creates: true })
        {
            state.Lives[to].Turn(top, true);
        }

        void AddStep(int participant, Ahead ahead)
        {
            // (as in PlantUML, a creation belongs to the message after it, and with that to the row it stands in)
            var steps = state.Lives[participant].Steps;
            for (var i = steps.Count - 1; silent && i >= 0 && steps[i].Action is { } action; i--)
            {
                steps[i] = steps[i] with { AtMessage = steps[i].AtMessage || action == LifeAction.Create };
            }

            // (as in PlantUML, a life line ends at a border message without a cross)
            steps.Add(new Step(y, ahead.After, null, state.Row, state.LastMessage, true, ahead.Fill, ahead.Destroyed && message is SequenceMessage, state.Items.Count)
            {
                Silent = silent,
            });
        }
    }

    /// <summary>
    ///     Adds the step of a life change, and the row of a cross that belongs to no message.
    /// </summary>
    /// <param name="life">The life change.</param>
    /// <param name="info">Its measures.</param>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    private static void PlaceLifeEvent(SequenceLifeEvent life, EventInfo info, double[] positions, RowState state)
    {
        var change = life.Change;
        var target = state.Lives[change.Participant];
        var fill = change.Action == LifeAction.Activate ? change.Fill : null;
        target.Steps.Add(new Step(state.Y, info.LevelFrom, change.Action, state.Row, state.LastMessage, life.AtMessage, fill, false, state.Items.Count));
        state.Top = state.Y;
        if (change.Action == LifeAction.Destroy)
        {
            target.Turn(state.Y, false);
            if (!life.AtMessage)
            {
                state.Items.Add(new PlacedDestroy(positions[change.Participant], state.Y + (DestroyRow / 2)));
                state.Y += DestroyRow;
            }
        }

        state.AddToBody(0, state.Y - state.Top, false, true);
    }

    /// <summary>
    ///     Builds the bars, the crosses, and the life lines from the steps.
    /// </summary>
    /// <param name="positions">The x of every life line.</param>
    /// <param name="state">The row state.</param>
    /// <param name="start">The y where the life lines start.</param>
    /// <param name="end">The y where the life lines end.</param>
    /// <returns>The parts of the life lines.</returns>
    private List<PlacedLifeline> FinishLives(double[] positions, RowState state, double start, double end)
    {
        var lines = new List<PlacedLifeline>();
        var crosses = new List<(int Index, PlacedDestroy Cross)>();
        for (var p = 0; p < positions.Length; p++)
        {
            var life = state.Lives[p];
            BuildBars(p, life, positions[p], end, state, crosses);

            // A participant may be created and destroyed several times
            double? since = life.CreatedY is null ? start : null;
            foreach (var (y, alive) in life.Turns.Append(new(end, false)))
            {
                if (alive)
                {
                    since ??= y;
                }
                else if (since is { } top)
                {
                    AddLifeline(_model.Participants[p].Code, positions[p], top, y, state.Delays, lines);
                    since = null;
                }
            }
        }

        // A cross is drawn right after its message
        foreach (var (index, cross) in Enumerable.Reverse(crosses.OrderBy(c => c.Index)))
        {
            state.Items.Insert(index, cross);
        }

        return lines;
    }

    /// <summary>
    ///     Builds the bars and the crosses of a participant.
    /// </summary>
    /// <param name="p">The participant.</param>
    /// <param name="life">Its life.</param>
    /// <param name="x">The x of its life line.</param>
    /// <param name="end">The y where the life lines end.</param>
    /// <param name="state">The row state.</param>
    /// <param name="crosses">The crosses, each with the index of the placed event that it is drawn before.</param>
    private void BuildBars(int p, Life life, double x, double end, RowState state, List<(int Index, PlacedDestroy Cross)> crosses)
    {
        var open = new Stack<(int Level, double Y, Rgba32? Fill)>();
        var (last, position, row) = (double.NegativeInfinity, 0.0, -1);
        var (message, opened, closed) = (-1, false, false);
        MoveClosings(life.Steps);
        foreach (var step in life.Steps)
        {
            Tick();
            var y = step.Y;
            if (step.Action is { } action && step.Row == row && step.Message >= 0)
            {
                if (step.Message != message)
                {
                    (message, opened, closed) = (step.Message, false, false);
                }

                // Of the bars that open and close at one message only the first kind is at the arrow
                var (opens, closes) = (action == LifeAction.Activate, action == LifeAction.Deactivate);
                if (step.AtMessage && !(opens && closed) && !(closes && opened))
                {
                    y = position;
                }

                opened |= opens;
                closed |= closes;
            }

            (position, row) = (y, step.Row);
            if (step.Silent)
            {
                continue;
            }

            y = Math.Max(y, life.CreatedY ?? y);
            if (y < last)
            {
                continue;
            }

            last = y;
            while (open.TryPeek(out var bar) && bar.Level > step.Level)
            {
                open.Pop();
                AddBar(_model.Participants[p].Code, x + (LiveDelta * (bar.Level - 2)), bar.Y, y, bar.Fill, state);
                if (step is { Destroyed: true, Level: > 0 })
                {
                    crosses.Add((step.Index, new PlacedDestroy(x + (LiveDelta * (bar.Level - 1)), y)));
                }
            }

            if (step is { Destroyed: true, Level: 0 })
            {
                crosses.Add((step.Index, new PlacedDestroy(x, y)));
            }

            if (step.Level > 0 && (!open.TryPeek(out var top) || top.Level < step.Level))
            {
                open.Push((step.Level, y, step.Fill));
            }
        }

        // (beside a taller row the last step can be below the end of the life lines; as in PlantUML, the bars go on to it)
        while (open.TryPop(out var bar))
        {
            AddBar(_model.Participants[p].Code, x + (LiveDelta * (bar.Level - 2)), bar.Y, Math.Max(end, last), bar.Fill, state);
        }
    }

    /// <summary>
    ///     Moves the end of a bar 5 pixels down where something else happens to the participant at the same y.
    /// </summary>
    /// <remarks>
    ///     PlantUML goes over the rows three times, and once more to measure what stands in a main frame. It asks each time
    ///     whether the y is taken, also by the bar's own end of the time before: which of several ends at one y move
    ///     follows from that.
    /// </remarks>
    /// <param name="steps">The steps of the participant.</param>
    private void MoveClosings(List<Step> steps)
    {
        if (steps.TrueForAll(s => s.Action != LifeAction.Deactivate))
        {
            return;
        }

        var tops = steps.ConvertAll(s => s.Y);
        var taken = new Dictionary<double, int>();
        var passes = _model.Page.MainFrame is null ? 3 : 4;
        for (var pass = 0; pass < passes; pass++)
        {
            for (var i = 0; i < steps.Count; i++)
            {
                Tick();
                var top = tops[i];
                var y = top + (steps[i].Action == LifeAction.Deactivate && taken.GetValueOrDefault(top) > 0 ? 5 : 0);
                if (pass > 0)
                {
                    taken[steps[i].Y]--;
                }

                taken[y] = taken.GetValueOrDefault(y) + 1;
                steps[i] = steps[i] with { Y = y };
            }
        }
    }

    /// <summary>
    ///     Adds a bar, cut where a delay is.
    /// </summary>
    /// <param name="code">The participant code.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y1">The top.</param>
    /// <param name="y2">The bottom.</param>
    /// <param name="fill">The fill, or null for the theme's.</param>
    /// <param name="state">The row state.</param>
    private void AddBar(string code, double x, double y1, double y2, Rgba32? fill, RowState state)
    {
        const double Near = 0.001;
        var first = state.Activations.Count;
        var (y, above) = (y1, y1);
        for (var i = FirstDelay(state.Delays, y1 - Near); i < state.Delays.Count && state.Delays[i].Top <= y2; i++)
        {
            Tick();
            var (top, bottom) = state.Delays[i];
            if (Math.Abs(top - y) < Near)
            {
                y = bottom;
            }
            else if (top > y && bottom <= y2)
            {
                AddPart(top);
                y = bottom;
            }

            // (the end of the last delay that is not below the bar)
            above = y - y2 < Near ? y : above;
        }

        if (y < y2)
        {
            AddPart(y2);
        }
        else if (above > y1)
        {
            // (a bar that ends with a delay goes on below it, also when another delay comes next)
            y = above;
            AddPart(y + 5);
        }

        // The ends at a delay are open
        for (var i = first; i < state.Activations.Count; i++)
        {
            state.Activations[i] = state.Activations[i] with { OpenTop = i > first, OpenBottom = i < state.Activations.Count - 1 };
        }

        void AddPart(double bottom)
        {
            Tick(PartWork);
            state.Activations.Add(new PlacedActivation(code, x, y, bottom, fill));
        }
    }

    /// <summary>
    ///     Adds the parts of a life line: dashed, and dotted in the delays.
    /// </summary>
    /// <param name="code">The participant code.</param>
    /// <param name="x">The x.</param>
    /// <param name="start">The top.</param>
    /// <param name="end">The bottom.</param>
    /// <param name="delays">The delays.</param>
    /// <param name="lines">The parts.</param>
    private void AddLifeline(string code, double x, double start, double end, List<(double Top, double Bottom)> delays, List<PlacedLifeline> lines)
    {
        var y = start;
        for (var i = FirstDelay(delays, start); i < delays.Count && delays[i].Bottom <= end; i++)
        {
            var (top, bottom) = delays[i];
            AddPart(top, false);
            AddPart(bottom, true);
        }

        AddPart(end, false);

        void AddPart(double bottom, bool delay)
        {
            if (bottom > y)
            {
                Tick(PartWork);
                lines.Add(new PlacedLifeline(code, x, y, bottom, delay));
                y = bottom;
            }
        }
    }

    /// <summary>
    ///     Finds the first delay that starts at a y or below it.
    /// </summary>
    /// <param name="delays">The delays from top to bottom.</param>
    /// <param name="y">The y.</param>
    /// <returns>Its index, or their number.</returns>
    private static int FirstDelay(List<(double Top, double Bottom)> delays, double y)
    {
        var (low, high) = (0, delays.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            (low, high) = delays[middle].Top < y ? (middle + 1, high) : (low, middle);
        }

        return low;
    }

    /// <summary>
    ///     What the life changes right after a message do to one of its ends.
    /// </summary>
    /// <param name="Open">The level with every bar that opens there: the arrow meets the innermost one.</param>
    /// <param name="After">The level from the arrow on.</param>
    /// <param name="Fill">The fill of the first bar that opens there, or null for the theme's.</param>
    /// <param name="Opens">Whether a bar opens before the next message.</param>
    /// <param name="Closes">Whether a bar closes before the next message.</param>
    /// <param name="Destroyed">Whether the life line ends there.</param>
    private readonly record struct Ahead(int Open, int After, Rgba32? Fill, bool Opens, bool Closes, bool Destroyed);

    /// <summary>
    ///     A step of a participant: from a y on, it has an activation level.
    /// </summary>
    /// <param name="Y">The y: of the arrow for a message, else the top of the next row.</param>
    /// <param name="Level">The level.</param>
    /// <param name="Action">The life change, or null for a message.</param>
    /// <param name="Row">The number of the row it stands in or after.</param>
    /// <param name="Message">The event index of the last message, or -1 when there is none or a note came after it.</param>
    /// <param name="AtMessage">Whether that message touches the participant.</param>
    /// <param name="Fill">The fill of a bar that starts there, or null for the theme's.</param>
    /// <param name="Destroyed">Whether a cross is drawn there.</param>
    /// <param name="Index">The number of events placed before it.</param>
    private readonly record struct Step(double Y, int Level, LifeAction? Action, int Row, int Message, bool AtMessage, Rgba32? Fill, bool Destroyed, int Index)
    {
        /// <summary>
        ///     Gets a value indicating whether it only gives its y to the changes after it, as a message beside another one
        ///     does in PlantUML.
        /// </summary>
        public bool Silent { get; init; }
    }

    /// <summary>
    ///     The life of a participant while the rows are placed.
    /// </summary>
    private sealed class Life
    {
        /// <summary>Gets the steps.</summary>
        public List<Step> Steps { get; } = [];

        /// <summary>Gets where the life line starts (true) and ends (false); of several at one y only the last counts.</summary>
        public SortedDictionary<double, bool> Turns { get; } = [];

        /// <summary>Gets the y where the participant is created first, or null.</summary>
        public double? CreatedY { get; private set; }

        /// <summary>
        ///     Starts or ends the life line.
        /// </summary>
        /// <param name="y">The y.</param>
        /// <param name="alive">Whether it starts.</param>
        public void Turn(double y, bool alive)
        {
            Turns[y] = alive;
            CreatedY = alive ? Math.Min(y, CreatedY ?? y) : CreatedY;
        }
    }
}

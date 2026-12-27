// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.State;

/// <summary>
///     Reads the statements of a state diagram into a <see cref="StateModel"/>.
/// </summary>
/// <remarks>
///     <para>
///         The parser reads PlantUML's state diagram statements one by one, by their leading keywords and with the
///         shared Svek readers, without regular expressions, as PlantUML's <c>StateDiagramFactory</c> does: states
///         (<c>state X</c>, <c>state "Long name" as X</c>, with stereotypes, colors, and a description after a colon),
///         descriptions (<c>X : text</c>), transitions (<c>A --&gt; B : label</c>, with lengths, direction hints, and
///         styles in brackets), the start and end pseudo-states <c>[*]</c> of the current composite state, the history
///         pseudo-states <c>[H]</c>, <c>[H*]</c>, <c>X[H]</c>, and <c>X[H*]</c>, the stereotypes that make a state a
///         choice, a fork, a join, a junction, an end, or a history, those of the points and pins on the border of a
///         composite state and of a received signal, bars as the end of a transition (<c>==Sync==</c>), composite states
///         (<c>state X {</c> ... <c>}</c>), concurrent regions (<c>--</c> and <c>||</c>) in them and at the top, frames
///         (<c>frame F {</c>), notes, <c>hide empty description</c>, <c>hide</c>, <c>show</c>, <c>remove</c> and
///         <c>restore</c>, and the tags they find states by, page texts, the direction, <c>scale</c>, and
///         <c>skinparam</c>.
///     </para>
///     <para>
///         Names are resolved as PlantUML resolves them (see <see cref="NameTree{T}.Find"/>): a name that only one
///         state has is that state, wherever it is; another one is a state in the current composite state, whose id is
///         the composite's id and the name joined with a dot (<c>Active.Online</c>). A name of several parts
///         (<c>Active.Online</c>, or with another separator after <c>set separator</c>) also makes the composite states
///         around it. As in PlantUML, which reads the text three times, the names of the transitions are looked up
///         after all declarations, and the names of the states with a note after that. A transition between two
///         concurrent regions is a located <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>, as PlantUML refuses it.
///         A statement PlantUML accepts but this version does not draw (a cross or a circle at an end of a transition, a
///         text that its symbol does not show, ...) is refused as
///         <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>. The elements and notes, the
///         transitions, the label lengths, and the nesting of composite states are bounded by
///         <see cref="PlantUmlLimits"/> (<see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>).
///     </para>
///     <para>
///         An instance reads one diagram on one thread; <see cref="Parse"/> is thread-safe.
///     </para>
/// </remarks>
internal sealed partial class StateParser
{
    /// <summary>The statements of the diagram.</summary>
    private readonly IReadOnlyList<SourceStatement> _statements;

    /// <summary>The limits of the call.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>The skin parameters in order.</summary>
    private readonly List<SkinParamEntry> _skin = [];

    /// <summary>The states and pseudo-states in order of creation.</summary>
    private readonly List<StateElement> _elements = [];

    /// <summary>The names of the states, the pseudo-states and the floating notes.</summary>
    private readonly NameTree<StateNode> _names;

    /// <summary>The regions after a concurrent separator, by their places.</summary>
    private readonly Dictionary<NamePlace<StateNode>, StateRegion> _concurrentRegions = [];

    /// <summary>
    ///     What is left to do for the transitions and the notes on them once all declarations are read, each with its
    ///     <see cref="_position"/>. The declarations are read again among them (see <see cref="ReadEachTime"/>).
    /// </summary>
    private readonly List<(int Position, Action Read)> _readAfterDeclarations = [];

    /// <summary>What is left to do for the notes on states once all transitions are read.</summary>
    private readonly List<(int Position, Action Read)> _readAfterTransitions = [];

    /// <summary>Where the text names each node first (see <see cref="_position"/>).</summary>
    private readonly Dictionary<StateNode, int> _firstUses = [];

    /// <summary>The notes in order.</summary>
    private readonly List<StateNote> _notes = [];

    /// <summary>The transitions in order.</summary>
    private readonly List<StateTransition> _transitions = [];

    /// <summary>The place of the current region at the top of the diagram.</summary>
    private NamePlace<StateNode> _top;

    /// <summary>The regions after a concurrent separator in order, each with the <see cref="_position"/> of the separator.</summary>
    private readonly List<(NamePlace<StateNode> Place, StateRegion Region, PlantUmlLocation Location, int Position)> _separated = [];

    /// <summary>The number of regions at the top of the diagram after a separator.</summary>
    private int _topRegionCount;

    /// <summary>The composite states whose blocks are open, innermost last, each with the place of its current region.</summary>
    private readonly List<(StateElement Composite, NamePlace<StateNode> Place, PlantUmlLocation Location)> _open = [];

    /// <summary>The statements that hide and remove states.</summary>
    private readonly SvekVisibility _visibility = new();

    /// <summary>
    ///     The position of what is being read: twice the index of its statement, and one more for the second end of a
    ///     transition.
    /// </summary>
    private int _position;

    /// <summary>Whether the text was read to its end once, and the transitions or the notes are read now.</summary>
    private bool _isReadAgain;

    /// <summary>The page texts and the size read so far.</summary>
    private readonly CommonStatements _common;

    /// <summary>The rank direction.</summary>
    private SvekRankDir _rankDir;

    /// <summary>Whether states without descriptions are drawn without their line.</summary>
    private bool _hideEmptyDescription;

    /// <summary>The state that a statement without a block declared last, or the note attached after it (the target of a note without <c>of</c>), or null.</summary>
    private StateNode? _lastNode;

    /// <summary>The transition between two states read last (the target of <c>note on link</c>), or null.</summary>
    private StateTransition? _lastTransition;

    /// <summary>The number of concurrent regions created (PlantUML numbers them across the diagram).</summary>
    private int _concurrentCount;

    /// <summary>The number of notes without an alias created.</summary>
    private int _noteCount;

    /// <summary>
    ///     Initializes a parser.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="limits">The limits.</param>
    private StateParser(IReadOnlyList<SourceStatement> statements, PlantUmlLimits limits)
    {
        _statements = statements;
        _limits = limits;
        _names = new NameTree<StateNode>(NameSeparator.Dot, limits);
        _top = _names.Root;
        _common = new CommonStatements(limits);
    }

    /// <summary>
    ///     Gets the place of the region that receives the elements being read: the last region of the innermost open
    ///     composite state, or of the diagram.
    /// </summary>
    private NamePlace<StateNode> CurrentPlace => _open.Count == 0 ? _top : _open[^1].Place;

    /// <summary>
    ///     Gets the region that receives the elements being read, or null for the first one of the diagram.
    /// </summary>
    private StateRegion? CurrentRegion => _concurrentRegions.GetValueOrDefault(CurrentPlace) ?? (CurrentPlace.Data as StateElement)?.Regions[0];

    /// <summary>
    ///     Reads a state diagram.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="detected">The detected type.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a statement is not valid or not drawn, or a limit is exceeded.</exception>
    public static StateModel Parse(PreprocessedSource source, DetectedDiagram detected, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(limits);
        var parser = new StateParser(source.Block.Statements, limits);
        parser._skin.AddRange(source.Settings);
        parser.ReadAll(cancellationToken);
        return parser.Build(detected.Location);
    }

    /// <summary>
    ///     Reads every statement, checks that every composite state is closed, and then finds the ends of the transitions
    ///     and the states with a note.
    /// </summary>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    private void ReadAll(CancellationToken cancellationToken)
    {
        var i = 0;
        while (i < _statements.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_statements[i].Text.Length > 0)
            {
                _position = 2 * i;
                i = ReadStatement(i);
            }

            i++;
        }

        if (_open.Count > 0)
        {
            var (composite, _, location) = _open[^1];
            throw Error($"the {Called(composite)} is not closed", location, "close it with '}'");
        }

        _isReadAgain = true;
        foreach (var reading in new[] { _readAfterDeclarations, _readAfterTransitions })
        {
            _lastNode = null;
            _top = _names.Root;
            foreach (var (position, read) in reading)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _position = position;
                read();
            }
        }
    }

    /// <summary>
    ///     Reads a statement that declares a state or closes a block, now and again among the transitions and among the
    ///     notes. PlantUML reads the text three times: a declaration takes a state of its name elsewhere only while there
    ///     is no second one, and a later statement can make one.
    /// </summary>
    /// <param name="read">What reads the statement.</param>
    /// <param name="statement">The statement.</param>
    private void ReadEachTime(Action<SourceStatement> read, SourceStatement statement)
    {
        read(statement);
        ReadAgain(() => read(statement));
    }

    /// <summary>
    ///     Leaves something to do both among the transitions and among the notes (see <see cref="ReadEachTime"/>).
    /// </summary>
    /// <param name="read">What is to do.</param>
    private void ReadAgain(Action read)
    {
        _readAfterDeclarations.Add((_position, read));
        _readAfterTransitions.Add((_position, read));
    }

    /// <summary>
    ///     Builds the model, in the order of the text: checks the transitions between concurrent regions, and applies the
    ///     skin parameters.
    /// </summary>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown when a transition leaves a concurrent region.</exception>
    private StateModel Build(PlantUmlLocation keywordLocation)
    {
        CheckConcurrentTransitions();
        FillEmptyRegions();
        SetSymbols();

        var (nodeSep, rankSep) = SvekSyntax.ReadLayoutSettings(_skin);
        var theme = SkinParams.Apply(SkinTheme.Description, _skin, graph: true);
        var elements = _elements.OrderBy(e => _firstUses[e]).ToList();
        var notes = _notes.OrderBy(n => _firstUses[n]).ToList();
        return new StateModel(elements, notes, _transitions, _common.Page, theme, keywordLocation)
        {
            RankDir = _rankDir,
            NodeSep = nodeSep,
            RankSep = rankSep,
            LineType = SvekSyntax.ReadLineType(_skin),
            Scale = _common.Scale,
            HideEmptyDescription = _hideEmptyDescription,
            Visibility = _visibility,
        };
    }

    /// <summary>
    ///     Gives each region after a separator without elements a composite state without a name and members, as PlantUML
    ///     draws it. (The part before the first separator has no box there.)
    /// </summary>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many states then.</exception>
    private void FillEmptyRegions()
    {
        var filled = _elements.Concat<StateNode>(_notes).Select(n => n.Region).ToHashSet();
        foreach (var (place, region, location, position) in _separated.Where(r => !filled.Contains(r.Region)))
        {
            CountNode(location);
            var empty = new StateElement(place.Id, " ", StateKind.State, location) { Region = region };
            empty.Regions.Add(new StateRegion(empty, 0));
            _elements.Add(empty);
            _firstUses[empty] = position;
        }
    }

    /// <summary>
    ///     Makes each state with the stereotype of a point, a pin or a signal that symbol: the last declaration without a
    ///     block gives the stereotype, and a composite state stays one. Then refuses a text that a symbol does not show,
    ///     which PlantUML leaves out.
    /// </summary>
    /// <exception cref="PlantUmlException">Thrown when a symbol has a text that is not drawn.</exception>
    private void SetSymbols()
    {
        foreach (var element in _elements)
        {
            if (element is { Kind: StateKind.State, IsComposite: false, Stereotypes: [var stereotype] })
            {
                element.Kind = SymbolOf(stereotype) ?? StateKind.State;
            }

            if (element.Kind != StateKind.State && ((element.ShowsName ? null : element.DisplayLocation) ?? element.DescriptionLocation) is { } lost)
            {
                var symbol = element.Kind == StateKind.ForkJoin ? "fork or join" : Regex.Replace(element.Kind.ToString(), "(?<!^)(?=[A-Z])", " ").ToLowerInvariant();
                throw Unsupported($"the text of the {symbol} '{Shorten(element.Id)}' is not drawn; this symbol shows {(element.ShowsName ? "only its name" : "no text")}", lost);
            }
        }
    }

    /// <summary>
    ///     Refuses a transition between two concurrent regions (PlantUML's <c>checkFinalError</c>) and a note on a state of
    ///     another region. A transition may leave the first region of a composite state, which is then drawn as one box
    ///     (see <see cref="StateModel.Lower"/>).
    /// </summary>
    /// <exception cref="PlantUmlException">Thrown when a transition or a note leaves a concurrent region.</exception>
    private void CheckConcurrentTransitions()
    {
        static StateRegion? ConcurrentRegionOf(StateNode node)
        {
            for (var region = node.Region; region is not null; region = region.Owner?.Region)
            {
                if (region.IsConcurrent)
                {
                    return region;
                }
            }

            return null;
        }

        if (_notes.Find(n => n.Target is { } target && !ReferenceEquals(ConcurrentRegionOf(n), ConcurrentRegionOf(target))) is { } note)
        {
            throw Error($"the note and '{NameOf(note.Target!)}' are in different concurrent regions", note.Location, "write the note in the region of the state it is on");
        }

        foreach (var transition in _transitions)
        {
            var (from, to) = (transition.From, transition.To);
            if (!ReferenceEquals(ConcurrentRegionOf(from), ConcurrentRegionOf(to)))
            {
                throw Error(
                    $"'{NameOf(from)}' and '{NameOf(to)}' are in different concurrent regions; a transition cannot leave a concurrent region",
                    transition.Location,
                    "link the states of one region only, or link the composite state itself");
            }
        }
    }

    /// <summary>
    ///     Gets the name of a state for a reason: as it is drawn, or for a pseudo-state as it is written, and at most 60
    ///     characters of it.
    /// </summary>
    /// <param name="node">The state.</param>
    /// <returns>The name.</returns>
    private static string NameOf(StateNode node) => node switch
    {
        StateElement { Display.Length: > 0 } element => Shorten(element.Display),
        StateElement { Kind: StateKind.Start or StateKind.End } => "[*]",
        StateElement { Kind: StateKind.History } => "[H]",
        StateElement { Kind: StateKind.DeepHistory } => "[H*]",
        StateNote note => Shorten(note.Text.ReplaceLineEndings(" ")),
        _ => Shorten(node.Id),
    };

    /// <summary>
    ///     Gets what a composite state is called in a reason.
    /// </summary>
    /// <param name="element">The composite state or the frame.</param>
    /// <returns>The kind and the name.</returns>
    private static string Called(StateElement element) => $"{(element.IsFrame ? "frame" : "composite state")} '{Shorten(element.Display)}'";

    /// <summary>
    ///     Creates the exception of a statement that is not drawn.
    /// </summary>
    /// <param name="reason">What is not drawn.</param>
    /// <param name="location">The location.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException Unsupported(string reason, PlantUmlLocation location) => SvekSyntax.Unsupported(reason, location);

    /// <summary>
    ///     Checks a text against <see cref="PlantUmlLimits.MaxLabelLength"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="location">The location.</param>
    private void CheckLabel(string? text, PlantUmlLocation location) => SvekSyntax.CheckLabel(text, location, _limits);

    /// <summary>
    ///     Counts a node (an element or a note) against <see cref="PlantUmlLimits.MaxNodes"/>.
    /// </summary>
    /// <param name="location">The location of the statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many.</exception>
    private void CountNode(PlantUmlLocation location)
    {
        if (_elements.Count + _notes.Count >= _limits.MaxNodes)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} states and notes"),
                location,
                "split the diagram, or raise PlantUmlLimits.MaxNodes when the source is trusted");
        }
    }

    /// <summary>
    ///     Creates a located syntax error.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="location">The location.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException Error(string description, PlantUmlLocation location, string hint) =>
        SvekSyntax.Error(description, location, hint);

    /// <summary>
    ///     Shortens a statement for a message.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>At most 60 characters.</returns>
    private static string Shorten(string text) => DiagramDetector.Shorten(text);

    /// <summary>
    ///     Finds the place of a name (see <see cref="NameTree{T}.Find"/>). Quotes, guillemets, and brackets around the
    ///     name are not a part of it.
    /// </summary>
    /// <param name="current">The place of the region that the statement is in.</param>
    /// <param name="name">The name.</param>
    /// <param name="reuse">Whether the name may be one of a state that is not in that region.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The place.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is too long or cannot be split.</exception>
    private NamePlace<StateNode> PlaceOf(NamePlace<StateNode> current, string name, bool reuse, PlantUmlLocation location)
    {
        CheckLabel(name, location);
        return _names.Find(current, SvekSyntax.CleanName(name), reuse, location);
    }

    /// <summary>
    ///     Finds the place of a name in a description or a transition, where the current composite state has its name too.
    /// </summary>
    /// <param name="current">The place of the region that the statement is in.</param>
    /// <param name="name">The name.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The place.</returns>
    private NamePlace<StateNode> PlaceOfUse(NamePlace<StateNode> current, string name, PlantUmlLocation location) =>
        current.Name == name ? current : PlaceOf(current, name, reuse: true, location);

    /// <summary>
    ///     Notes that the statement being read names a node, and so the composite states around it.
    /// </summary>
    /// <param name="node">The node.</param>
    private void Use(StateNode node)
    {
        for (var at = node; at is not null; at = at.Region?.Owner)
        {
            _firstUses[at] = Math.Min(_firstUses.GetValueOrDefault(at, int.MaxValue), _position);
        }
    }

    /// <summary>
    ///     Gets the state at a place, creating it when it does not exist.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="declares">Whether the statement may make the composite states around it.</param>
    /// <returns>The state.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is a note, or a limit is exceeded.</exception>
    private StateElement StateAt(NamePlace<StateNode> place, PlantUmlLocation location, bool declares)
    {
        var element = place.Data switch
        {
            StateElement existing => existing,
            null => Create(place, place.Name, StateKind.State, location, declares),
            _ => throw Error($"'{Shorten(place.Name)}' is a note, not a state", location, "give the state or the note another name"),
        };
        Use(element);
        return element;
    }

    /// <summary>
    ///     Creates an element at a place, and the composite states around it.
    /// </summary>
    /// <param name="place">The place, which holds nothing.</param>
    /// <param name="display">The name that is drawn.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="declares">Whether the statement may make the composite states around it.</param>
    /// <returns>The element.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when there is no composite state around it and the statement may not make one, or a limit is exceeded.
    /// </exception>
    private StateElement Create(NamePlace<StateNode> place, string display, StateKind kind, PlantUmlLocation location, bool declares)
    {
        var around = place.Parent!;
        if (!declares && around.Data is null && around.Parent is not null && !_concurrentRegions.ContainsKey(around))
        {
            throw Error($"'{Shorten(around.Name)}' is not declared as a composite state, so it cannot hold '{Shorten(place.Name)}'", location, $"declare it with 'state {Shorten(around.Name)} {{' and '}}'");
        }

        var region = RegionAt(around, location);
        CountNode(location);
        var element = new StateElement(place.Id, display, kind, location) { Region = region, KnownName = place.KnownName };
        _elements.Add(element);
        Use(element);
        place.Data = element;
        return element;
    }

    /// <summary>
    ///     Gets the region that holds the names in a place, making a composite state there when there is none.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The region, or null at the top of the diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is a note or a state declared without states, or a limit is exceeded.</exception>
    private StateRegion? RegionAt(NamePlace<StateNode> place, PlantUmlLocation location)
    {
        if (_concurrentRegions.TryGetValue(place, out var region) || place.Parent is null)
        {
            return region;
        }

        var isNew = place.Data is null;
        var element = StateAt(place, location, declares: true);
        element.IsImplied |= isNew;
        if (!isNew && !element.IsComposite)
        {
            throw Error($"the state '{Shorten(place.Name)}' is declared without states, so it cannot hold one", location, "declare the composite state with '{' and '}'");
        }

        EnsureComposite(element, location);
        return element.Regions[0];
    }

    /// <summary>
    ///     Gets a pseudo-state of a region (the start, the end, a history), creating it on first use, with the id
    ///     PlantUML gives it (<c>.start.</c> at the top, <c>Active..start.Active</c> in the composite state
    ///     <c>Active</c>).
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="group">The place of the region.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The pseudo-state.</returns>
    private StateNode Pseudo(StateKind kind, NamePlace<StateNode> group, PlantUmlLocation location)
    {
        var mark = kind switch
        {
            StateKind.Start => "start",
            StateKind.End => "end",
            StateKind.History => "historical",
            _ => "deephistory",
        };
        var of = group.Name.TrimEnd('\n');
        var place = _names.Child(group, $".{mark}.\n", $".{mark}.{of}", $"*{mark}*{of}");
        return place.Data ?? Create(place, string.Empty, kind, location, declares: false);
    }

    /// <summary>
    ///     Makes a state a composite state (gives it its first region), bounded by
    ///     <see cref="PlantUmlLimits.MaxNestingDepth"/>. As in PlantUML, a pseudo-state becomes a state then.
    /// </summary>
    /// <param name="element">The state.</param>
    /// <param name="location">The location of the statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the composite states nest too deeply.</exception>
    private void EnsureComposite(StateElement element, PlantUmlLocation location)
    {
        if (element.IsComposite)
        {
            return;
        }

        if (element.Table is not null)
        {
            throw Error($"'{NameOf(element)}' is a table; it cannot hold states", location, "give the composite state another name");
        }

        if (element.Depth + 1 > _limits.MaxNestingDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the composite states nest more than {_limits.MaxNestingDepth} deep"),
                location,
                "nest fewer composite states, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
        }

        element.Kind = StateKind.State;
        element.Regions.Add(new StateRegion(element, 0));
    }

    /// <summary>
    ///     Gets the id of the next note without an alias: <c>note"k</c>, with a quote that no name or alias can hold, so
    ///     that it never takes the id of a state or of a floating note.
    /// </summary>
    /// <returns>The id.</returns>
    private string NextNoteId() => "note\"" + (++_noteCount).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     Gets the whole name of a note without one: PlantUML's, but without the number after it, which counts all that
    ///     the program has made so far.
    /// </summary>
    /// <returns>The whole name.</returns>
    private string UnnamedNote() => _names.PrefixIn(CurrentPlace) + "GMN";
}

// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     Reads the statements of a sequence diagram into a <see cref="SequenceModel"/>.
/// </summary>
/// <remarks>
///     <para>
///         The parser reads PlantUML's sequence statements one by one, by their leading keywords and arrows, without
///         regular expressions: participant declarations (eight kinds, with <c>as</c>, quoted names, stereotypes,
///         <c>order</c> and a color, or with a text block), messages with their arrows, activation shorthands and labels,
///         addresses and stereotypes that change nothing in the drawing, <c>create</c>, <c>activate</c>,
///         <c>deactivate</c>, <c>destroy</c>, <c>return</c>, <c>autoactivate</c>, <c>autonumber</c>, notes (on one line or
///         up to <c>end note</c>), references, groups, dividers, delays, spaces, page breaks, boxes, page texts,
///         <c>hide footbox</c>, <c>hide unlinked</c>, <c>skinparam</c>, and <c>scale</c>.
///     </para>
///     <para>
///         A statement PlantUML accepts but this version does not draw (<c>skin</c>, ...) is refused as
///         <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>, and a statement that is not valid PlantUML as
///         <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>. The participants, messages, label lengths and
///         group nesting are bounded by <see cref="PlantUmlLimits"/> (<see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>).
///     </para>
///     <para>
///         An instance reads one diagram on one thread; <see cref="Parse"/> is thread-safe.
///     </para>
/// </remarks>
internal sealed partial class SequenceParser
{
    /// <summary>The participant keywords with their kinds.</summary>
    private static readonly Dictionary<string, ParticipantKind> ParticipantKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["participant"] = ParticipantKind.Participant,
        ["actor"] = ParticipantKind.Actor,
        ["boundary"] = ParticipantKind.Boundary,
        ["control"] = ParticipantKind.Control,
        ["entity"] = ParticipantKind.Entity,
        ["database"] = ParticipantKind.Database,
        ["collections"] = ParticipantKind.Collections,
        ["queue"] = ParticipantKind.Queue,
    };

    /// <summary>The group keywords.</summary>
    private static readonly HashSet<string> GroupKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "alt", "opt", "loop", "par", "par2", "break", "critical", "group", "partition",
    };

    /// <summary>The statements of the diagram.</summary>
    private readonly IReadOnlyList<SourceStatement> _statements;

    /// <summary>The limits of the call.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>The skin parameters in order.</summary>
    private readonly List<SkinParamEntry> _skin = [];

    /// <summary>The participants in declaration order.</summary>
    private readonly List<SequenceParticipant> _participants = [];

    /// <summary>The participants by code.</summary>
    private readonly Dictionary<string, int> _byCode = new(StringComparer.Ordinal);

    /// <summary>The participants that a declaration made, not a use.</summary>
    private readonly HashSet<int> _declared = [];

    /// <summary>The place of every participant among those with the same <c>order</c>.</summary>
    private readonly List<int> _places = [];

    /// <summary>The events in order.</summary>
    private readonly List<SequenceEvent> _events = [];

    /// <summary>The boxes: title, fill, the index of the box around it (or -1), how many are around it, and location.</summary>
    private readonly List<(string? Title, Rgba32? Fill, int Parent, int Depth, PlantUmlLocation Location)> _boxes = [];

    /// <summary>The index of the innermost box of every participant, or -1.</summary>
    private readonly List<int> _boxOf = [];

    /// <summary>The event indexes of the messages that started the open activations, innermost last.</summary>
    private readonly List<int> _activating = [];

    /// <summary>The open groups (keyword and location), innermost last.</summary>
    private readonly List<(string Keyword, PlantUmlLocation Location)> _groups = [];

    /// <summary>The index of the innermost open box, or -1.</summary>
    private int _openBox = -1;

    /// <summary>The event index of the message that a life change now belongs to when it touches the participant, or -1.</summary>
    private int _lastMessage = -1;

    /// <summary>
    ///     The event index of what a note without a participant belongs to: the last message, reference, section or end of a
    ///     group; or -1.
    /// </summary>
    private int _noteTarget = -1;

    /// <summary>The number of notes at it.</summary>
    private int _notesAtTarget;

    /// <summary>The location of the first note across all participants, or null.</summary>
    private PlantUmlLocation? _across;

    /// <summary>Whether the statement that is read has an <c>&amp;</c> before it.</summary>
    private bool _withPrevious;

    /// <summary>Whether the note that is read has a slash before it.</summary>
    private bool _isMerged;

    /// <summary>The name in braces before the message that is read, or null.</summary>
    private string? _anchor;

    /// <summary>The event indexes of the messages with a name.</summary>
    private readonly Dictionary<string, int> _anchors = new(StringComparer.Ordinal);

    /// <summary>The measures between messages: the names, the text, and the locations of both names.</summary>
    private readonly List<(string From, string To, string Text, PlantUmlLocation FromLocation, PlantUmlLocation ToLocation)> _measures = [];

    /// <summary>Whether a delay came after the last message.</summary>
    private bool _delayed;

    /// <summary>The participant that the next message has to create, or null.</summary>
    private int? _created;

    /// <summary>The place of the next participant.</summary>
    private int _nextPlace;

    /// <summary>The page texts and the size read so far.</summary>
    private readonly CommonStatements _common;

    /// <summary>The location of <c>hide unlinked</c>, which leaves out what nothing names, or null.</summary>
    private PlantUmlLocation? _hideUnlinked;

    /// <summary>Whether the foot box is hidden.</summary>
    private bool _hideFootbox;

    /// <summary>Whether the stereotypes of the participants are hidden.</summary>
    private bool _hideStereotypes;

    /// <summary>Whether the page breaks from here on are passed over.</summary>
    private bool _ignorePages;

    /// <summary>
    ///     Initializes a parser.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="limits">The limits.</param>
    private SequenceParser(IReadOnlyList<SourceStatement> statements, PlantUmlLimits limits)
    {
        _statements = statements;
        _limits = limits;
        _common = new CommonStatements(limits);
    }

    /// <summary>
    ///     Reads a sequence diagram.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="detected">The detected type (sequence).</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a statement is not valid or not drawn, or a limit is exceeded.</exception>
    public static SequenceModel Parse(PreprocessedSource source, DetectedDiagram detected, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(limits);
        var parser = new SequenceParser(source.Block.Statements, limits);
        parser._skin.AddRange(source.Settings);
        parser.ReadAll(cancellationToken);
        return parser.Build(detected.Location);
    }

    /// <summary>
    ///     Reads every statement.
    /// </summary>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    private void ReadAll(CancellationToken cancellationToken)
    {
        var i = 0;
        while (i < _statements.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var statement = _statements[i];
            if (statement.Text.Length > 0)
            {
                i = ReadStatement(i);
            }

            i++;
        }

        if (_groups.Count > 0)
        {
            var (keyword, location) = _groups[^1];
            throw Error($"the group '{keyword}' is not closed", location, "close the group with 'end'");
        }

        if (_openBox >= 0)
        {
            throw Error("the box is not closed", _boxes[_openBox].Location, "close the box with 'end box'");
        }

        if (_across is { } across && _participants.Count == 0)
        {
            throw Error("'note across' needs participants", across, "declare the participants");
        }

        // (a measure may stand before its messages)
        foreach (var (from, to, text, fromLocation, toLocation) in _measures)
        {
            _events.Add(new SequenceMeasure(FindAnchor(from, fromLocation), FindAnchor(to, toLocation), text) { Location = fromLocation });
        }
    }

    /// <summary>
    ///     Finds the message with a name. (PlantUML draws nothing when there is none.)
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="location">Where the measure has it.</param>
    /// <returns>The event index of the first message with that name.</returns>
    private int FindAnchor(string name, PlantUmlLocation location) =>
        _anchors.TryGetValue(name, out var index) ? index : throw Error(
            $"no message has the name '{{{Shorten(name)}}}'",
            location,
            $"write '{{{Shorten(name)}}} ' before a message");

    /// <summary>
    ///     Reads one statement (and the lines of its block).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadStatement(int index)
    {
        var statement = _statements[index];
        (_withPrevious, _isMerged, _anchor, var start) = SequenceMessageSyntax.ReadPrefix(statement.Text);
        if (start > 0)
        {
            var rest = statement.Slice(start, statement.Text.Length - start);
            statement = !_withPrevious || CanStandBeside(rest.Text) ? rest : throw Error(
                $"'{Shorten(statement.Text)}' cannot stand beside the statement before it",
                statement.Location,
                "write '&' before a message, a note at a participant, a group, or 'return'");
        }

        var text = statement.Text;

        // PlantUML tries the messages before most of its keywords: 'end -> B' is a message
        if (SequenceMessageSyntax.IsMessage(text))
        {
            ReadMessage(statement);
            return index;
        }

        if (SequenceMessageSyntax.ReadMeasure(text) is var (from, to, toStart, label))
        {
            CheckLabel(label, statement.Location);
            CountArrows(1, statement.Location);
            _measures.Add((from, to, label, statement.Location, statement.Slice(toStart, to.Length).Location));
            return index;
        }

        if (SequenceMessageSyntax.ReadActivation(text) is var (name, opens, end))
        {
            ReadActivation(statement, name, opens, end);
            return index;
        }

        var word = DiagramDetector.FirstWord(text);
        var lower = word.ToLowerInvariant();

        if (SkinParams.TryRead(_statements, ref index, _skin, _limits))
        {
            return index;
        }

        if (TryReadHideShow(statement) || _common.TryRead(_statements, ref index) || TryReadSeparator(statement) || TryReadPageBreak(statement))
        {
            return index;
        }

        if (ParticipantKinds.TryGetValue(word, out var kind) && IsDeclaration(text, word))
        {
            if (kind == ParticipantKind.Participant && text.EndsWith('['))
            {
                return ReadParticipantBlock(index, statement);
            }

            ReadDeclaration(statement, kind, word.Length);
            return index;
        }

        // (this reports what is wrong with it)
        if (LooksLikeMessage(text, lower))
        {
            ReadMessage(statement);
            return index;
        }

        return ReadKeywordStatement(index, statement, lower);
    }

    /// <summary>
    ///     Reads a statement that starts with a keyword (other than a participant declaration).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="word">The first word in lower case.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadKeywordStatement(int index, SourceStatement statement, string word)
    {
        var text = statement.Text;
        switch (word)
        {
            case "note" or "hnote" or "rnote":
                return ReadNote(index, statement);
            case "activate" or "deactivate" or "destroy":
                ReadLifeStatement(statement, word);
                return index;
            case "create":
                ReadCreate(statement);
                return index;
            case "autoactivate":
                ReadAutoactivate(statement);
                return index;
            case "return":
                ReadReturn(statement);
                return index;
            case "autonumber":
                ReadAutonumber(statement);
                return index;
            case "box":
                ReadBox(statement);
                return index;
            case "ref":
                return ReadReference(index, statement);
            case "else" or "also":
                ReadElse(statement, word);
                return index;
            case "end":
                ReadEnd(statement);
                return index;
            case "endbox" when text.Length > word.Length:
                throw NothingToClose(statement);
            case "endbox":
                CloseBox(statement);
                return index;
            case "set" when CommonStatements.SetsSeparator(text):
                // (Only the names of classes hold their packages)
                return index;
            case "url" when SvekSyntax.IsUrl(text, out var name):
                // As in PlantUML, this declares a new participant, and the quotes are a part of the name
                Participant(name.Kind == SvekNameKind.Quoted ? $"\"{name.Text}\"" : name.Text, statement.Location);
                return index;
        }

        if (GroupKeywords.Contains(word))
        {
            ReadGroup(statement, word);
            return index;
        }

        throw CommonStatements.Mistake(statement) ?? Error(
            $"'{Shorten(text)}' is not a sequence diagram statement",
            statement.Location,
            "write a message such as 'A -> B : text', a participant declaration, or a keyword statement");
    }

    /// <summary>
    ///     Decides whether PlantUML reads a statement after an <c>&amp;</c>. (Before <c>else</c> and <c>end</c> it says nothing.)
    /// </summary>
    /// <param name="text">The statement after the <c>&amp;</c>.</param>
    /// <returns>True when it does.</returns>
    private static bool CanStandBeside(string text)
    {
        if (SequenceMessageSyntax.IsMessage(text))
        {
            return true;
        }

        var word = DiagramDetector.FirstWord(text).ToLowerInvariant();
        return SequenceMessageSyntax.ReadActivation(text) is null
            && (word is "note" or "hnote" or "rnote" or "return" or "else" or "also" or "end" || GroupKeywords.Contains(word));
    }

    /// <summary>
    ///     Decides whether a statement that starts with a participant keyword is a declaration (and not a message from a
    ///     participant whose name is that keyword).
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="word">The keyword.</param>
    /// <returns>True for a declaration.</returns>
    private static bool IsDeclaration(string text, string word)
    {
        var rest = text[word.Length..];
        return rest.Length > 0 && char.IsWhiteSpace(rest[0]) && !DiagramDetector.IsSequenceArrow(text);
    }

    /// <summary>
    ///     Decides whether a statement that is no message was meant as one.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <param name="word">The first word in lower case.</param>
    /// <returns>True when it has the arrow of a message.</returns>
    private static bool LooksLikeMessage(string text, string word) =>

        // A keyword statement whose text holds an arrow-like run (a note's text, a group condition) is not a message
        word is not ("note" or "hnote" or "rnote" or "alt" or "else" or
            "also" or "opt" or "loop" or "par" or "par2" or "break" or "critical" or "group" or "partition" or "box" or "ref" or "return" or "skinparam")
        && DiagramDetector.IsSequenceArrow(text);

    /// <summary>
    ///     Builds the model: leaves out the participants that are hidden, sorts the others by their <c>order</c>, maps the
    ///     events and boxes to the sorted indexes, and applies the skin parameters.
    /// </summary>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown when no participant is left, and a text would be lost.</exception>
    private SequenceModel Build(PlantUmlLocation keywordLocation)
    {
        // A stable sort by the order values (a participant without one has order 0)
        var linked = _hideUnlinked is null ? null : LinkedParticipants();
        var sorted = Enumerable.Range(0, _participants.Count)
            .Where(i => linked?.Contains(i) != false)
            .OrderBy(i => _participants[i].Order ?? 0)
            .ThenBy(i => _places[i])
            .ToList();
        if (sorted.Count == 0 && _hideUnlinked is { } hidden)
        {
            throw Error("'hide unlinked' leaves no participant", hidden, "write a message, or remove the statement");
        }

        if (sorted.Count == 0 && _events.OfType<SequenceDelay>().FirstOrDefault(d => !string.IsNullOrWhiteSpace(d.Text)) is { } delay)
        {
            throw Error($"no participant stands in the diagram, so the text '{Shorten(delay.Text.Trim())}' of the delay is not drawn", delay.Location, "declare a participant, or write a message");
        }

        var map = new int[_participants.Count];
        for (var position = 0; position < sorted.Count; position++)
        {
            map[sorted[position]] = position;
        }

        var participants = sorted.Select(i => _hideStereotypes ? _participants[i] with { Stereotype = null } : _participants[i]).ToList();
        var events = _events.Select(e => Remap(e, map, sorted.Count)).ToList();

        var theme = SkinParams.Apply(SkinTheme.Default, _skin, sequence: true);
        if (_hideFootbox)
        {
            theme = theme with { Footbox = false };
        }

        return new SequenceModel(participants, BuildBoxes(sorted), events, _common.Page, theme, keywordLocation) { Scale = _common.Scale };
    }

    /// <summary>
    ///     Builds the boxes that have participants, each after the one around it.
    /// </summary>
    /// <param name="sorted">The declared indexes of the participants in their order.</param>
    /// <returns>The boxes.</returns>
    /// <exception cref="PlantUmlException">Thrown when nobody stands in a box with a title, which PlantUML drops.</exception>
    private List<SequenceBox> BuildBoxes(List<int> sorted)
    {
        var spans = new (int First, int Last)[_boxes.Count];
        Array.Fill(spans, (int.MaxValue, -1));
        for (var position = 0; position < sorted.Count; position++)
        {
            for (var b = _boxOf[sorted[position]]; b >= 0; b = _boxes[b].Parent)
            {
                spans[b] = (Math.Min(spans[b].First, position), position);
            }
        }

        // (one that is empty only through 'hide unlinked' goes with its participants)
        var isUsed = new bool[_boxes.Count];
        foreach (var own in _boxOf)
        {
            for (var b = own; b >= 0 && !isUsed[b]; b = _boxes[b].Parent)
            {
                isUsed[b] = true;
            }
        }

        var boxes = new SequenceBox?[_boxes.Count];
        for (var b = 0; b < boxes.Length; b++)
        {
            var (title, fill, parent, depth, location) = _boxes[b];
            if (!isUsed[b] && !string.IsNullOrWhiteSpace(title))
            {
                throw Error($"nobody stands in the box '{Shorten(title.Trim())}', so its title is not drawn", location, "declare a participant between 'box' and 'end box', and not again after it");
            }

            if (spans[b].Last >= 0)
            {
                boxes[b] = new SequenceBox(title, spans[b].First, spans[b].Last, location) { Fill = fill, Parent = parent < 0 ? null : boxes[parent], Depth = depth };
            }
        }

        return boxes.OfType<SequenceBox>().OrderBy(b => b.First).ThenBy(b => b.Depth).ToList();
    }

    /// <summary>
    ///     Finds the participants that <c>hide unlinked</c> keeps: those that a message, a life change, a note or a reference
    ///     names. (<c>note across</c> names none.)
    /// </summary>
    /// <returns>The declared indexes.</returns>
    private HashSet<int> LinkedParticipants()
    {
        var linked = new HashSet<int>();
        foreach (var item in _events)
        {
            linked.UnionWith(item switch
            {
                SequenceMessage m => [m.From, m.To, .. m.MoreReceivers],
                SequenceBorderMessage b => [b.Participant],
                SequenceLifeEvent l => [l.Change.Participant],
                SequenceNote n => [n.First, n.Last],
                SequenceReference r => r.Over,
                _ => (int[])[],
            });
        }

        return linked;
    }

    /// <summary>
    ///     Maps the participant indexes of an event to the sorted order.
    /// </summary>
    /// <param name="item">The event.</param>
    /// <param name="map">The sorted index of every declared index.</param>
    /// <param name="count">The number of participants that are drawn.</param>
    /// <returns>The mapped event.</returns>
    private static SequenceEvent Remap(SequenceEvent item, int[] map, int count) => item switch
    {
        SequenceMessage m => m with { From = map[m.From], To = map[m.To], MoreReceivers = Array.ConvertAll(m.MoreReceivers, r => map[r]) },
        SequenceBorderMessage b => b with { Participant = map[b.Participant] },
        SequenceLifeEvent l => l with { Change = l.Change with { Participant = map[l.Change.Participant] } },
        SequenceNote { IsAcross: true } across => across with { First = 0, Last = count - 1 },
        SequenceNote { First: >= 0 } n => n with { First = map[n.First], Last = map[n.Last] },
        SequenceReference r => r with { First = r.Over.Min(p => map[p]), Last = r.Over.Max(p => map[p]), Over = Array.ConvertAll(r.Over, p => map[p]) },
        _ => item,
    };

    /// <summary>
    ///     Finds a participant by code, declaring it as a plain participant when it is new.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="location">The location of the use.</param>
    /// <returns>The declared index.</returns>
    private int Participant(string code, PlantUmlLocation location) =>
        _byCode.TryGetValue(code, out var index) ? index : Declare(new SequenceParticipant(code, code, ParticipantKind.Participant, location));

    /// <summary>
    ///     Finds the participant at an end of a message, declaring it when it is new.
    /// </summary>
    /// <param name="name">The participant as the message names it.</param>
    /// <param name="statement">The message.</param>
    /// <returns>The declared index.</returns>
    /// <exception cref="PlantUmlException">Thrown when the participant exists with another text.</exception>
    private int Participant(SequenceMessageSyntax.Name name, SourceStatement statement)
    {
        if (name.Display is not { } display)
        {
            return Participant(name.Code, statement.Location);
        }

        var participant = new SequenceParticipant(name.Code, display, ParticipantKind.Participant, statement.Location);
        RefuseChange(participant, p => p.Display, "text", statement.Locate(name.DisplayStart));
        return _byCode.TryGetValue(name.Code, out var index) ? index : Declare(participant);
    }

    /// <summary>
    ///     Declares a new participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <returns>Its declared index.</returns>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many participants.</exception>
    private int Declare(SequenceParticipant participant)
    {
        if (_participants.Count >= _limits.MaxNodes)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} participants"),
                participant.Location,
                "split the diagram, or raise PlantUmlLimits.MaxNodes when the source is trusted");
        }

        CheckLabel(participant.Display, participant.Location);
        _participants.Add(participant);
        var index = _participants.Count - 1;
        _places.Add(_nextPlace++);
        _byCode[participant.Code] = index;
        _boxOf.Add(_openBox);
        return index;
    }

    /// <summary>
    ///     Declares a participant. One that exists moves to the last place, and into the open box or out of any: all that
    ///     PlantUML does for a later declaration.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <returns>Its declared index.</returns>
    private int DeclareOrMove(SequenceParticipant participant)
    {
        if (!_byCode.TryGetValue(participant.Code, out var index))
        {
            index = Declare(participant);
            _declared.Add(index);
            return index;
        }

        _places[index] = _nextPlace++;
        _boxOf[index] = _openBox;
        return index;
    }

    /// <summary>
    ///     Refuses a part of a statement that gives a participant that exists another look or order than it has, because
    ///     PlantUML drops it.
    /// </summary>
    /// <typeparam name="T">The type of the part.</typeparam>
    /// <param name="again">The participant as the statement gives it.</param>
    /// <param name="part">Reads the part.</param>
    /// <param name="what">What the part is, for the error.</param>
    /// <param name="location">The location of the part.</param>
    /// <exception cref="PlantUmlException">Thrown when the part is different.</exception>
    private void RefuseChange<T>(SequenceParticipant again, Func<SequenceParticipant, T> part, string what, PlantUmlLocation location)
    {
        if (_byCode.TryGetValue(again.Code, out var index) && !EqualityComparer<T>.Default.Equals(part(again), part(_participants[index])))
        {
            throw InUse(index, $"so its {what} cannot change", location, "declare it once, with all its parts, before its first use");
        }
    }

    /// <summary>
    ///     Gives a participant the color of the statement that creates it. PlantUML loses this color; it is refused only
    ///     when the participant has another one.
    /// </summary>
    /// <param name="index">The declared index of the participant.</param>
    /// <param name="fill">The color, or null.</param>
    /// <param name="location">The location of the color.</param>
    /// <exception cref="PlantUmlException">Thrown when the participant has another color.</exception>
    private void ColorCreated(int index, Rgba32? fill, PlantUmlLocation location)
    {
        if (fill is null)
        {
            return;
        }

        var colored = _participants[index] with { Fill = fill };
        if (_participants[index].Fill is not null)
        {
            RefuseChange(colored, p => p.Fill, "color", location);
        }

        _participants[index] = colored;
    }

    /// <summary>
    ///     Creates the exception of a statement that comes too late for a participant.
    /// </summary>
    /// <param name="index">The declared index of the participant.</param>
    /// <param name="consequence">What does not work.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="hint">How to write it.</param>
    /// <returns>The exception.</returns>
    private PlantUmlException InUse(int index, string consequence, PlantUmlLocation location, string hint)
    {
        var participant = _participants[index];
        var since = _declared.Contains(index) ? "declared in" : "in use since";
        return new PlantUmlException(
            PlantUmlDiagnosticCodes.StatementUnsupported,
            $"the participant '{Shorten(participant.Code)}' is {since} {participant.Location.NameFor(location)}, {consequence}",
            location,
            hint);
    }

    /// <summary>
    ///     Adds an event other than a message.
    /// </summary>
    /// <param name="item">The event.</param>
    private void Add(SequenceEvent item)
    {
        _events.Add(item);
        if (item is SequenceReference or SequenceGroupElse or SequenceGroupEnd)
        {
            (_noteTarget, _notesAtTarget) = (_events.Count - 1, 0);
        }

        _delayed |= item is SequenceDelay;
        if (item is SequenceDivider or SequenceGroupEnd)
        {
            _lastMessage = -1;
        }
    }

    /// <summary>
    ///     Checks a text against <see cref="PlantUmlLimits.MaxLabelLength"/>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="location">The location.</param>
    /// <exception cref="PlantUmlException">Thrown when the text is too long.</exception>
    private void CheckLabel(string text, PlantUmlLocation location)
    {
        if (SourceStatement.LengthOf(text) is var length && length > _limits.MaxLabelLength)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"a text is {length} characters long, more than the limit of {_limits.MaxLabelLength}"),
                location,
                "shorten the text, or raise PlantUmlLimits.MaxLabelLength when the source is trusted");
        }
    }

    /// <summary>
    ///     Creates the exception of a statement that is not drawn.
    /// </summary>
    /// <param name="reason">What is not drawn.</param>
    /// <param name="location">The location.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException Unsupported(string reason, PlantUmlLocation location) =>
        new(
            PlantUmlDiagnosticCodes.StatementUnsupported,
            reason,
            location,
            "remove the statement, or render the diagram with PlantUML itself");

    /// <summary>
    ///     Creates a located syntax error.
    /// </summary>
    /// <param name="description">The description.</param>
    /// <param name="location">The location.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException Error(string description, PlantUmlLocation location, string hint) =>
        new(PlantUmlDiagnosticCodes.SyntaxError, description, location, hint);

    /// <summary>
    ///     Shortens a statement for a message.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>At most 60 characters.</returns>
    private static string Shorten(string text) => DiagramDetector.Shorten(text);
}

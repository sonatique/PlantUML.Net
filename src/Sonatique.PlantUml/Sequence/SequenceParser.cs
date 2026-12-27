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
///         <c>order</c> and a color), messages with their arrows, activation shorthands and labels, addresses and
///         stereotypes that change nothing in the drawing, <c>create</c>, <c>activate</c>, <c>deactivate</c>,
///         <c>destroy</c>, <c>return</c>, <c>autoactivate</c>, <c>autonumber</c>, notes (on one line or up to
///         <c>end note</c>), groups, dividers, delays, spaces, boxes, page texts, <c>hide footbox</c>,
///         <c>skinparam</c>, and <c>scale</c>.
///     </para>
///     <para>
///         A statement PlantUML accepts but this version does not draw (<c>ref over</c>, <c>newpage</c>,
///         ...) is refused as <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>, and a statement that is not
///         valid PlantUML as <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>. The participants, messages, label lengths and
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

    /// <summary>The keywords of statements PlantUML accepts that this version does not draw, with what is not drawn.</summary>
    private static readonly Dictionary<string, string> UnsupportedKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["newpage"] = "page breaks (newpage) are not drawn",
        ["ignore"] = "'ignore newpage' is not drawn",
        ["ref"] = "references (ref over) are not drawn",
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

    /// <summary>The place of every participant among those with the same <c>order</c>.</summary>
    private readonly List<int> _places = [];

    /// <summary>The events in order.</summary>
    private readonly List<SequenceEvent> _events = [];

    /// <summary>The boxes: title, fill, members, location.</summary>
    private readonly List<(string? Title, Rgba32? Fill, List<int> Members, PlantUmlLocation Location)> _boxes = [];

    /// <summary>The event indexes of the messages that started the open activations, innermost last.</summary>
    private readonly List<int> _activating = [];

    /// <summary>The open groups (keyword and location), innermost last.</summary>
    private readonly List<(string Keyword, PlantUmlLocation Location)> _groups = [];

    /// <summary>The index of the open box, or -1.</summary>
    private int _openBox = -1;

    /// <summary>The event index of the message that a life change now belongs to when it touches the participant, or -1.</summary>
    private int _lastMessage = -1;

    /// <summary>Whether a note without a participant is still drawn on the row of the last message.</summary>
    private bool _onRow;

    /// <summary>Whether the statement that is read has an <c>&amp;</c> before it.</summary>
    private bool _withPrevious;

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

    /// <summary>Whether the foot box is hidden.</summary>
    private bool _hideFootbox;

    /// <summary>Whether the stereotypes of the participants are hidden.</summary>
    private bool _hideStereotypes;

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
        (_withPrevious, _anchor, var start) = SequenceMessageSyntax.ReadPrefix(statement.Text);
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

        if (TryReadHideShow(text) || _common.TryRead(_statements, ref index) || TryReadSeparator(statement))
        {
            return index;
        }

        if (ParticipantKinds.TryGetValue(word, out var kind) && IsDeclaration(text, word))
        {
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
            case "else" or "also":
                ReadElse(statement, word);
                return index;
            case "end":
                ReadEnd(statement);
                return index;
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

        if (UnsupportedKeywords.TryGetValue(word, out var reason))
        {
            throw Unsupported(reason, statement.Location);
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
    ///     Builds the model: sorts the participants by their <c>order</c>, maps the events and boxes to the sorted
    ///     indexes, and applies the skin parameters.
    /// </summary>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    /// <returns>The model.</returns>
    private SequenceModel Build(PlantUmlLocation keywordLocation)
    {
        // A stable sort by the order values (a participant without one has order 0)
        var sorted = Enumerable.Range(0, _participants.Count)
            .OrderBy(i => _participants[i].Order ?? 0)
            .ThenBy(i => _places[i])
            .ToList();
        var map = new int[sorted.Count];
        for (var position = 0; position < sorted.Count; position++)
        {
            map[sorted[position]] = position;
        }

        var participants = sorted.Select(i => _hideStereotypes ? _participants[i] with { Stereotype = null } : _participants[i]).ToList();
        var events = _events.Select(e => Remap(e, map)).ToList();
        var boxes = _boxes
            .Where(b => b.Members.Count > 0)
            .Select(b => new SequenceBox(b.Title, b.Members.Min(m => map[m]), b.Members.Max(m => map[m]), b.Location) { Fill = b.Fill })
            .ToList();

        var theme = SkinParams.Apply(SkinTheme.Default, _skin, sequence: true);
        if (_hideFootbox)
        {
            theme = theme with { Footbox = false };
        }

        return new SequenceModel(participants, boxes, events, _common.Page, theme, keywordLocation) { Scale = _common.Scale };
    }

    /// <summary>
    ///     Maps the participant indexes of an event to the sorted order.
    /// </summary>
    /// <param name="item">The event.</param>
    /// <param name="map">The sorted index of every declared index.</param>
    /// <returns>The mapped event.</returns>
    private static SequenceEvent Remap(SequenceEvent item, int[] map) => item switch
    {
        SequenceMessage m => m with { From = map[m.From], To = map[m.To], MoreReceivers = Array.ConvertAll(m.MoreReceivers, r => map[r]) },
        SequenceBorderMessage b => b with { Participant = map[b.Participant] },
        SequenceLifeEvent l => l with { Change = l.Change with { Participant = map[l.Change.Participant] } },
        SequenceNote n => n with { First = map[n.First], Last = map[n.Last] },
        _ => item,
    };

    /// <summary>
    ///     Finds a participant by code, declaring it as a plain participant when it is new.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <param name="location">The location of the use.</param>
    /// <param name="display">The text of its head when it is new, or null for the code.</param>
    /// <returns>The declared index.</returns>
    private int Participant(string code, PlantUmlLocation location, string? display = null)
    {
        if (_byCode.TryGetValue(code, out var index))
        {
            return index;
        }

        return Declare(new SequenceParticipant(code, display ?? code, ParticipantKind.Participant, location));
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
        if (_openBox >= 0)
        {
            _boxes[_openBox].Members.Add(index);
        }

        return index;
    }

    /// <summary>
    ///     Moves a participant to the last place, into the open box if there is one: all that PlantUML does for a
    ///     declaration with <c>create</c> of a participant that exists.
    /// </summary>
    /// <param name="index">The declared index of the participant.</param>
    private void MoveToLastPlace(int index)
    {
        _places[index] = _nextPlace++;
        foreach (var box in _boxes)
        {
            box.Members.Remove(index);
        }

        if (_openBox >= 0)
        {
            _boxes[_openBox].Members.Add(index);
        }
    }

    /// <summary>
    ///     Adds an event other than a message.
    /// </summary>
    /// <param name="item">The event.</param>
    private void Add(SequenceEvent item)
    {
        _events.Add(item);
        _onRow &= item is SequenceLifeEvent;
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

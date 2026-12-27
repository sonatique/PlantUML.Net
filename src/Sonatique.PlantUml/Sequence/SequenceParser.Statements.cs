// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Sequence;

/// <content>
///     The readers of the individual statements.
/// </content>
internal sealed partial class SequenceParser
{
    /// <summary>The height of a <c>|||</c> space, in pixels.</summary>
    private const double DefaultSpace = 25;

    /// <summary>The event index of the last message of the diagram, or -1.</summary>
    private int _previousMessage = -1;

    /// <summary>The number of arrows read so far.</summary>
    private int _arrowCount;

    /// <summary>The numbers of the messages.</summary>
    private readonly MessageNumber _number = new();

    /// <summary>Whether a message opens an activation by itself, and a dotted one closes it (<c>autoactivate on</c>).</summary>
    private bool _autoActivate;

    /// <summary>
    ///     Reads a divider, a delay, or a space.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is one of them.</returns>
    private bool TryReadSeparator(SourceStatement statement)
    {
        var text = statement.Text;
        if (text.StartsWith("==", StringComparison.Ordinal))
        {
            // As in PlantUML, the blanks before the end of a divider are text, and all those of a delay
            var inner = text.Length >= 4 && text.EndsWith("==", StringComparison.Ordinal) ? text[2..^2].TrimStart() : text.Trim('=').Trim();
            CheckLabel(inner, statement.Location);
            Add(new SequenceDivider(inner) { Location = statement.Location });
            return true;
        }

        if (text.StartsWith("...", StringComparison.Ordinal) || text.StartsWith('\u2026'))
        {
            var (start, end) = (text[0] == '\u2026' ? 1 : 3, text[^1] == '\u2026' ? 1 : 3);
            var inner = text.Length >= start + end && (end == 1 || text.EndsWith("...", StringComparison.Ordinal)) ? text[start..^end] : text.Trim('.', '\u2026').Trim();
            CheckLabel(inner, statement.Location);
            Add(new SequenceDelay(inner) { Location = statement.Location });
            return true;
        }

        if (!text.StartsWith("||", StringComparison.Ordinal))
        {
            return false;
        }

        // ||| is a default space; ||N|| is a space of N pixels
        var number = text.Trim('|').Trim();
        double height = DefaultSpace;
        if (number.Length > 0 &&
            !(double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out height) && height >= 0 && height <= 10_000))
        {
            throw Error($"'{Shorten(text)}' is not a space", statement.Location, "write '|||' or '||45||' with a height from 0 to 10000");
        }

        Add(new SequenceSpace(height) { Location = statement.Location });
        return true;
    }

    /// <summary>
    ///     Reads <c>newpage</c> with or without the title of the page, <c>ignore newpage</c>, and <c>autonewpage N</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is one of them.</returns>
    private bool TryReadPageBreak(SourceStatement statement)
    {
        var text = statement.Text;
        var i = text[0] == '@' ? 1 : 0;
        if (SvekSyntax.TryKeyword(text, ref i, "newpage"))
        {
            // (a title needs a letter, a digit, or one of these signs)
            var rest = text[i..].TrimStart();
            var title = rest.StartsWith(':') ? rest[1..].TrimStart() : rest;
            if (rest.Length > 0 && ((rest[0] != ':' && !char.IsWhiteSpace(text[i])) || !title.Any(c => char.IsLetterOrDigit(c) || c is '_' or '.')))
            {
                return false;
            }

            CheckLabel(title, statement.Location);
            if (!_ignorePages)
            {
                Add(new SequencePageBreak(title.Length == 0 ? null : new PageText(title, TextAlign.Center, statement.Location)) { Location = statement.Location });
            }

            return true;
        }

        switch (DiagramDetector.FirstWord(text).ToLowerInvariant())
        {
            case "ignore" or "ignorenewpage" when SvekSyntax.Compact(text) is "ignore newpage" or "ignorenewpage":
                _ignorePages = true;
                return true;
            case "autonewpage":
                // (PlantUML reads the number of messages and begins no page after them)
                return SvekSyntax.Compact(text).Split(' ') is [_, var count] && count.All(char.IsAsciiDigit);
            default:
                return false;
        }
    }

    /// <summary>
    ///     Reads a participant declaration: <c>kind name [as alias] [&lt;&lt;S&gt;&gt;] [order N] [[[address]]]
    ///     [#color]</c>. The address is not drawn. A participant that exists only moves to the last place, as in PlantUML.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="keywordEnd">The index after the keyword.</param>
    /// <param name="create">Whether the next message creates the participant.</param>
    private void ReadDeclaration(SourceStatement statement, ParticipantKind kind, int keywordEnd, bool create = false)
    {
        var reader = new StatementReader(statement, keywordEnd);
        var first = reader.ReadName() ?? throw CommonStatements.ColorBeforeName(statement, keywordEnd) ?? Error("a participant declaration needs a name", statement.Location, "write for example 'participant Alice'");
        var (code, display, text) = (first.Text, first.Text, (Name?)null);
        if (reader.TryReadWord("as"))
        {
            var second = reader.ReadName() ?? throw Error("'as' needs an alias", reader.Location, "write for example 'participant \"Long name\" as L'");
            // The quoted name is the display; with two plain names the second is the alias
            (code, display, text) = (second.Text, first.Text, first);
            if (!first.Quoted && second.Quoted)
            {
                (code, display, text) = (first.Text, second.Text, second);
            }
        }

        if (create && _byCode.TryGetValue(code, out var existing))
        {
            // (PlantUML only moves it, and draws no creation)
            throw InUse(existing, "so this creates nothing", statement.Location, "write 'create' and the name alone");
        }

        var participant = new SequenceParticipant(code, display, kind, statement.Location);
        if (kind != ParticipantKind.Participant)
        {
            RefuseChange(participant, p => p.Kind, "kind", statement.Location);
        }

        if (text is not null)
        {
            RefuseChange(participant, p => p.Display, "text", statement.Locate(text.Start));
        }

        participant = ReadParts(reader, participant);
        if (!reader.AtEnd)
        {
            throw Error($"'{Shorten(reader.Rest)}' is not expected in a participant declaration", reader.Location, "a declaration may hold 'as alias', '<<stereotype>>', 'order N', '[[address]]' and '#color', in this order");
        }

        var index = DeclareOrMove(participant);
        if (create)
        {
            AddCreate(index, statement.Location);
        }
    }

    /// <summary>
    ///     Reads the stereotypes, the order, the address and the color of a participant.
    /// </summary>
    /// <param name="reader">The reader after the name.</param>
    /// <param name="participant">The participant without them.</param>
    /// <returns>The participant with them.</returns>
    /// <exception cref="PlantUmlException">Thrown when the participant exists with another one of them.</exception>
    private SequenceParticipant ReadParts(StatementReader reader, SequenceParticipant participant)
    {
        var place = reader.AtEnd ? participant.Location : reader.Location;
        var names = reader.ReadStereotypes();
        foreach (var name in names)
        {
            CheckLabel(name, participant.Location);
        }

        if (names.Count > 0)
        {
            participant = participant with { Stereotype = Stereotype.From(names, participant.Location, isParticipant: true) };
            RefuseChange(participant, p => p.Stereotype is { } s ? (string.Join('\n', s.Labels), s.Spot, s.SpotColor) : default, "stereotype", place);
        }

        while (!reader.AtEnd)
        {
            place = reader.Location;
            if (reader.TryReadColor(out var color, single: true))
            {
                RefuseSecond(participant.Fill is not null, "a color", place);
                participant = participant with { Fill = color };
                RefuseChange(participant, p => p.Fill, "color", place);
            }
            else if (reader.TryReadWord("order"))
            {
                RefuseSecond(participant.Order is not null, "an order", place);
                participant = participant with { Order = reader.ReadInteger() ?? throw Error("'order' needs a whole number", reader.Location, "write for example 'order 10'") };
                RefuseChange(participant, p => p.Order ?? 0, "order", place);
            }
            else if (reader.ReadAddress() is { } address)
            {
                participant = participant with { Address = address };
                RefuseChange(participant, p => p.Address, "address", place);
            }
            else
            {
                break;
            }
        }

        return participant;

        static void RefuseSecond(bool isSecond, string what, PlantUmlLocation location)
        {
            if (isSecond)
            {
                throw Error($"the participant has {what} already", location, "write one: 'participant Alice order 2 #LightBlue'");
            }
        }
    }

    /// <summary>
    ///     Reads <c>create X</c> or <c>create actor X ...</c> with all that a declaration may hold.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadCreate(SourceStatement statement)
    {
        // As in PlantUML, a name alone comes first ('create actor' creates a participant named actor). PlantUML loses a
        // color after it
        var keyword = "create".Length;
        var reader = new StatementReader(statement, keyword);
        var name = reader.ReadName();
        if (name is not null)
        {
            var place = reader.AtEnd ? statement.Location : reader.Location;
            var participant = new SequenceParticipant(name.Text, name.Text, ParticipantKind.Participant, statement.Location)
            {
                Fill = reader.TryReadColor(out var color, single: true) ? color : null,
            };
            if (reader.AtEnd)
            {
                if (participant.Fill is not null)
                {
                    RefuseChange(participant, p => p.Fill, "color", place);
                }

                AddCreate(_byCode.TryGetValue(name.Text, out var index) ? index : Declare(participant), statement.Location);
                return;
            }
        }

        var word = name is { Quoted: false } ? name.Text : string.Empty;
        var isKind = ParticipantKinds.TryGetValue(word, out var kind);
        var keywordEnd = isKind ? statement.Text.IndexOf(word, keyword, StringComparison.Ordinal) + word.Length : keyword;
        ReadDeclaration(statement, isKind ? kind : ParticipantKind.Participant, keywordEnd, create: true);
    }

    /// <summary>
    ///     Lets the next message create a participant.
    /// </summary>
    /// <param name="participant">The participant.</param>
    /// <param name="location">The location.</param>
    private void AddCreate(int participant, PlantUmlLocation location)
    {
        _created = participant;
        AddChange(new LifeChange(participant, LifeAction.Create, null), location);
    }

    /// <summary>
    ///     Reads a message: <c>A arrow B [shorthands] [#color] [&lt;&lt;S&gt;&gt;] [[[address]]] [: label]</c>, where one
    ///     of the ends may be the border. The stereotypes and the address are not drawn.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadMessage(SourceStatement statement)
    {
        var syntax = SequenceMessageSyntax.Read(statement.Text);
        if (syntax.Problem is var (reason, hint))
        {
            throw Error(reason, statement.Locate(syntax.End), hint);
        }

        var reader = new StatementReader(statement, syntax.End);
        var creates = syntax.Shorthands.Contains("**");
        var colorAt = reader.AtEnd ? statement.Location : reader.Location;
        Rgba32? fill = reader.TryReadColor(out var color, single: creates) ? color : null;

        // (as in PlantUML, a message from or to the border has no stereotypes)
        if (syntax is { Left: not null, Right: not null })
        {
            reader.ReadStereotypes();
        }

        reader.SkipAddress();
        var label = reader.ReadLabel() ?? throw Error(
            $"'{Shorten(reader.Rest)}' is not expected after the {(syntax.Right is null ? "arrow" : "receiver")}",
            reader.Location,
            "write the label after a colon: 'A -> B : label'");
        CheckLabel(label, statement.Location);
        var known = _participants.Count;
        var left = syntax.Left is null ? -1 : Participant(syntax.Left, statement);
        var right = syntax.Right is null ? left : Participant(syntax.Right, statement);
        SequenceArrow message;
        if (left < 0 || syntax.Right is null)
        {
            message = new SequenceBorderMessage(right, (left < 0) != syntax.Reversed, syntax.OnLeftBorder, syntax.Short, label, syntax.Arrow);
        }
        else
        {
            var (from, to) = syntax.Reversed ? (right, left) : (left, right);
            message = new SequenceMessage(from, to, label, syntax.Arrow)
            {
                MoreReceivers = syntax.MoreReceivers.Select(name => Participant(name, statement.Location)).ToArray(),
                Slant = syntax.Slant,
                HeadOnLeft = syntax.Reversed,
            };
        }

        var (sender, receiver) = message.Ends;
        if (creates)
        {
            if (syntax.Shorthands.Count > 1)
            {
                throw Error("'**' does not stand with another shorthand", statement.Location, "write 'A -> B **', and 'activate B' on the next line");
            }

            // PlantUML loses the color, as after 'create'
            if (fill is not null)
            {
                var colored = _participants[receiver] with { Fill = fill };
                if (receiver < known)
                {
                    RefuseChange(colored, p => p.Fill, "color", colorAt);
                }

                _participants[receiver] = colored;
            }

            // (as in PlantUML, it creates nothing right after a delay)
            if (!_delayed)
            {
                AddCreate(receiver, statement.Location);
            }
        }

        message = message with { Number = _number.Next(), Hidden = syntax.Hidden, WithPrevious = _withPrevious, Location = statement.Location };
        AddMessage(message is SequenceMessage ? message with { Label = WithNumber(label, statement.Location) } : message);
        foreach (var shorthand in syntax.Shorthands)
        {
            switch (shorthand)
            {
                case "++":
                    AddChange(new LifeChange(receiver, LifeAction.Activate, fill), statement.Location);
                    break;
                case "--":
                    AddChange(new LifeChange(sender, LifeAction.Deactivate, null), statement.Location);
                    break;
                case "!!":
                    AddChange(new LifeChange(receiver, LifeAction.Destroy, null), statement.Location);
                    break;
            }
        }

        if (_autoActivate && syntax.Shorthands.Count == 0 && syntax.Arrow.ToHead != ArrowHead.Cross)
        {
            AddChange(
                syntax.Arrow.Dotted && !syntax.Hidden
                    ? new LifeChange(sender, LifeAction.Deactivate, null)
                    : new LifeChange(receiver, LifeAction.Activate, fill),
                statement.Location);
        }
    }

    /// <summary>
    ///     Writes the number of the last message into a text that asks for it (<c>%autonumber%</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="location">The location.</param>
    /// <returns>The text to draw.</returns>
    private string WithNumber(string text, PlantUmlLocation location)
    {
        CheckLabel(text, location);
        var numbered = text.Replace("%autonumber%", _number.Last, StringComparison.Ordinal);
        CheckLabel(numbered, location);
        return numbered;
    }

    /// <summary>
    ///     Adds a message, which creates the participant of a <c>create</c> before it.
    /// </summary>
    /// <param name="message">The message.</param>
    private void AddMessage(SequenceArrow message)
    {
        CountArrows(message is SequenceMessage { MoreReceivers.Length: var more } ? 1 + more : 1, message.Location);
        if (_created is { } created)
        {
            var (from, to) = message.Ends;
            if (to != created || (message is SequenceMessage && from == created))
            {
                var name = Shorten(_participants[created].Code);
                throw Error(
                    $"after 'create {name}' the next message has to go from another participant to '{name}'",
                    message.Location,
                    $"write for example 'A -> {name} : new'");
            }

            // (as in PlantUML, a message from the border creates nothing)
            message = message is SequenceMessage between ? between with { Creates = true } : message;
            _created = null;
        }

        _events.Add(message);
        _lastMessage = _previousMessage = _events.Count - 1;
        if (_anchor is { } anchor)
        {
            // (as in PlantUML, the first message with a name has it)
            _anchors.TryAdd(anchor, _lastMessage);
        }

        (_noteTarget, _notesAtTarget) = (_lastMessage, 0);
        _delayed = false;
    }

    /// <summary>
    ///     Counts arrows against <see cref="PlantUmlLimits.MaxEdges"/>.
    /// </summary>
    /// <param name="count">The number of arrows of the statement.</param>
    /// <param name="location">The location of the statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many.</exception>
    private void CountArrows(int count, PlantUmlLocation location)
    {
        _arrowCount += count;
        if (_arrowCount > _limits.MaxEdges)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxEdges} messages"),
                location,
                "split the diagram, or raise PlantUmlLimits.MaxEdges when the source is trusted");
        }
    }

    /// <summary>
    ///     Adds a life change. It belongs to the last message when that touches the participant.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="location">The location.</param>
    private void AddChange(LifeChange change, PlantUmlLocation location)
    {
        var atMessage = false;
        if (change.Action != LifeAction.Create && _lastMessage >= 0)
        {
            var (from, to) = ((SequenceArrow)_events[_lastMessage]).Ends;
            atMessage = from == change.Participant || to == change.Participant;
        }

        // (PlantUML refuses a change after a delay: here it stands alone, below the delay)
        Add(new SequenceLifeEvent(change) { AtMessage = atMessage && !_delayed, Location = location });
        if (atMessage && change.Action == LifeAction.Activate)
        {
            _activating.Add(_lastMessage);
        }
        else if (atMessage && change.Action == LifeAction.Deactivate && _activating.Count > 0)
        {
            _activating.RemoveAt(_activating.Count - 1);
        }
    }

    /// <summary>
    ///     Reads <c>X++ [#color]</c> or <c>X-- [#color]</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="name">The name before the shorthand.</param>
    /// <param name="opens">Whether it is <c>++</c>.</param>
    /// <param name="end">The index after the shorthand.</param>
    private void ReadActivation(SourceStatement statement, string name, bool opens, int end)
    {
        var fill = ReadFill(new StatementReader(statement, end));
        AddChange(new LifeChange(Participant(name, statement.Location), opens ? LifeAction.Activate : LifeAction.Deactivate, fill), statement.Location);
    }

    /// <summary>
    ///     Reads <c>activate X [#fill [#line]]</c>, <c>deactivate X</c>, <c>deactivate</c> (which closes the activation of the
    ///     last message that opened one), or <c>destroy X</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="word">The keyword in lower case.</param>
    private void ReadLifeStatement(SourceStatement statement, string word)
    {
        var reader = new StatementReader(statement, word.Length);
        if (word == "deactivate" && reader.AtEnd)
        {
            var open = _activating.Count > 0
                ? _activating[^1]
                : throw Error("'deactivate' has no activation to close", statement.Location, "name the participant: 'deactivate Alice'");
            AddChange(new LifeChange(((SequenceArrow)_events[open]).Ends.To, LifeAction.Deactivate, null), statement.Location);
            return;
        }

        var name = reader.ReadName() ?? throw Error($"'{word}' needs a participant", statement.Location, $"write for example '{word} Alice'");
        var fill = ReadFill(reader);
        if (!reader.AtEnd)
        {
            throw Error($"'{Shorten(reader.Rest)}' is not expected after '{word} {Shorten(name.Text)}'", reader.Location, $"write '{word}' and the name alone");
        }

        var action = word switch
        {
            "activate" => LifeAction.Activate,
            "deactivate" => LifeAction.Deactivate,
            _ => LifeAction.Destroy,
        };
        AddChange(new LifeChange(Participant(name.Text, statement.Location), action, fill), statement.Location);
    }

    /// <summary>
    ///     Reads the colors of an activation: its fill, and a second one for its lines, which PlantUML reads and does not
    ///     draw.
    /// </summary>
    /// <param name="reader">The reader after the name.</param>
    /// <returns>The fill, or null when there is none.</returns>
    private static Rgba32? ReadFill(StatementReader reader)
    {
        if (!reader.TryReadColor(out var fill))
        {
            return null;
        }

        reader.TryReadColor(out _);
        return fill;
    }

    /// <summary>
    ///     Reads <c>autoactivate on</c> or <c>autoactivate off</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadAutoactivate(SourceStatement statement)
    {
        var reader = new StatementReader(statement, "autoactivate".Length);
        var on = reader.TryReadWord("on");
        if ((!on && !reader.TryReadWord("off")) || !reader.AtEnd)
        {
            throw Error($"'{Shorten(statement.Text)}' is not 'autoactivate on' or 'autoactivate off'", statement.Location, "write 'autoactivate on'");
        }

        _autoActivate = on;
    }

    /// <summary>
    ///     Reads <c>return [label]</c>: a dotted reply to the sender of the innermost activating message, which also ends
    ///     that activation (or a reply to the last message when no activation is open).
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadReturn(SourceStatement statement)
    {
        // (as in PlantUML, a color is a word with a text after it: 'return #123' and 'return ## a' have none)
        var reader = new StatementReader(statement, "return".Length);
        Rgba32? color = null;
        if (reader.Rest is ['#', var first, ..] && char.IsLetterOrDigit(first) && reader.Rest.Any(char.IsWhiteSpace) && reader.TryReadColor(out var parsed))
        {
            color = parsed;
        }

        var label = reader.Rest;
        CheckLabel(label, statement.Location);
        var deactivate = _activating.Count > 0;
        var origin = deactivate ? _activating[^1] : _previousMessage;
        if (origin < 0 || _events[origin] is not SequenceArrow source)
        {
            throw Error("'return' has no message to return to", statement.Location, "write 'return' after a message that activates its receiver ('A -> B ++')");
        }

        var style = source.Arrow with { Dotted = true, Color = color ?? source.Arrow.Color };
        SequenceArrow reply = source is SequenceBorderMessage border
            ? border with { FromBorder = !border.FromBorder, Short = false }
            : (SequenceMessage)source with { From = source.Ends.To, To = source.Ends.From, MoreReceivers = [], Creates = false };

        // (as in PlantUML, only a reply between two participants stands beside the row before it)
        var beside = _withPrevious && reply is SequenceMessage;
        AddMessage(reply with { Label = label, Arrow = style, Number = _number.Next(), Hidden = false, WithPrevious = beside, Location = statement.Location });
        if (deactivate)
        {
            AddChange(new LifeChange(source.Ends.To, LifeAction.Deactivate, null), statement.Location);
        }
    }

    /// <summary>
    ///     Reads <c>autonumber [start] [step] ["format"]</c> (<c>start</c> may have levels: <c>1.1.1</c>),
    ///     <c>autonumber stop</c>, <c>autonumber resume [step] ["format"]</c>, and <c>autonumber inc [level]</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadAutonumber(SourceStatement statement)
    {
        var reader = new StatementReader(statement, "autonumber".Length);
        var drawn = true;
        if (reader.TryReadWord("stop"))
        {
            _number.Stop();
        }
        else if (reader.TryReadWord("inc"))
        {
            char? level = reader.Rest is [var letter] && char.IsAsciiLetter(letter) && reader.TryReadChar(letter) ? letter : null;
            if (reader.AtEnd && !_number.Increment(level))
            {
                throw Error("there is no such level of the numbers", statement.Location, "start numbers with levels first: 'autonumber 1.1'");
            }
        }
        else if (reader.TryReadWord("resume"))
        {
            _number.Resume(reader.ReadInteger(), ReadFormat());
        }
        else
        {
            var start = reader.Rest.Split((char[]?)null, 2)[0];
            var step = 1;
            if (start.Length > 0 && char.IsAsciiDigit(start[0]))
            {
                reader.Skip(start.Length);
                step = reader.ReadInteger() ?? 1;
            }
            else
            {
                start = "1";
            }

            CheckLabel(start, statement.Location);
            drawn = _number.TryStart(start, step, ReadFormat());
        }

        if (!drawn || !reader.AtEnd)
        {
            throw Unsupported($"'{Shorten(statement.Text)}' is not drawn", statement.Location);
        }

        string? ReadFormat()
        {
            if (!reader.IsAtQuote || reader.ReadName() is not { } format)
            {
                return null;
            }

            CheckLabel(format.Text, statement.Location);
            return format.Text;
        }
    }

    /// <summary>
    ///     Reads a note: <c>note left|right [[of] X] [#color] : text</c>, <c>note over X[, Y] : text</c>,
    ///     <c>note across : text</c>, <c>note top|bottom : text</c>, or the same without a colon and the text on the following
    ///     lines up to <c>end note</c>. Stereotypes before and after the position, and an address after the color, are not
    ///     drawn.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="statement">The statement, without an <c>&amp;</c> or a slash before it.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadNote(int index, SourceStatement statement)
    {
        var word = DiagramDetector.FirstWord(statement.Text);
        var shape = word.ToLowerInvariant() switch
        {
            "hnote" => NoteShape.Hexagon,
            "rnote" => NoteShape.Box,
            _ => NoteShape.Note,
        };
        var reader = new StatementReader(statement, word.Length);
        reader.ReadStereotypes();
        var note = ReadNotePlace(reader, statement, shape);
        reader.ReadStereotypes();
        var colors = reader.ReadColors();
        reader.SkipAddress();
        string text;
        var label = reader.ReadLabel();
        if (label is not null && reader.ConsumedColon)
        {
            text = label;
        }
        else if (reader.AtEnd)
        {
            var first = index;
            (text, index) = ReadBlock(index, note.OnMessage ? DiagramDetector.NoteAtStatementCloser : "end note", "the note");
            if (!note.OnMessage && index == first + 1)
            {
                // (as in PlantUML, a note at participants without a line is no note, but it names its participants)
                return index;
            }
        }
        else
        {
            throw Error($"'{Shorten(reader.Rest)}' is not expected in a note", reader.Location, "write the text after a colon, or on the next lines up to 'end note'");
        }

        // (PlantUML draws no line style at a note)
        note = note with
        {
            Text = WithNumber(text, statement.Location),
            Colors = colors is null ? null : colors with { Pattern = null },
            WithPrevious = _withPrevious,
            Location = statement.Location,
        };
        if (note.OnMessage)
        {
            // (this moves no message, and nothing else that has its index kept)
            _events.Insert(_noteTarget + 1 + _notesAtTarget++, note);
            return index;
        }

        if (_isMerged && _events is [.., SequenceNote { OnMessage: false } before])
        {
            // (as in PlantUML, notes that share a row stand beside nothing else, and part the message before them from the
            // life changes after them)
            _lastMessage = -1;
            _events[^1] = before with { WithPrevious = false };
            note = note with { WithPrevious = false, IsMerged = true };
        }

        Add(note);
        return index;
    }

    /// <summary>
    ///     Reads where a note is drawn.
    /// </summary>
    /// <param name="reader">The reader after the keyword.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="shape">The outline of the keyword.</param>
    /// <returns>The note without its text.</returns>
    private SequenceNote ReadNotePlace(StatementReader reader, SourceStatement statement, NoteShape shape)
    {
        if (reader.TryReadWord("over"))
        {
            var a = reader.ReadName() ?? throw Error("'note over' needs a participant", reader.Location, "write for example 'note over Alice : text'");
            var first = Participant(a.Text, statement.Location);
            if (!reader.TryReadChar(','))
            {
                return new SequenceNote(NotePosition.Over, first, first, string.Empty, shape);
            }

            var b = reader.ReadName() ?? throw Error("'note over A,' needs a second participant", reader.Location, "write for example 'note over Alice, Bob : text'");
            return new SequenceNote(NotePosition.Over, first, Participant(b.Text, statement.Location), string.Empty, shape) { IsSeveral = true };
        }

        if (reader.TryReadWord("across"))
        {
            if (_withPrevious || _isMerged)
            {
                throw Error("a note across all participants cannot stand beside the statement before it", statement.Location, $"remove the '{(_withPrevious ? '&' : '/')}' before it");
            }

            // (it is over the participants that come later too)
            _across ??= statement.Location;
            return new SequenceNote(NotePosition.Over, -1, -1, string.Empty, shape) { IsSeveral = true, IsAcross = true };
        }

        var position = reader.TryReadWord("left") ? NotePosition.Left
            : reader.TryReadWord("right") ? NotePosition.Right
            : reader.TryReadWord("top") ? NotePosition.Top
            : reader.TryReadWord("bottom") ? NotePosition.Bottom
            : throw Error("a note needs a position: left, right, top, bottom, over, or across", reader.Location, "write for example 'note left of Alice : text'");
        if (position is NotePosition.Left or NotePosition.Right)
        {
            var hasOf = reader.TryReadWord("of");
            if (reader.ReadName() is { } name)
            {
                var participant = Participant(name.Text, statement.Location);
                return new SequenceNote(position, participant, participant, string.Empty, shape);
            }

            if (hasOf)
            {
                throw Error("'of' needs a participant", reader.Location, "write for example 'note left of Alice : text'");
            }
        }

        return NoteAtStatement(position, shape, statement);
    }

    /// <summary>
    ///     Places a note without a participant: it belongs to the last message, reference, or end of a group.
    /// </summary>
    /// <param name="position">The position that is written.</param>
    /// <param name="shape">The outline of the keyword.</param>
    /// <param name="statement">The statement.</param>
    /// <returns>The note without its text.</returns>
    private SequenceNote NoteAtStatement(NotePosition position, NoteShape shape, SourceStatement statement)
    {
        if (_withPrevious || _isMerged)
        {
            throw Error(
                $"a note without a participant cannot stand beside the statement before it with '{(_isMerged ? '/' : '&')}'",
                statement.Location,
                "write 'note left' alone, or '& note left of Alice : text'");
        }

        if (_noteTarget < 0)
        {
            throw Error("a note without a participant must follow a message", statement.Location, "write 'note left of Alice : text'");
        }

        // (PlantUML draws nothing for these)
        var isBeside = position is NotePosition.Left or NotePosition.Right;
        var target = _events[_noteTarget];
        if (target is SequenceGroupElse)
        {
            throw Error("a note cannot stand at a new section of a group", statement.Location, "write it after a message, or 'note left of Alice : text'");
        }

        if (target is not SequenceArrow && !isBeside)
        {
            throw Error("only a message can have a note above or below it", statement.Location, "write 'note left' or 'note right'");
        }

        if (target is SequenceBorderMessage border)
        {
            // The arrow of a border message takes one side of its participant, so the note is on the other one, as in PlantUML
            position = border.Left ? NotePosition.Right : NotePosition.Left;
        }
        else if (target is SequenceMessage message && (message.IsSelf || !isBeside))
        {
            // (as in PlantUML, a note beside a loop, or above or below a message, is always a sheet)
            shape = NoteShape.Note;
        }

        var (first, last) = target switch
        {
            SequenceArrow arrow => arrow.Ends,
            SequenceReference reference => (reference.First, reference.Last),
            _ => (-1, -1),
        };
        return new SequenceNote(position, first, last, string.Empty, shape) { OnMessage = true };
    }

    /// <summary>
    ///     Reads the lines of a text block up to its closing keyword.
    /// </summary>
    /// <param name="index">The index of the opening statement.</param>
    /// <param name="closer">The closing keyword.</param>
    /// <param name="what">What the block is, for the error.</param>
    /// <returns>The text (lines joined with line feeds) and the index of the closing statement.</returns>
    private (string Text, int Index) ReadBlock(int index, string closer, string what)
    {
        var i = index + 1;
        while (i < _statements.Count && !DiagramDetector.IsCloser(_statements[i].Text, closer))
        {
            i++;
        }

        if (i >= _statements.Count)
        {
            throw Error($"{what} is not closed", _statements[index].Location, $"close it with '{(closer == DiagramDetector.ParticipantCloser ? "]" : closer)}'");
        }

        return (SourceStatement.JoinLines(SourceStatement.BlockLines(_statements, index + 1, i, closer)), i);
    }

    /// <summary>
    ///     Reads a group start: <c>alt|opt|loop|par|break|critical [#color] [condition]</c>,
    ///     <c>group [#color] [title] [[condition]]</c>, or <c>partition [#color] title</c>. A color glued to the keyword is
    ///     the one of the header.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="word">The keyword in lower case.</param>
    private void ReadGroup(SourceStatement statement, string word)
    {
        if (_groups.Count >= _limits.MaxNestingDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the groups nest more than {_limits.MaxNestingDepth} deep"),
                statement.Location,
                "nest fewer groups, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
        }

        var start = word.Length;
        Rgba32? header = null;
        if (start < statement.Text.Length && statement.Text[start] == '#')
        {
            header = ReadGroupColor(statement, ref start);
        }

        var (fill, label) = ReadGroupText(statement, start);
        var keyword = word;
        if (word == "partition")
        {
            keyword = label ?? throw Error("a partition needs a title", statement.Location, "write for example 'partition Orders'");
            label = null;
        }
        else if (word == "group" && label is not null)
        {
            // (PlantUML keeps the space before the bracket, which widens the tab)
            var open = StartOfCondition(label);
            (keyword, label) = open < 0 ? (label, null) : (label[..open], label[(open + 1)..^1]);
        }

        Add(new SequenceGroupStart(keyword, label)
        {
            Fill = fill,
            HeaderFill = header,
            IsPartition = word == "partition",
            WithPrevious = _withPrevious || word == "par2",
            Location = statement.Location,
        });
        _groups.Add((word, statement.Location));
    }

    /// <summary>
    ///     Finds the bracket that starts the condition of a <c>group</c>, as PlantUML does: only a text that ends with
    ///     <c>]</c> has one, and it comes after the address (<c>[[...]]</c>) in the title.
    /// </summary>
    /// <param name="text">The text after the keyword.</param>
    /// <returns>The index of the bracket, or -1.</returns>
    private static int StartOfCondition(string text)
    {
        if (!text.EndsWith(']'))
        {
            return -1;
        }

        var last = text.LastIndexOf('[');
        var address = last > 0 ? text.LastIndexOf("]]", last - 1, StringComparison.Ordinal) : -1;
        return address >= 0 && text.IndexOf("[[", StringComparison.Ordinal) is >= 0 and var open && open + 2 <= address
            ? text.IndexOf('[', address + 2)
            : text.IndexOf('[', StringComparison.Ordinal);
    }

    /// <summary>
    ///     Reads the color and the text after a group keyword and the color glued to it. As in PlantUML, only one word is a
    ///     color, and a blank follows it: <c># text</c> and <c>#red/blue</c> are texts.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index after the keyword.</param>
    /// <returns>The fill (or null) and the text (or null when there is none).</returns>
    private (Rgba32? Fill, string? Label) ReadGroupText(SourceStatement statement, int start)
    {
        var text = statement.Text;
        if (start < text.Length && !char.IsWhiteSpace(text[start]))
        {
            throw Error($"'{Shorten(text[start..])}' is not expected here", statement.Locate(start), "leave a space after the keyword");
        }

        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        Rgba32? fill = null;
        if (start < text.Length && text[start] == '#' && EndOfColorWord(text, start) is var end && end > start + 1
            && (end == text.Length || char.IsWhiteSpace(text[end])))
        {
            fill = ReadGroupColor(statement, ref start);
        }

        var label = text[start..].Trim();
        CheckLabel(label, statement.Location);
        return (fill, label.Length == 0 ? null : label);
    }

    /// <summary>
    ///     Reads the one word of a color of a group.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="index">The index of the hash; advanced past the word.</param>
    /// <returns>The color.</returns>
    /// <exception cref="PlantUmlException">Thrown when it is no color.</exception>
    private static Rgba32 ReadGroupColor(SourceStatement statement, ref int index)
    {
        var end = EndOfColorWord(statement.Text, index);
        var token = statement.Text[index..end];
        if (!SkinParams.TryParseColor(token, out var color))
        {
            throw Error($"'{Shorten(token)}' is not a color", statement.Locate(index), "write a color such as #LightBlue or #E0E0FF");
        }

        index = end;
        return color;
    }

    /// <summary>
    ///     Finds the end of the word after a hash.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="hash">The index of the hash.</param>
    /// <returns>The index after the word.</returns>
    private static int EndOfColorWord(string text, int hash)
    {
        var end = hash + 1;
        while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] == '_'))
        {
            end++;
        }

        return end;
    }

    /// <summary>
    ///     Reads <c>else [#color] [condition]</c>, or <c>also</c>, which is the same.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="word">The keyword in lower case.</param>
    private void ReadElse(SourceStatement statement, string word)
    {
        if (_groups.Count == 0)
        {
            throw Error($"'{word}' is outside a group", statement.Location, $"write '{word}' between 'alt' and 'end'");
        }

        var (fill, label) = ReadGroupText(statement, word.Length);
        Add(new SequenceGroupElse(label) { Fill = fill, WithPrevious = _groups[^1].Keyword == "par2", Location = statement.Location });
    }

    /// <summary>
    ///     Reads <c>end</c> (closing a group) or <c>end box</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadEnd(SourceStatement statement)
    {
        var rest = statement.Text[3..].Trim().ToLowerInvariant();
        if (rest == "box" && !_withPrevious)
        {
            CloseBox(statement);
            return;
        }

        if (rest.Length > 0 && !GroupKeywords.Contains(rest))
        {
            throw Error($"'{Shorten(statement.Text)}' does not close anything", statement.Location, "write 'end' to close a group or 'end box' to close a box");
        }

        if (_groups.Count == 0)
        {
            throw Error("'end' has no group to close", statement.Location, "remove the 'end', or open a group with 'alt', 'loop', ...");
        }

        _groups.RemoveAt(_groups.Count - 1);
        Add(new SequenceGroupEnd { Location = statement.Location });
    }

    /// <summary>
    ///     Reads <c>box ["title"] [#color]</c>, which may stand in another box. A stereotype after a title in quotes is not
    ///     drawn.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadBox(SourceStatement statement)
    {
        var depth = _openBox < 0 ? 0 : _boxes[_openBox].Depth + 1;
        if (depth >= _limits.MaxNestingDepth)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the boxes nest more than {_limits.MaxNestingDepth} deep"),
                statement.Location,
                "nest fewer boxes, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");
        }

        // As in PlantUML, a title in quotes is all but a stereotype and a color; in any other title the quotes are drawn
        var reader = new StatementReader(statement, "box".Length);
        string? title = reader.Rest;
        Rgba32? fill = null;
        var quoted = reader.IsAtQuote ? reader.ReadName()?.Text : null;
        if (quoted is not null)
        {
            reader.ReadStereotypes();
        }

        if ((quoted is not null || title.Length == 0 || title[0] == '#') && (reader.Rest.Length == 0 || reader.Rest[0] == '#'))
        {
            title = quoted;
            fill = reader.ReadColors()?.Back;
            if (!reader.AtEnd)
            {
                throw Error($"'{Shorten(reader.Rest)}' is not expected after the color of a box", reader.Location, "write the title first: 'box \"title\" #LightBlue'");
            }
        }
        else if (DiagramDetector.ColorsAtEnd(title) is var hash and > 0)
        {
            // (another title runs up to a trailing color; PlantUML keeps the space between them, which moves the title)
            var at = hash;
            fill = ElementColors.Read(title, ref at, statement.Location)?.Back;
            title = title[..hash];
        }

        if (title is not null)
        {
            CheckLabel(title, statement.Location);
        }

        if (_boxes.Count >= _limits.MaxNodes)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} boxes"),
                statement.Location,
                "split the diagram, or raise PlantUmlLimits.MaxNodes when the source is trusted");
        }

        _boxes.Add((title, fill, _openBox, depth, statement.Location));
        _openBox = _boxes.Count - 1;
    }

    /// <summary>
    ///     Closes the innermost open box.
    /// </summary>
    /// <param name="statement">The <c>end box</c> statement.</param>
    private void CloseBox(SourceStatement statement)
    {
        if (_openBox < 0)
        {
            throw Error("'end box' has no box to close", statement.Location, "open a box with 'box \"title\"' first");
        }

        _openBox = _boxes[_openBox].Parent;
    }

    /// <summary>
    ///     Reads the statements that hide or show the foot boxes, the participants that nothing names, or the stereotypes of
    ///     all participants.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is one.</returns>
    private bool TryReadHideShow(SourceStatement statement)
    {
        var text = statement.Text;
        switch (SvekSyntax.Compact(text))
        {
            case "hide footbox" or "footbox" or "footbox off":
                _hideFootbox = true;
                return true;
            case "show footbox" or "footbox on":
                _hideFootbox = false;
                return true;
            case "hide unlinked" or "hide @unlinked":
                _hideUnlinked = statement.Location;
                return true;
            case "show unlinked" or "show @unlinked":
                _hideUnlinked = null;
                return true;
        }

        // (As in PlantUML, the names before 'stereotype' count for nothing, and a participant has no other portion)
        if (!CommonStatements.HidesPortion(text, out var ofStereotypes))
        {
            return false;
        }

        _hideStereotypes = ofStereotypes ? text.StartsWith("hide", StringComparison.OrdinalIgnoreCase) : _hideStereotypes;
        return true;
    }

    /// <summary>
    ///     A name read from a statement: its text and whether it was quoted.
    /// </summary>
    /// <param name="Text">The text, without quotes.</param>
    /// <param name="Quoted">Whether it was quoted.</param>
    /// <param name="Start">The index of its first character, or of its quote, in the statement.</param>
    private sealed record Name(string Text, bool Quoted, int Start);

    /// <summary>
    ///     Reads the parts of one statement from left to right.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="start">The index to start at.</param>
    private sealed class StatementReader(SourceStatement statement, int start)
    {
        /// <summary>The text.</summary>
        private readonly string _text = statement.Text;

        /// <summary>The current index.</summary>
        private int _pos = start;

        /// <summary>
        ///     Gets a value indicating whether only white space is left.
        /// </summary>
        public bool AtEnd
        {
            get
            {
                SkipSpace();
                return _pos >= _text.Length;
            }
        }

        /// <summary>
        ///     Gets a value indicating whether a quote is next, without a copy of the rest.
        /// </summary>
        public bool IsAtQuote => !AtEnd && _text[_pos] == '"';

        /// <summary>
        ///     Gets the rest of the statement, trimmed.
        /// </summary>
        public string Rest => _pos >= _text.Length ? string.Empty : _text[_pos..].Trim();

        /// <summary>
        ///     Gets the location of the current index.
        /// </summary>
        public PlantUmlLocation Location => statement.Locate(_pos);

        /// <summary>
        ///     Gets a value indicating whether <see cref="ReadLabel"/> consumed a colon.
        /// </summary>
        public bool ConsumedColon { get; private set; }

        /// <summary>
        ///     Reads a name: a quoted text, or a run of letters, digits, and <c>_ . @ $</c>.
        /// </summary>
        /// <returns>The name, or null when there is none.</returns>
        public Name? ReadName()
        {
            SkipSpace();
            if (_pos >= _text.Length)
            {
                return null;
            }

            if (_text[_pos] == '"')
            {
                var close = _text.IndexOf('"', _pos + 1);
                if (close < 0)
                {
                    return null;
                }

                var quoted = new Name(_text[(_pos + 1)..close], true, _pos);
                _pos = close + 1;
                return quoted;
            }

            var begin = _pos;
            while (_pos < _text.Length && SequenceMessageSyntax.IsNameChar(_text[_pos]))
            {
                _pos++;
            }

            return _pos > begin ? new Name(_text[begin.._pos], false, begin) : null;
        }

        /// <summary>
        ///     Reads a keyword when it is next (followed by a non-letter).
        /// </summary>
        /// <param name="word">The keyword.</param>
        /// <returns>True when it was read.</returns>
        public bool TryReadWord(string word)
        {
            SkipSpace();
            if (string.Compare(_text, _pos, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0)
            {
                return false;
            }

            var end = _pos + word.Length;
            if (end < _text.Length && char.IsAsciiLetterOrDigit(_text[end]))
            {
                return false;
            }

            _pos = end;
            return true;
        }

        /// <summary>
        ///     Reads a character when it is next.
        /// </summary>
        /// <param name="c">The character.</param>
        /// <returns>True when it was read.</returns>
        public bool TryReadChar(char c)
        {
            SkipSpace();
            if (_pos < _text.Length && _text[_pos] == c)
            {
                _pos++;
                return true;
            }

            return false;
        }

        /// <summary>
        ///     Skips characters.
        /// </summary>
        /// <param name="count">How many.</param>
        public void Skip(int count)
        {
            SkipSpace();
            _pos += count;
        }

        /// <summary>
        ///     Reads a whole number.
        /// </summary>
        /// <returns>The number, or null when there is none.</returns>
        public int? ReadInteger()
        {
            SkipSpace();
            var begin = _pos;
            if (_pos < _text.Length && _text[_pos] == '-')
            {
                _pos++;
            }

            while (_pos < _text.Length && char.IsAsciiDigit(_text[_pos]))
            {
                _pos++;
            }

            if (int.TryParse(_text.AsSpan(begin, _pos - begin), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            _pos = begin;
            return null;
        }

        /// <summary>
        ///     Reads colors with their names (<c>#red;line:blue</c>) when a <c>#</c> is next.
        /// </summary>
        /// <returns>The colors, or null.</returns>
        /// <exception cref="PlantUmlException">Thrown when a part is no color and no line style.</exception>
        public ElementColors? ReadColors()
        {
            SkipSpace();
            return ElementColors.Read(_text, ref _pos, Location);
        }

        /// <summary>
        ///     Reads a <c>#color</c> token when one is next, with the look that may follow it (<c>#red;line:blue</c>),
        ///     which is not drawn.
        /// </summary>
        /// <param name="color">Receives the color.</param>
        /// <param name="single">Whether a look after the color is refused, as PlantUML does at a participant.</param>
        /// <returns>True when a color was read; false when the next character is no <c>#</c>.</returns>
        /// <exception cref="PlantUmlException">Thrown when the token is not a color.</exception>
        public bool TryReadColor(out Rgba32 color, bool single = false)
        {
            color = default;
            SkipSpace();
            if (_pos >= _text.Length || _text[_pos] != '#')
            {
                return false;
            }

            var end = DiagramDetector.EndOfColor(_text, _pos);
            var token = _text[_pos..end];
            if (!SkinParams.TryParseColor(single ? token : token.Split(';')[0], out color))
            {
                throw Error($"'{Shorten(token)}' is not a color", Location, "write a color such as #LightBlue or #E0E0FF");
            }

            _pos = end;
            return true;
        }

        /// <summary>
        ///     Reads stereotypes when they are next.
        /// </summary>
        /// <returns>The texts between the brackets, not trimmed.</returns>
        public IReadOnlyList<string> ReadStereotypes() => Stereotype.ReadNames(_text, ref _pos, trim: false);

        /// <summary>
        ///     Passes over an address when one is next.
        /// </summary>
        /// <returns>True when there was one.</returns>
        public bool SkipAddress() => SvekSyntax.SkipAddress(_text, ref _pos);

        /// <summary>
        ///     Reads an address when one is next.
        /// </summary>
        /// <returns>The address as it is written, or null.</returns>
        public string? ReadAddress()
        {
            var start = _pos;
            return SkipAddress() ? _text[start.._pos].Trim() : null;
        }

        /// <summary>
        ///     Reads a label: the rest after a colon, or nothing when the statement ends.
        /// </summary>
        /// <returns>The label (empty when there is none), or null when something else is next.</returns>
        public string? ReadLabel()
        {
            SkipSpace();
            if (_pos >= _text.Length)
            {
                return string.Empty;
            }

            if (_text[_pos] != ':')
            {
                return null;
            }

            ConsumedColon = true;
            var label = _text[(_pos + 1)..].Trim();
            _pos = _text.Length;
            return label;
        }

        /// <summary>
        ///     Skips white space.
        /// </summary>
        private void SkipSpace()
        {
            while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos]))
            {
                _pos++;
            }
        }
    }
}

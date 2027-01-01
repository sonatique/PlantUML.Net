// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.State;

/// <summary>
///     The statements of <see cref="StateParser"/>: declarations, descriptions, transitions, composite states and their
///     regions, notes, and the common statements.
/// </summary>
internal sealed partial class StateParser
{
    /// <summary>The stereotypes that make a state a pseudo-state (PlantUML's <c>Stereogroup.getLeafType</c>).</summary>
    private static readonly Dictionary<string, StateKind> PseudoStereotypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["choice"] = StateKind.Choice,
        ["fork"] = StateKind.ForkJoin,
        ["join"] = StateKind.ForkJoin,
        ["start"] = StateKind.Start,
        ["junction"] = StateKind.Junction,
        ["end"] = StateKind.End,
        ["history"] = StateKind.History,
        ["history*"] = StateKind.DeepHistory,
    };

    /// <summary>The stereotypes of what stands on the border of a composite state (PlantUML's <c>EntityPosition</c>).</summary>
    private static readonly Dictionary<string, StateKind> BorderStereotypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["entryPoint"] = StateKind.EntryPoint,
        ["exitPoint"] = StateKind.ExitPoint,
        ["inputPin"] = StateKind.InputPin,
        ["outputPin"] = StateKind.OutputPin,
        ["expansionInput"] = StateKind.ExpansionInput,
        ["expansionOutput"] = StateKind.ExpansionOutput,
    };

    /// <summary>
    ///     Reads one statement (and the lines of its block).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadStatement(int index)
    {
        var statement = _statements[index];
        var text = statement.Text;
        if (SkinParams.TryRead(_statements, ref index, _skin, _limits))
        {
            return index;
        }

        if (text == "}" || IsEndState(text))
        {
            ReadEachTime(Close, statement);
            return index;
        }

        if (IsConcurrentSeparator(text))
        {
            ReadConcurrentSeparator(statement);
            return index;
        }

        if (SvekSyntax.Compact(text) is "hide empty description" or "show empty description")
        {
            _hideEmptyDescription = SvekSyntax.FirstWord(text) == "hide";
            return index;
        }

        // (As in PlantUML, 'title : x' describes a state of that name, and 'title --> B' is a transition from it)
        var word = SvekSyntax.FirstWord(text);
        var isName = DiagramDetector.PageKeywords.Contains(word)
            && (text.AsSpan(word.Length).TrimStart().StartsWith(":") || SvekSyntax.IsTransitionAfterPageWord(text));
        if (!isName && _common.TryRead(_statements, ref index))
        {
            return index;
        }

        if (SvekSyntax.TryReadDirection(text, out var direction))
        {
            _rankDir = direction;
            return index;
        }

        if (ReadKeywordStatement(index, word) is { } last)
        {
            return last;
        }

        // (As in PlantUML, 'hide -->A' is a transition from a state of that name, and 'hide *.A' is not)
        var hides = word is "hide" or "show" && SvekVisibility.IsStatement(text) && !SvekSyntax.IsTransitionAfterPageWord(text);
        if (!hides && !SvekSyntax.IsTextOfDottedName(text, spaces: false) && SvekSyntax.TryReadLink(statement, out var transition))
        {
            ReadTransition(statement, transition);
            return index;
        }

        if (TryReadDescription(statement) || _visibility.TryRead(statement, _names.PrefixIn(CurrentPlace)))
        {
            return index;
        }

        if (word is "hide" or "show")
        {
            throw SvekSyntax.VisibilityError(statement);
        }

        var circle = text.IndexOf(">o ", StringComparison.Ordinal);
        if (circle > 0 && text.AsSpan(0, circle) is var arrow && arrow.Contains('-') && !arrow.Contains(':'))
        {
            throw Unsupported("the circle at the end of a transition is not drawn", statement.Location);
        }

        throw CommonStatements.Mistake(statement) ?? Error(
            $"'{Shorten(text)}' is not a state diagram statement",
            statement.Location,
            "declare a state with 'state Name', a description with 'Name : text', and a transition with 'A --> B : event'");
    }

    /// <summary>
    ///     Reads a statement that starts with a keyword of the state diagram.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="word">The first word, in lower case.</param>
    /// <returns>The index of the last statement read, or null when the statement does not start with such a keyword.</returns>
    private int? ReadKeywordStatement(int index, string word)
    {
        var statement = _statements[index];
        var text = statement.Text;

        // (As in PlantUML, 'hide --> A' is a transition from a state of that name; 'remove --> A' is not)
        if (word is not ("remove" or "restore") && SvekSyntax.IsTransitionAfterPageWord(text))
        {
            return null;
        }

        switch (word)
        {
            case "state" when text.Length > 5 && (char.IsWhiteSpace(text[5]) || SvekSyntax.IsQuote(text[5])):
                ReadEachTime(ReadState, statement);
                return index;
            case "frame" when OpensFrame(text):
                ReadEachTime(ReadFrame, statement);
                return index;
            case "note":
                return ReadNote(index);
            case "hide" or "show" when SvekPortionStatement.Read(text) is not null:
                // (a state has no portions, and PlantUML never draws its stereotypes)
                return index;
            case "remove" or "restore" when _visibility.TryRead(statement, _names.PrefixIn(CurrentPlace)):
                return index;
            case "set" when !text.AsSpan(word.Length).TrimStart().StartsWith(":"):
                _names.Separator = NameSeparator.Read(statement);
                return index;
            case "json" or "map" when DiagramDetector.DeclaresTable(text):
                return MixedElements.ReadTable(
                    _statements,
                    index,
                    _limits,
                    (name, reuse) => PlaceOf(CurrentPlace, name, reuse, statement.Location),
                    (place, table) => Create(place, table.Display, StateKind.Table, statement.Location, declares: true).Table = table);
            case "url" when SvekSyntax.TryReadUrl(statement, name => PlaceOfUse(CurrentPlace, name.Text, statement.Location).Data is not null):
                return index;
            case "newpage":
                throw Unsupported($"'{word}' is not drawn", statement.Location);
        }

        return null;
    }

    /// <summary>
    ///     Decides whether a statement closes a composite state with <c>end state</c> (or <c>endstate</c>).
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>True when it does.</returns>
    private static bool IsEndState(string text)
    {
        var compact = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
        return compact is "end state" or "endstate";
    }

    /// <summary>
    ///     Decides whether a statement is a concurrent separator: two or more <c>-</c>, or two or more <c>|</c>.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>True when it is.</returns>
    internal static bool IsConcurrentSeparator(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Length >= 2 && (text.All(c => c == '-') || text.All(c => c == '|'));
    }

    /// <summary>
    ///     Closes the innermost composite state.
    /// </summary>
    /// <param name="statement">The closing statement.</param>
    /// <exception cref="PlantUmlException">Thrown when no composite state is open.</exception>
    private void Close(SourceStatement statement)
    {
        if (_open.Count == 0)
        {
            throw Error($"'{Shorten(statement.Text)}' closes no composite state", statement.Location, "remove it, or open a composite state with 'state Name {'");
        }

        _open.RemoveAt(_open.Count - 1);
    }

    /// <summary>
    ///     Reads a concurrent separator: a new region of the innermost composite state (stacked after <c>--</c>, side by
    ///     side after <c>||</c>, as the first separator of the composite state says), or of the diagram, whose regions lie
    ///     beside each other.
    /// </summary>
    /// <param name="statement">The statement.</param>
    private void ReadConcurrentSeparator(SourceStatement statement)
    {
        var (composite, place) = _open.Count == 0 ? (null, _top) : (_open[^1].Composite, _open[^1].Place);
        if (composite is { Concurrency: ClusterConcurrency.None })
        {
            composite.Concurrency = statement.Text[0] == '-' ? ClusterConcurrency.Stacked : ClusterConcurrency.SideBySide;
        }

        _concurrentCount++;
        // (no name has a line feed)
        var name = "CONC" + _concurrentCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
        place = _names.Child(_concurrentRegions.ContainsKey(place) ? place.Parent! : place, name + "\n", name);
        var region = new StateRegion(composite, composite?.Regions.Count ?? ++_topRegionCount) { KnownName = place.KnownName };
        composite?.Regions.Add(region);
        _concurrentRegions.Add(place, region);
        _separated.Add((place, region, statement.Location, _position));

        void Enter()
        {
            if (_open.Count == 0)
            {
                _top = place;
            }
            else
            {
                _open[^1] = _open[^1] with { Place = place };
            }
        }

        // (as in PlantUML, which finds a region by its number, it stays this one, also when the block is another state's)
        Enter();
        ReadAgain(Enter);
    }

    /// <summary>
    ///     Reads a state declaration: <c>state Name</c>, <c>state "Display" as Name</c>, <c>state Name as "Display"</c>,
    ///     or <c>state "Display"</c>, followed by tags (<c>$x</c>), stereotypes, colors (<c>#back</c>,
    ///     <c>##line</c>), and a block opener (<c>{</c> or <c>begin</c>) or a description after a colon.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the declaration cannot be read.</exception>
    private void ReadState(SourceStatement statement)
    {
        var text = statement.Text;
        var i = 5;
        SvekSyntax.SkipSpaces(text, ref i);
        var (name, display) = ReadStateName(statement, ref i);
        CheckLabel(display, statement.Location);
        var place = PlaceOf(CurrentPlace, name, reuse: true, statement.Location);
        var isNew = place.Data is null;
        var element = StateAt(place, statement.Location, declares: true);

        // Stereotypes: a pseudo-state kind, which only a new state takes, a symbol, colors, or a label (not drawn by
        // PlantUML either)
        var tags = new List<string>();
        var tagged = SvekSyntax.ReadTags(text, ref i, tags, needsText: false);
        var start = i;
        var stereotypes = Stereotype.ReadNames(text, ref i);
        SvekSyntax.ReadTags(text, ref i, tagged ? [] : tags, needsText: false);
        foreach (var stereotype in stereotypes)
        {
            CheckLabel(stereotype, statement.Location);
        }

        // What follows the colors: nothing, a block opener, or a description
        SvekSyntax.SkipAddress(text, ref i);
        var colors = Stereotype.ReadColors(stereotypes, ElementColors.Read(text, ref i, statement.Locate(i)), statement, start);
        var rest = text[i..].Trim();

        // As in PlantUML, a later reading gives the shown name and the kind of a declaration without a block only to a state
        // that it makes, and no stereotypes, colors, tags or description: hide and remove do not find it by them. The opener
        // of a block gives all that it has in each reading, so it wins over the declarations after it
        var opens = IsOpener(rest);
        if (opens || isNew || !_isReadAgain)
        {
            element.Display = display ?? (opens ? element.Display : place.Name);
            element.Kind = isNew && stereotypes.Count > 0 && PseudoStereotypes.TryGetValue(stereotypes[0], out var kind) ? kind : element.Kind;

            // (a name in quotes that no transition can write is a text)
            var isText = display is null ? name.Any(c => !char.IsLetterOrDigit(c) && c is not ('_' or '.' or ':')) : display != place.Name;
            element.DisplayLocation = isText && !IsBlank(element.Display) ? statement.Location : null;
        }

        if (opens || !_isReadAgain)
        {
            element.Stereotypes = stereotypes;
            element.Colors = colors;
            element.Tags.AddRange(tags);
        }

        if (element.Table is { } table)
        {
            (table.Display, table.Stereotypes, table.Colors) = (element.Display, element.Stereotypes, element.Colors);
        }

        if (opens)
        {
            element.IsImplied = false;
            element.IsFrame = false;
            EnsureComposite(element, statement.Location);
            _open.Add((element, place, statement.Location));
            return;
        }

        DeclareWithParents(place, element, statement);
        if (!_isReadAgain && element.Region is null && stereotypes is [var symbol] && BorderStereotypes.ContainsKey(symbol))
        {
            throw Error($"<<{symbol}>> stands on the border of a composite state, and '{Shorten(place.Name)}' is in none", statement.Location, "declare it between 'state Name {' and '}'");
        }

        _lastNode = element;
        if (rest.Length == 0 || _isReadAgain)
        {
            return;
        }

        if (rest.StartsWith(':'))
        {
            AddDescription(element, statement, text.IndexOf(':', i) + 1);
            return;
        }

        throw Error($"'{Shorten(rest)}' cannot follow the state '{Shorten(element.Display)}'", statement.Locate(i), "write a description after a colon, or open a composite state with '{'");
    }

    /// <summary>
    ///     Notes that a state is declared without a block. As in PlantUML, that also declares the composite states around
    ///     it that only names made.
    /// </summary>
    /// <param name="place">The place of the state.</param>
    /// <param name="element">The state.</param>
    /// <param name="statement">The statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the state is in another concurrent region.</exception>
    private void DeclareWithParents(NamePlace<StateNode> place, StateElement element, SourceStatement statement)
    {
        if (element.Region != CurrentRegion && (element.Region is { IsConcurrent: true } || CurrentRegion is { IsConcurrent: true }))
        {
            throw Error($"the state '{Shorten(place.Name)}' is not in this concurrent region; it cannot be declared here", statement.Location, "give the state another name, or declare it in its own region");
        }

        element.IsImplied = false;
        for (var at = place.Parent; at?.Data is StateElement { IsImplied: true } parent; at = at.Parent)
        {
            parent.IsImplied = false;
        }
    }

    /// <summary>
    ///     Decides whether what follows a declaration opens its block.
    /// </summary>
    /// <param name="rest">What follows, without the white space around it.</param>
    /// <returns>True for <c>{</c> and <c>begin</c>.</returns>
    private static bool IsOpener(string rest) => rest == "{" || rest.Equals("begin", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Decides whether a statement opens a frame: the word, a name, and <c>{</c> or <c>begin</c> at the end (else
    ///     <c>frame</c> is the name of a state).
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>True when it does.</returns>
    internal static bool OpensFrame(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var i = 0;
        if (!SvekSyntax.TryKeyword(text, ref i, "frame") || i == text.Length || !char.IsWhiteSpace(text[i]))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return SvekSyntax.TryReadName(text, ref i, out var name) && name.Kind is SvekNameKind.Plain or SvekNameKind.Quoted
            && (text.EndsWith('{') || IsOpener(text[(text.LastIndexOfAny([' ', '\t']) + 1)..]));
    }

    /// <summary>
    ///     Reads the opener of a frame (PlantUML's <c>CommandCreatePackage2</c>): <c>frame Name [&lt;&lt;S&gt;&gt;]
    ///     [[[address]]] [#back] [##line] {</c>, also with <c>"Display" as Name</c> or <c>Name as "Display"</c>, and with
    ///     <c>begin</c> for the brace. The address is not drawn. A state that has the name becomes the frame and keeps
    ///     what is written in it.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the statement cannot be read, or a part of it is not drawn.</exception>
    private void ReadFrame(SourceStatement statement)
    {
        var text = statement.Text;
        var i = "frame".Length;
        SvekSyntax.SkipSpaces(text, ref i);
        var (name, display) = ReadStateName(statement, ref i);

        // Title <<S>> as Name
        IReadOnlyList<string> beforeAs = [];
        if (display is null)
        {
            var at = i;
            var read = Stereotype.ReadNames(text, ref at);
            var isNamed = read.Count > 0 && SvekSyntax.TryKeyword(text, ref at, "as");
            SvekSyntax.SkipSpaces(text, ref at);
            if (isNamed && SvekSyntax.TryReadName(text, ref at, out var second) && second.Kind == SvekNameKind.Plain)
            {
                SvekSyntax.SkipSpaces(text, ref at);
                (name, display, i, beforeAs) = (second.Text, name, at, read);
            }
        }

        CheckLabel(display, statement.Location);
        var place = PlaceOf(CurrentPlace, name, reuse: true, statement.Location);
        var takesTitle = place.Data is null or StateElement { IsImplied: true };
        var frame = StateAt(place, statement.Location, declares: true);
        frame.Display = takesTitle ? display ?? place.Name : frame.Display;
        frame.IsImplied = false;
        IReadOnlyList<string> stereotypes = [.. beforeAs, .. Stereotype.ReadNames(text, ref i)];
        foreach (var stereotype in stereotypes)
        {
            CheckLabel(stereotype, statement.Location);
        }

        SvekSyntax.SkipAddress(text, ref i);
        frame.Colors = ElementColors.Read(text, ref i, statement.Locate(i));
        var rest = text[i..].Trim();
        if (!IsOpener(rest))
        {
            throw Error($"'{Shorten(rest)}' cannot follow the frame '{Shorten(frame.Display)}'", statement.Locate(i), "open the frame with '{' at the end of the line, and close it with '}'");
        }

        EnsureComposite(frame, statement.Location);
        frame.IsFrame = frame.WasFrame = true;
        frame.Stereotypes = stereotypes.Count > 0 ? stereotypes : frame.Stereotypes;
        if (frame.Descriptions.Count > 0)
        {
            throw Unsupported($"the description of the {Called(frame)} is not drawn", statement.Location);
        }

        _open.Add((frame, place, statement.Location));
    }

    /// <summary>
    ///     Reads the name of a declared state.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index of the name; advanced past it and the white space after it.</param>
    /// <returns>The name that identifies the state and its display (or null for the name's).</returns>
    /// <exception cref="PlantUmlException">Thrown when there is no name, or two in quotes.</exception>
    private static (string Name, string? Display) ReadStateName(SourceStatement statement, ref int i)
    {
        var text = statement.Text;
        if (!SvekSyntax.TryReadName(text, ref i, out var first) || first.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted))
        {
            throw Error("the state needs a name", statement.Locate(i), "write for example 'state Idle' or 'state \"Long name\" as L'");
        }

        var at = i;
        SvekSyntax.SkipSpaces(text, ref at);
        string? display = null;
        string name;
        if (SvekSyntax.TryKeyword(text, ref at, "as"))
        {
            SvekSyntax.SkipSpaces(text, ref at);
            var start = at;
            if (!SvekSyntax.TryReadName(text, ref at, out var second) || second.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted))
            {
                throw Error("'as' needs a name", statement.Locate(at), "write for example 'state \"Long name\" as L'");
            }

            if (first.Kind == SvekNameKind.Quoted && second.Kind == SvekNameKind.Quoted)
            {
                throw SvekSyntax.TwoNamesInQuotes("state", statement.Locate(start));
            }

            SvekSyntax.EndAtTag(text, ref at, ref second);

            // "Display" as Name, or Name as "Display"
            (name, display) = first.Kind == SvekNameKind.Quoted
                ? (second.Text, first.Text)
                : (first.Text, second.Text);
            i = at;
        }
        else
        {
            SvekSyntax.EndAtTag(text, ref i, ref first);
            name = first.Text;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return (name, display);
    }

    /// <summary>
    ///     Gets the symbol that the only stereotype of a state chooses. As in PlantUML, that of a received signal counts
    ///     only as written here.
    /// </summary>
    /// <param name="stereotype">The stereotype.</param>
    /// <returns>The kind, or null when the stereotype chooses none.</returns>
    private static StateKind? SymbolOf(string stereotype) =>
        stereotype == "sdlreceive" ? StateKind.ReceivedSignal : BorderStereotypes.TryGetValue(stereotype, out var kind) ? kind : null;

    /// <summary>
    ///     Decides whether a text shows nothing: blanks, tabs and line breaks. A symbol without a text loses nothing with it.
    /// </summary>
    /// <param name="text">The text as written.</param>
    /// <returns>True when it is blank.</returns>
    private static bool IsBlank(string text) =>
        Regex.Replace(text, @"\\[nlrt]", " ").All(c => char.IsWhiteSpace(c) || LineMarks.IsLineEnd(c) || c == LineMarks.Tab);

    /// <summary>
    ///     Adds a description line to a state, or an entry to a map.
    /// </summary>
    /// <param name="element">The state.</param>
    /// <param name="statement">The statement that ends with the line.</param>
    /// <param name="start">The index of the line.</param>
    private void AddDescription(StateElement element, SourceStatement statement, int start)
    {
        var line = statement.Text[start..].Trim();
        var location = statement.Location;
        CheckLabel(line, location);
        if (element.IsFrame)
        {
            throw Unsupported($"the description of the {Called(element)} is not drawn", location);
        }

        if (element.Table is { Kind: ClassKind.Map } map)
        {
            SvekSyntax.SkipSpaces(statement.Text, ref start);
            var entry = statement.Slice(start, statement.Text.Length - start);
            if (ClassParser.ReadMapEntry(map, entry) is not null)
            {
                throw ClassParser.LinkFromEntryError(entry);
            }

            return;
        }

        if (element.Table is not null)
        {
            throw Error($"'{NameOf(element)}' is a table, so it has no description", location, "describe states only");
        }

        element.DescriptionLocation ??= IsBlank(line) ? null : location;
        element.Descriptions.Add(line);
    }

    /// <summary>
    ///     Reads a description statement: <c>Name : text</c> (or <c>"Name" : text</c>), which adds a line to the state
    ///     (created when needed).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is a description.</returns>
    private bool TryReadDescription(SourceStatement statement)
    {
        var text = statement.Text;
        var i = 0;
        if (!SvekSyntax.TryReadName(text, ref i, out var name) || name.Kind is not (SvekNameKind.Plain or SvekNameKind.Quoted))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        if (i >= text.Length || text[i] != ':')
        {
            return false;
        }

        RefuseTag(name, statement);
        var element = StateAt(PlaceOfUse(CurrentPlace, name.Text, statement.Location), statement.Location, declares: true);
        AddDescription(element, statement, i + 1);
        return true;
    }

    /// <summary>
    ///     Refuses a name with a tag (<c>A$x</c>) outside of a declaration, as PlantUML does.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="statement">The statement it is in.</param>
    /// <exception cref="PlantUmlException">Thrown when the name holds the sign of a tag.</exception>
    private static void RefuseTag(SvekName name, SourceStatement statement)
    {
        if (name.Kind == SvekNameKind.Plain && name.Text.Contains('$', StringComparison.Ordinal))
        {
            throw Error($"'{Shorten(name.Text)}' has a tag, which only a declaration may have", statement.Location, "declare 'state A $x', and write the name alone in the other statements");
        }
    }

    /// <summary>
    ///     Reads a transition: checks its arrow (a body of dashes with an arrow head at one end) and refuses the parts that
    ///     are not drawn. Its ends (<c>[*]</c> as the start or the end of the current region, the history pseudo-states, a
    ///     floating note, or a state) are found after all declarations.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="read">The link statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the arrow is not a transition arrow or a part is not drawn.</exception>
    private void ReadTransition(SourceStatement statement, SvekLinkStatement read)
    {
        RefuseTag(read.From, statement);
        RefuseTag(read.To, statement);
        var arrow = read.Arrow;
        var location = read.Location;
        var tail = arrow.TailDecor;
        var head = arrow.HeadDecor;
        var forward = tail is LinkDecor.None or LinkDecor.NotNavigable && head == LinkDecor.Arrow;
        var backward = tail == LinkDecor.Arrow && head is LinkDecor.None or LinkDecor.NotNavigable;
        if ((!forward && !backward) || arrow.Dotted || arrow.Doubled || arrow.Middle != LinkMiddle.None || read.TailRole is not null
            || read.HeadRole is not null || read.TailQualifier is not null || read.HeadQualifier is not null)
        {
            throw Error(
                $"'{Shorten(arrow.Text)}' is not a transition arrow",
                location,
                "write a transition as 'A --> B' (or 'A -> B', 'A -down-> B', 'A -[dashed]-> B', 'B <-- A')");
        }

        var label = RawLabel(read);
        CheckLabel(label, location);
        _readAfterDeclarations.Add((_position, () => AddTransition(statement, read, label, CurrentPlace)));
    }

    /// <summary>
    ///     Finds the ends of a transition and adds it. As in PlantUML, <c>A &lt;-- B</c> goes from B to A; A stands first
    ///     when no direction is written.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="read">The link statement.</param>
    /// <param name="label">The label, or null.</param>
    /// <param name="current">The place of the region that the statement is in.</param>
    /// <exception cref="PlantUmlException">Thrown when an end is not one of a state diagram, or a limit is exceeded.</exception>
    private void AddTransition(SourceStatement statement, SvekLinkStatement read, string? label, NamePlace<StateNode> current)
    {
        var arrow = read.Arrow;
        var location = read.Location;
        var backward = arrow.HeadDecor != LinkDecor.Arrow;

        // (nothing but the order of new states puts A first when the line may move nothing)
        var targetFirst = backward && arrow is { NoRank: true, Direction: LinkDirection.None or LinkDirection.Up };
        StateNode End(bool source) => ResolveEnd(source == backward ? read.To : read.From, source, statement, current);
        var first = End(source: !targetFirst);
        _position++;
        var second = End(source: targetFirst);
        var (from, to) = targetFirst ? (second, first) : (first, second);
        if (_transitions.Count >= _limits.MaxEdges)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxEdges} transitions"),
                location,
                "split the diagram, or raise PlantUmlLimits.MaxEdges when the source is trusted");
        }

        var transition = new StateTransition("link#" + (_transitions.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), from, to, location)
        {
            TailDecor = (backward ? arrow.HeadDecor : arrow.TailDecor) == LinkDecor.None ? LinkDecor.None : LinkDecor.CircleCross,
            HeadDecor = LinkDecor.Arrow,
            Style = arrow.ResolveStyle(doubledIsBold: false),
            Thickness = arrow.Thickness,
            Color = arrow.Color ?? read.Color,
            Colors = arrow.Colors,
            TextColor = read.TextColor,
            Length = arrow.Length,
            Direction = backward && arrow.Direction == LinkDirection.None ? LinkDirection.Up : arrow.Direction,
            NoRank = arrow.NoRank,
            Label = label,
        };
        _transitions.Add(transition);
        _lastTransition = transition.TouchesNote ? _lastTransition : transition;
    }

    /// <summary>
    ///     Gets the label of a transition as written after its colon (PlantUML's state transitions keep quotes and
    ///     direction marks as text).
    /// </summary>
    /// <param name="read">The link statement.</param>
    /// <returns>The trimmed label, or null when there is none.</returns>
    /// <exception cref="PlantUmlException">Thrown when a quoted label is written beside the arrow.</exception>
    private static string? RawLabel(SvekLinkStatement read)
    {
        if (read.HasLabelAtArrow)
        {
            throw Error("a transition has no labels at its ends", read.Location, "write the label after a colon: 'A --> B : event'");
        }

        return string.IsNullOrWhiteSpace(read.LabelText) ? null : read.LabelText.Trim();
    }

    /// <summary>
    ///     Resolves an end of a transition.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="source">Whether the end is the source (<c>[*]</c> is then the start, else the end).</param>
    /// <param name="statement">The statement.</param>
    /// <param name="current">The place of the region that the statement is in.</param>
    /// <returns>The node.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is an element of another diagram type.</exception>
    private StateNode ResolveEnd(SvekName name, bool source, SourceStatement statement, NamePlace<StateNode> current)
    {
        var location = statement.Location;
        switch (name.Kind)
        {
            case SvekNameKind.Star:
                return Pseudo(source ? StateKind.Start : StateKind.End, current, location);
            case SvekNameKind.History or SvekNameKind.DeepHistory:
                {
                    var kind = name.Kind == SvekNameKind.History ? StateKind.History : StateKind.DeepHistory;
                    if (name.Text.Length == 0)
                    {
                        return Pseudo(kind, current, location);
                    }

                    // X[H]: the history of the composite state X (made composite when it is not)
                    var place = PlaceOf(current, name.Text, reuse: true, location);
                    var owner = StateAt(place, location, declares: false);
                    EnsureComposite(owner, location);
                    owner.IsImplied = false;
                    return Pseudo(kind, place, location);
                }

            case SvekNameKind.Bar:
                var bar = PlaceOf(current, name.Text, reuse: true, location);
                var data = bar.Data ?? Create(bar, bar.Name, StateKind.ForkJoin, location, declares: true);
                Use(data);
                return data;
            case SvekNameKind.Plain or SvekNameKind.Quoted when name is not { Kind: SvekNameKind.Plain, Text: ['(' or '[', ..] }:
                var end = PlaceOfUse(current, name.Text, location);
                return end.Data as StateNote ?? (StateNode)StateAt(end, location, declares: false);
            default:
                throw Error($"'{Shorten(name.Text)}' is not a state", location, "write a state name, [*], [H], or [H*]");
        }
    }

    /// <summary>
    ///     Reads a note statement: keeps the note floating, or attaches it to the last transition or to its state once
    ///     those are read.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    private int ReadNote(int index)
    {
        var statement = _statements[index];
        if (!SvekSyntax.TryReadNote(_statements, ref index, out var read, tagEndsName: true))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a note", statement.Location, "write 'note left of A : text', 'note on link : text', or 'note \"text\" as N'");
        }

        CheckLabel(read.Text, statement.Location);
        if (read.IsFloating)
        {
            var place = read.Alias is { } alias ? PlaceOf(CurrentPlace, alias, reuse: false, statement.Location) : null;
            if (place is { Data: not null })
            {
                throw Error($"the name '{Shorten(read.Alias!)}' is already used", statement.Location, "give the note another name");
            }

            var region = place is null ? CurrentRegion : RegionAt(place.Parent!, statement.Location);
            var floating = new StateNote(place?.Id ?? NextNoteId(), read.Text, read.Location) { Colors = read.Colors, Region = region, KnownName = place?.KnownName ?? UnnamedNote(), Stereotypes = read.Stereotypes };
            floating.Tags.AddRange(read.Tags);
            AddNote(floating);
            if (place is not null)
            {
                place.Data = floating;
            }

            return index;
        }

        var note = new StateNote(NextNoteId(), read.Text, read.Location)
        {
            Colors = read.Colors,
            Position = read.Position ?? NotePosition.Right,
        };
        note.Tags.AddRange(read.Tags);
        if (read.OnLink)
        {
            // (it lies beside the link, not in the block)
            _readAfterDeclarations.Add((_position, () =>
            {
                note.OnLink = _lastTransition ?? throw Error("'note on link' needs a transition before it", statement.Location, "write the note after the transition it describes");
                AddNote(note);
            }));
            return index;
        }

        _readAfterTransitions.Add((_position, () =>
        {
            var whole = _names.Get(CurrentPlace, read.WholeName);
            SvekSyntax.RefuseMember(read, whole);
            note.Region = CurrentRegion;
            note.KnownName = UnnamedNote();
            note.Target = whole ?? (read.Target is { } target ? TargetOfNote(target, statement, CurrentPlace) : _lastNode)
                ?? throw Error("the note needs a state before it", statement.Location, "write 'note left of A : text'");
            _lastNode = note;
            AddNote(note);
        }));
        return index;
    }

    /// <summary>
    ///     Finds the state or the note that a note names. As in PlantUML, the note does not make it.
    /// </summary>
    /// <param name="target">The name.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="current">The place of the region that the statement is in.</param>
    /// <returns>The state or the note.</returns>
    /// <exception cref="PlantUmlException">Thrown when nothing has the name.</exception>
    private StateNode TargetOfNote(SvekName target, SourceStatement statement, NamePlace<StateNode> current) =>
        target.Kind is SvekNameKind.Plain or SvekNameKind.Quoted
            ? PlaceOf(current, target.Text, reuse: true, statement.Location).Data ?? throw SvekSyntax.NothingToNote(target, statement.Location)
            : throw Error($"'{Shorten(target.Text)}' is not a state; a note is attached to a state", statement.Location, "attach the note to a state");

    /// <summary>
    ///     Adds a note.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many states and notes.</exception>
    private void AddNote(StateNote note)
    {
        CountNode(note.Location);
        _notes.Add(note);
        Use(note);
    }
}

// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <summary>
///     The detected type of a diagram.
/// </summary>
/// <param name="DiagramType">
///     The public type name: <c>sequence</c>, <c>activity</c>, <c>class</c>, <c>object</c>, <c>state</c>,
///     <c>usecase</c>, <c>component</c>, <c>deployment</c>, or a recognized type that is not drawn (<c>timing</c>,
///     <c>activity-legacy</c>, <c>mindmap</c>, <c>gantt</c>, <c>wbs</c>, <c>json</c>, <c>yaml</c>, <c>salt</c>, ...).
/// </param>
/// <param name="Keyword">The construct the type was recognized by (an <c>@start</c> tag or a statement keyword).</param>
/// <param name="Location">The location of that construct.</param>
internal sealed record DetectedDiagram(string DiagramType, string Keyword, PlantUmlLocation Location)
{
    /// <summary>
    ///     Gets a value indicating whether the next kind is tried when this one refuses the text for any reason.
    /// </summary>
    public bool NextKindMayDraw { get; init; }
}

/// <summary>
///     How far one kind of diagram reads a text.
/// </summary>
/// <param name="Refused">The statements that the kind refuses, found when they are asked for.</param>
/// <param name="Kind">Gets the kind, which takes another look at the text.</param>
internal sealed record Reading(IEnumerable<SourceStatement> Refused, Func<DetectedDiagram> Kind)
{
    /// <summary>
    ///     Gets the first statement that the kind refuses, or null when it accepts all of them.
    /// </summary>
    public SourceStatement? Mistake { get; } = Refused.FirstOrDefault();

    /// <summary>
    ///     Gets the index of the first statement that the kind refuses, or the highest number when there is none.
    /// </summary>
    public int Index => Mistake?.Index ?? int.MaxValue;

    /// <summary>
    ///     Finds the index of the second statement that the kind refuses.
    /// </summary>
    /// <returns>The index, or the highest number when there is none.</returns>
    public int NextIndex() => Refused.ElementAtOrDefault(1)?.Index ?? int.MaxValue;
}

/// <summary>
///     Detects the type of a diagram from its <c>@start</c> tag and, for <c>@startuml</c>, from its statements, in the
///     order PlantUML's diagram factories try them.
/// </summary>
/// <remarks>
///     <para>
///         A tag other than <c>@startuml</c> names its type directly (<c>@startmindmap</c> is a mindmap, ...); an unknown
///         tag is a <see cref="PlantUmlException"/> with <see cref="PlantUmlDiagnosticCodes.UnknownDiagram"/> and a
///         hint that names the nearest known tag. Inside <c>@startuml</c> (or a text without a tag), PlantUML tries its
///         types in a fixed order, and the first that accepts every statement is the type: the sequence diagram, the
///         class family, the legacy activity diagram, the description family, the state diagram, and the activity
///         diagram of the new syntax. When none does, it is the type that accepts the most lines, and its parser names
///         the mistake at the first statement that it does not accept (those of the sequence and the activity diagram
///         are named here). When that statement is one of a type that is not drawn (<c>robust</c>, <c>nwdiag</c>, ...),
///         or no type accepts a line and a later one is, that type is named instead.
///     </para>
///     <para>
///         The statements are recognized by their leading keywords and arrows only; the diagram parser then reads them
///         strictly and refuses a statement it cannot read or draw at its place. Detection runs no regular
///         expression. The class is stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class DiagramDetector
{
    /// <summary>The types this version draws.</summary>
    internal static readonly IReadOnlySet<string> SupportedTypes = new HashSet<string>(StringComparer.Ordinal) { "sequence", "activity", "class", "object", "state", "usecase", "component", "deployment" };

    /// <summary>The closer of a multi-line action (<c>:text</c> up to a line that ends with <c>;</c>).</summary>
    internal const string ActionCloser = ";";

    /// <summary>The closer of a skin parameter block (<c>skinparam element {</c> up to its closing brace).</summary>
    internal const string SkinParamCloser = "}";

    /// <summary>The closer of a note in braces (<c>note right {</c> up to the first closing brace; no block nests in it).</summary>
    internal const string NoteBraceCloser = "note }";

    /// <summary>The closer of the text of an element in brackets (<c>component C [</c> up to a line that ends with <c>]</c>).</summary>
    internal const string BracketCloser = "]";

    /// <summary>The closer of the text of an element in quotes (<c>component C as "</c> up to a line that ends with one).</summary>
    internal const string QuoteCloser = "\"";

    /// <summary>The closer of the text of a participant (<c>participant A [</c> up to a line that ends with the first bracket after it).</summary>
    internal const string ParticipantCloser = "participant ]";

    /// <summary>The closer of a note at the statement before it, which <c>end hnote</c> does not close.</summary>
    internal const string NoteAtStatementCloser = "endnote";

    /// <summary>The closer of a sprite in SVG (<c>sprite s &lt;svg ...&gt;</c> up to a line that ends the element).</summary>
    private const string SvgCloser = "</svg>";

    /// <summary>The closer of a test over several lines.</summary>
    private const string TestCloser = "test )";

    /// <summary>The closer of the text of an arrow over several lines.</summary>
    private const string ArrowTextCloser = "arrow ;";

    /// <summary>The <c>@start</c> tags PlantUML defines, other than <c>uml</c>, with the type each one starts.</summary>
    internal static readonly IReadOnlyDictionary<string, string> TagTypes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["mindmap"] = "mindmap",
        ["gantt"] = "gantt",
        ["wbs"] = "wbs",
        ["json"] = "json",
        ["yaml"] = "yaml",
        ["salt"] = "salt",
        ["ditaa"] = "ditaa",
        ["dot"] = "dot",
        ["math"] = "math",
        ["latex"] = "latex",
        ["regex"] = "regex",
        ["ebnf"] = "ebnf",
        ["chen"] = "chen",
        ["files"] = "files",
        ["chronology"] = "chronology",
        ["board"] = "board",
        ["creole"] = "creole",
        ["wire"] = "wire",
        ["nwdiag"] = "nwdiag",
        ["chart"] = "chart",
        ["def"] = "def",
        ["git"] = "git",
        ["project"] = "project",
        ["flow"] = "flow",
        ["packetdiag"] = "packetdiag",
        ["jcckit"] = "jcckit",
    };

    /// <summary>The keywords that declare a participant of a sequence diagram.</summary>
    private static readonly HashSet<string> ParticipantKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "participant", "actor", "boundary", "control", "entity", "database", "collections", "queue",
    };

    /// <summary>The keywords that start a statement of a sequence diagram only.</summary>
    private static readonly HashSet<string> SequenceKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "activate", "deactivate", "destroy", "create", "return", "autonumber", "alt", "opt", "loop", "par", "par2",
        "break", "critical", "group", "box", "ref", "newpage", "autoactivate", "hnote", "rnote",
        "also", "ignore", "ignorenewpage", "autonewpage", "endbox", "endref",
    };

    /// <summary>The keywords that start a statement of an activity diagram of the new syntax only.</summary>
    private static readonly HashSet<string> ActivityKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "start", "stop", "kill", "detach", "endif", "elseif", "while", "endwhile", "repeat", "fork", "split",
        "partition", "switch", "case", "endswitch", "goto", "label", "backward", "floating", "if", "swimlane",
        "forkagain", "forkend", "endfork", "endmerge", "splitagain", "splitend", "endsplit", "whileend", "repeatwhile",
    };

    /// <summary>The options of an activity arrow in brackets, apart from colors (<c>-[dashed]-&gt;</c>).</summary>
    private static readonly HashSet<string> ArrowOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "dotted", "dashed", "plain", "bold", "hidden", "norank", "single", "node", "nonode",
    };

    /// <summary>The most lines that may follow the first line of a test, as in PlantUML.</summary>
    private const int MaxTestLines = 50;

    /// <summary>The keywords that every type accepts (titles, notes, styling, blocks, and what changes nothing in the drawing).</summary>
    private static readonly HashSet<string> CommonKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "title", "header", "footer", "caption", "legend", "endlegend", "skinparam", "scale", "hide", "show", "note",
        "end", "else", "endheader", "endfooter", "endtitle", "endcaption", "skin", "endnote", "endhnote",
        "endrnote", "mainframe", "minwidth", "page", "rotate", "footbox", "set",
    };

    /// <summary>
    ///     The common keywords whose statement holds a text, which may start with an arrow (<c>title -&gt; the end</c>). In
    ///     <c>title.a</c> or <c>title-&gt;B</c> the word is a part of a name, or a name.
    /// </summary>
    internal static readonly HashSet<string> PageKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "title", "header", "footer", "caption", "legend", "mainframe",
    };

    /// <summary>The common keywords that are a name unless a setting follows (<see cref="CommonStatements.IsSetting"/>).</summary>
    private static readonly HashSet<string> SettingKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "scale", "hide", "show", "skin", "minwidth", "page", "rotate", "footbox", "set",
    };

    /// <summary>The keywords that declare something in one type, drawn or not, with that type, in the order they are tried.</summary>
    private static readonly (string Keyword, string Type)[] OtherTypeKeywords =
    [
        ("class", "class"),
        ("abstract", "class"),
        ("interface", "class"),
        ("enum", "class"),
        ("annotation", "class"),
        ("struct", "class"),
        ("exception", "class"),
        ("metaclass", "class"),
        ("stereotype", "class"),
        ("protocol", "class"),
        ("allowmixing", "class"),
        ("allow_mixing", "class"),
        ("object", "object"),
        ("map", "object"),
        ("json", "json"),
        ("usecase", "usecase"),
        ("state", "state"),
        ("component", "component"),
        ("interface", "component"),
        ("port", "component"),
        ("portin", "component"),
        ("portout", "component"),
        ("node", "deployment"),
        ("artifact", "deployment"),
        ("cloud", "deployment"),
        ("folder", "deployment"),
        ("frame", "deployment"),
        ("storage", "deployment"),
        ("rectangle", "deployment"),
        ("card", "deployment"),
        ("file", "deployment"),
        ("stack", "deployment"),
        ("agent", "deployment"),
        ("hexagon", "deployment"),
        ("person", "deployment"),
        ("action", "deployment"),
        ("process", "deployment"),
        ("archimate", "deployment"),
        ("package", "class"),
        ("namespace", "class"),
        ("robust", "timing"),
        ("concise", "timing"),
        ("clock", "timing"),
        ("binary", "timing"),
        ("analog", "timing"),
        ("nwdiag", "nwdiag"),
        ("salt", "salt"),
    ];

    /// <summary>
    ///     Detects the type of a preprocessed diagram.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The detected type.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, for an unknown tag, an empty diagram, or statements that no type accepts.</exception>
    public static DetectedDiagram Detect(PreprocessedSource source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        var block = source.Block;

        // A tag other than uml names its type
        if (block.Tag is { } tag && tag != "uml")
        {
            if (TagTypes.TryGetValue(tag, out var tagType))
            {
                return new DetectedDiagram(tagType, "@start" + tag, block.Location);
            }

            var nearest = TagTypes.Keys.Append("uml").MinBy(known => EditDistance(known, tag))!;
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.UnknownDiagram,
                $"'@start{Shorten(tag)}' is not a PlantUML diagram tag",
                block.Location,
                $"did you mean '@start{nearest}'?");
        }

        var statements = block.Statements.Where(s => s.Text.Length > 0).Select((s, i) => s.WithIndex(i)).ToList();
        return DetectUml(statements, block.Location, cancellationToken);
    }

    /// <summary>
    ///     Detects the type of an <c>@startuml</c> diagram from its statements.
    /// </summary>
    /// <param name="statements">The non-empty statements.</param>
    /// <param name="location">The location of the diagram start.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The detected type.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when the diagram is empty or no type accepts it.</exception>
    private static DetectedDiagram DetectUml(List<SourceStatement> statements, PlantUmlLocation location, CancellationToken cancellationToken)
    {
        // The statements inside multi-line blocks (notes, legends, titles) are text, not statements
        // (a sequence diagram may have an & before a statement)
        var outer = Each(OuterStatements(statements, withActions: true, cancellationToken).ConvertAll(WithoutPrefix), cancellationToken);
        var withText = StatementsWithText(outer);
        var ofLifeLines = StatementsOfLifeLines(outer);
        bool IsLink(SourceStatement s) => !withText.Contains(s) && !ofLifeLines.Contains(s) && IsClassOnlyLink(s);
        var onlyCommon = outer.All(s => Classify(s.Text) == StatementFamily.Common && !IsLink(s));
        if (onlyCommon)
        {
            if (OpenBlockAtEnd(statements, cancellationToken) == SkinParamCloser)
            {
                throw SkinParams.NotClosed(outer.Last());
            }

            if (statements.All(s => IsPageBreak(s.Text)))
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.SyntaxError,
                    "the diagram has no statement that draws something",
                    location,
                    "add a participant and a message, for example 'Alice -> Bob : hello'");
            }

            // As in PlantUML, page texts alone are drawn as a class diagram without classes
            if (outer.All(s => FormOfNote(s.Text) is null))
            {
                return new DetectedDiagram("class", FirstWord(statements[0].Text), statements[0].Location);
            }
        }

        // (As in PlantUML, 'hide unlinked' leaves nothing of a sequence diagram without messages)
        var emptied = outer.LastOrDefault(s => IsUnlinked(s.Text)) is { } unlinked && FirstWord(unlinked.Text).Equals("hide", StringComparison.OrdinalIgnoreCase)
            && outer.All(s => FormOfNote(s.Text) is null && (Classify(s.Text) == StatementFamily.Common || (FirstWord(s.Text) is var word && ParticipantKeywords.Contains(word) && !word.Equals("participant", StringComparison.OrdinalIgnoreCase) && !IsSequenceArrow(s.Text))))
                ? unlinked
                : null;

        // PlantUML tries the sequence diagram first; notes alone make one when a note names its participant
        // (class "a--b" as B holds an arrow, but it is no message; 'else (x)' in a group has a text)
        bool SequenceRefuses(SourceStatement s) => !SequenceMessageSyntax.IsMessage(s.Text)
            && ((!AcceptsSequence(s.Text) && !withText.Contains(s)) || FormOfNote(s.Text) == NoteForm.Graph || IsLink(s) || IsElementWithColors(s.Text) || IsOnlyElement(s.Text)
                || HidesElements(s.Text) || ElementTextCloser(s.Text) is not null || s == emptied || EntityOfClassDiagram().IsMatch(s.Text)
                || (IsSequenceArrow(s.Text) && !ParticipantKeywords.Contains(FirstWord(s.Text)) && DeclaresClass(s)));

        // (Group *-- User alone would open a group around nothing, so it is a link; a partition around nothing is one of an
        // activity diagram)
        bool IsSequence(SourceStatement s) => Classify(s.Text) != StatementFamily.Common && !IsPartition(s.Text);
        var readings = new List<Reading> { new(outer.Where(SequenceRefuses), () => Detected("sequence", outer)) };
        if (readings[0].Mistake is null
            && (outer.FirstOrDefault(s => IsSequence(s) && !withText.Contains(s))
                ?? outer.FirstOrDefault(s => IsSequence(s) && !IsClassOnlyLink(s))
                ?? (onlyCommon || outer.Any(s => IsPartition(s.Text)) ? outer.FirstOrDefault(s => FormOfNote(s.Text) == NoteForm.Participant) : null)) is { } sequence)
        {
            return new DetectedDiagram("sequence", FirstWord(sequence.Text), sequence.Location);
        }

        // Then the graph families in PlantUML's order: class, description, and state
        foreach (var graph in DetectGraphs(statements, cancellationToken))
        {
            if (graph.Mistake is null)
            {
                return graph.Kind();
            }

            readings.Add(graph);
        }

        // Then the activity diagram of the new syntax; the later lines of its tests and arrow texts are text. As in
        // PlantUML, an action without its end is a mistake, although it takes all later lines
        var activity = Each(OuterStatements(statements, withActions: true, cancellationToken, withTests: true), cancellationToken);
        var last = activity.Last();
        var openAction = (OpensAction(last.Text) || OpensBackward(last.Text)) && !EndsAction(statements[^1].Text) ? last : null;
        var asActivity = new Reading(activity.Where(s => !AcceptsActivity(s.Text) || s == openAction), () => Detected("activity", activity));
        if (asActivity.Mistake is null && activity.Any(s => Classify(s.Text) == StatementFamily.Activity))
        {
            return asActivity.Kind();
        }

        readings.Add(asActivity);

        // The legacy activity diagram: no type above accepts its links, but an action may hold one as text
        if ((LegacyBar(outer) ?? outer.FirstOrDefault(s => IsLegacyLink(s.Text))) is { } legacy)
        {
            return new DetectedDiagram("activity-legacy", FirstWord(legacy.Text), legacy.Location);
        }

        // Before a statement of an activity diagram, 'allowmixing' or 'process the order' (an action without its colon) is
        // the mistake, so a kind that has read nothing else is out
        static bool IsSlip(string text) => MixedElements.AllowsMixing(text)
            || (FirstWord(text).ToLowerInvariant() is "action" or "process" && text.IndexOfAny(['[', '"']) < 0);
        readings.RemoveAll(r => r.Mistake is null || (asActivity.Index < r.Index && Classify(r.Mistake.Text) == StatementFamily.Activity && !OpensAction(r.Mistake.Text)
            && outer.TakeWhile(s => s.Index < r.Index).All(s => Classify(s.Text) == StatementFamily.Common || IsSlip(s.Text))));

        // As in PlantUML, the kind that reads the most lines names the mistake; of several, the one that then reads on the
        // furthest, or the only one that can read it: an action without its end (no color before a name)
        var furthest = readings.Max(r => r.Index);
        var isAction = asActivity.Mistake == openAction && openAction is not null && CommonStatements.ColorBeforeName(openAction, 0) is null;
        var best = readings.Where(r => r.Index == furthest).MaxBy(r => (r.NextIndex(), isAction && r == asActivity))!;
        var kind = best.Kind();

        // The first keyword of its family gives it its name, unless the mistake, or any line of a text that no kind reads,
        // is a statement of a kind that is not drawn (json J { is a table of a graph diagram)
        var isUnread = outer.TakeWhile(s => s.Index < furthest).All(s => Classify(s.Text) == StatementFamily.Common);
        foreach (var statement in outer)
        {
            if (OtherType(statement.Text) is { } type
                && (FamilyOf(type) == FamilyOf(kind.DiagramType)
                    || (!SupportedTypes.Contains(type) && !DeclaresTable(statement.Text) && (isUnread || statement.Index == furthest))))
            {
                return new DetectedDiagram(type, FirstWord(statement.Text), statement.Location);
            }
        }

        var isSequence = kind.DiagramType == "sequence";
        if (!isSequence && (best != asActivity || best.Mistake == openAction))
        {
            return kind;
        }

        var mistake = best.Mistake!;
        throw CommonStatements.Mistake(mistake) ?? (isSequence ? CommonStatements.ColorBeforeName(mistake, 0) : null) ?? new PlantUmlException(
            PlantUmlDiagnosticCodes.SyntaxError,
            $"'{Shorten(mistake.Text)}' is not a statement of {(!isSequence ? "an activity" : IsCall(mistake.Text) ? "any kind of" : "a sequence")} diagram",
            mistake.Location,
            isSequence
                ? "write a message as 'A -> B : text' and declare participants with 'participant', 'actor', ..."
                : "write an action as ':text;' and use start, stop, if, while, repeat, fork and partition");
    }

    /// <summary>
    ///     Gets one type for all those that the same family of diagrams draws.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>The first type of its family.</returns>
    private static string FamilyOf(string type) => type switch
    {
        "object" => "class",
        "component" or "deployment" => "usecase",
        _ => type,
    };

    /// <summary>
    ///     Names a kind of diagram by its first statement that is not common to all kinds.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <param name="statements">The statements as that kind reads them.</param>
    /// <returns>The kind.</returns>
    private static DetectedDiagram Detected(string type, IEnumerable<SourceStatement> statements)
    {
        var first = statements.FirstOrDefault(s => Classify(s.Text) != StatementFamily.Common) ?? statements.First();
        return new DetectedDiagram(type, FirstWord(first.Text), first.Location);
    }

    /// <summary>
    ///     Decides whether a statement declares an element with several colors (<c>database D #red;line:blue</c>), which
    ///     a participant cannot have. (Only a sequence diagram has the word <c>participant</c>.)
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when a sequence diagram refuses it for its colors.</returns>
    private static bool IsElementWithColors(string text)
    {
        var word = FirstWord(text);
        var hash = text.LastIndexOf(" #", StringComparison.Ordinal) + 1;
        return hash > 0 && ParticipantKeywords.Contains(word) && !word.Equals("participant", StringComparison.OrdinalIgnoreCase)
            && !text.EndsWith('"') && EndOfColor(text, hash) == text.Length && text.AsSpan(hash).IndexOfAny(';', ':', '.') >= 0;
    }

    /// <summary>
    ///     Decides whether a statement declares an element with what a participant cannot have: a tag (<c>actor A $x</c>,
    ///     <c>actor A$x</c>), a name between colons (<c>actor :Main Admin:</c>), or stereotypes before its alias
    ///     (<c>actor A &lt;&lt;S&gt;&gt; as B</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when a sequence diagram refuses it for one of them.</returns>
    private static bool IsOnlyElement(string text)
    {
        var word = FirstWord(text);
        if (text.AsSpan().IndexOfAny('$', ':', '<') < 0 || !ParticipantKeywords.Contains(word) || word.Equals("participant", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var i = word.Length;
        do
        {
            SvekSyntax.SkipSpaces(text, ref i);
            if (!SvekSyntax.TryReadName(text, ref i, out var name))
            {
                return false;
            }

            if (name.Kind == SvekNameKind.Colon || (name.Kind == SvekNameKind.Plain && name.Text.Contains('$', StringComparison.Ordinal)))
            {
                return true;
            }

            SvekSyntax.SkipSpaces(text, ref i);
        }
        while (SvekSyntax.TryKeyword(text, ref i, "as"));

        var hasStereotypes = Stereotype.ReadNames(text, ref i).Count > 0;
        SvekSyntax.SkipSpaces(text, ref i);
        return i < text.Length && (text[i] == '$' || (hasStereotypes && SvekSyntax.TryKeyword(text, ref i, "as")));
    }

    /// <summary>
    ///     Matches an <c>entity</c> with what only a class has: a body, a generic, a class that it extends or implements, a
    ///     line style (<c>##[dotted]blue</c>), or a sign in its name that no participant has (<c>order-item</c>). A label in
    ///     quotes, a stereotype and an address are passed over.
    /// </summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(
        """\Aentity(?>\s+)(?:.*\{\s*\}|(?:[^\s"<]+|"[^"]*")\s*<(?!<).*|(?>"[^"]*"|<<.*?>>|\[\[.*?\]\]|\[(?!\[)|[^"<[])*?\s(?:(?:extends|implements)\s+\S|##).*|(?>(?:"[^"]*"\s+as\s+)?)(?:\[|[^\s"<>{}#$\[]*[-!%&'()*+,/:;=?\\\]^`|~]).*)\z""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EntityOfClassDiagram();

    /// <summary>
    ///     Decides whether a statement hides or shows elements, which a sequence diagram cannot: it only has
    ///     <c>hide footbox</c>, <c>hide unlinked</c>, and the portions of a graph, which change nothing there.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    private static bool HidesElements(string text) =>
        Classify(text) == StatementFamily.Common && SvekVisibility.IsStatement(text) && !StartsWithArrowFromFirstWord(text) && SvekPortionStatement.Read(text) is null
        && !IsUnlinked(text) && !text[FirstWord(text).Length..].Trim().Equals("footbox", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Decides whether a statement hides or shows the participants without a message (<c>hide unlinked</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    private static bool IsUnlinked(string text) => FirstWord(text).ToLowerInvariant() is ("hide" or "show") and var word
        && text[word.Length..].Trim().ToLowerInvariant() is "unlinked" or "@unlinked";

    /// <summary>
    ///     Gives statements one by one and stops when the time is up. Every scan of the statements reads them through
    ///     it, so that none runs on past the time limit.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The same statements; each reading of them starts at the first.</returns>
    /// <exception cref="OperationCanceledException">
    ///     Thrown, while the statements are read, when the call is canceled.
    /// </exception>
    internal static IEnumerable<SourceStatement> Each(IReadOnlyList<SourceStatement> statements, CancellationToken cancellationToken)
    {
        foreach (var statement in statements)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return statement;
        }
    }

    /// <summary>
    ///     Finds the block that the statements end in, such as a multi-line action (<c>:text</c>) whose ending <c>;</c>
    ///     never comes.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>What would close the block, or null when no block is open at the end.</returns>
    private static string? OpenBlockAtEnd(IReadOnlyList<SourceStatement> statements, CancellationToken cancellationToken)
    {
        string? closer = null;
        var depth = 0;
        foreach (var text in Each(statements, cancellationToken).Select(s => s.Text))
        {
            if (closer is null)
            {
                closer = BlockCloser(text);
            }
            else if (ClosesBlock(text, closer, ref depth))
            {
                closer = null;
            }
        }

        return closer;
    }

    /// <summary>
    ///     Gets the statements outside multi-line text blocks (the lines of a multi-line note, legend, title, header,
    ///     footer or caption are text).
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="withActions">
    ///     Whether a line <c>:text</c> opens a multi-line action (false for the graph families, which have none:
    ///     <c>:Guest: --&gt; (Buy)</c> is a link there).
    /// </param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <param name="withElementTexts">Whether an element may have a text over several lines (<c>component C [</c>).</param>
    /// <param name="withTests">
    ///     Whether a test, the text of an arrow and a <c>backward</c> may have several lines, as in an activity diagram.
    /// </param>
    /// <returns>The outer statements, block openers and closers included.</returns>
    internal static List<SourceStatement> OuterStatements(IReadOnlyList<SourceStatement> statements, bool withActions, CancellationToken cancellationToken, bool withElementTexts = false, bool withTests = false)
    {
        var outer = new List<SourceStatement>();
        string? closer = null;
        var (depth, semicolon, textStart) = (0, 0, 0);
        for (var i = 0; i < statements.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var statement = statements[i];
            var text = statement.Text;
            if (closer is null)
            {
                if (withTests && EndOfTest(statements, i) is var end && end > i)
                {
                    outer.Add(SourceStatement.Join(statements, i, end));
                    i = end;
                    continue;
                }

                outer.Add(statement);
                if (withTests && EndOfArrowText(statements, i, ref semicolon) is var last && last > i)
                {
                    i = last;
                    continue;
                }

                closer = BlockCloser(text) ?? (withTests && OpensBackward(text) ? ActionCloser : null);
                depth = 0;
                if (closer == ActionCloser && !withActions)
                {
                    closer = null;
                }

                if (closer is null && withElementTexts)
                {
                    (closer, textStart) = (ElementTextCloser(text), i + 1);
                }
            }
            else if (ClosesBlock(text, closer, ref depth))
            {
                // The last line of a multi-line action is text too, and the brace that closes a skin parameter block
                // or a note is part of its statement (every type accepts it), as are the bracket after the text of a
                // participant and the end of a picture; the closer of other blocks is a statement
                if (closer is not (ActionCloser or SkinParamCloser or NoteBraceCloser or BracketCloser or QuoteCloser or ParticipantCloser or SvgCloser))
                {
                    outer.Add(statement);
                }

                closer = null;
            }
        }

        // (A text of an element that never ends is none: rectangle R [ was a line of an action, or it is a mistake)
        if (closer is BracketCloser or QuoteCloser)
        {
            outer.AddRange(statements.Skip(textStart));
        }

        return outer;
    }

    /// <summary>
    ///     Finds the last line of a test of an activity diagram: <c>if (one</c>, then <c>two?) then (yes)</c>. As in
    ///     PlantUML, the next line that can end a test ends it.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="index">The index of a statement.</param>
    /// <returns>The index of the last line, or the same index when the statement is one line.</returns>
    internal static int EndOfTest(IReadOnlyList<SourceStatement> statements, int index)
    {
        if (OpensTest(statements[index].Text))
        {
            for (var i = index + 1; i < statements.Count && i <= index + MaxTestLines; i++)
            {
                if (EndsTest(statements[i].Text))
                {
                    return i;
                }
            }
        }

        return index;
    }

    /// <summary>
    ///     Decides whether a statement starts a test, or the label before an <c>elseif</c>, and does not end it.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when the test may go on in the next line.</returns>
    private static bool OpensTest(string text)
    {
        if (text.StartsWith('(') && !text.Contains(')', StringComparison.Ordinal))
        {
            return true;
        }

        // (PlantUML takes any other colored statement of several lines for an action)
        var colon = ColonOfColor(text);
        var rest = text.AsSpan(colon + 1);
        var opens = SkipWord(ref rest, "if") || (colon < 0 && (SkipElseIf(ref rest) || SkipWord(ref rest, "else")
            || (SkipWord(ref rest, "repeat") && SkipWord(ref rest, "while") && !HasArrowAfterTest(rest))));
        return opens && rest.StartsWith("(") && !EndsTest(text);
    }

    /// <summary>
    ///     Decides whether a line can end a test: a closing parenthesis, <c>then</c>, a semicolon and a stereotype, of
    ///     which only the first is needed.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>True when it can.</returns>
    private static bool EndsTest(string line)
    {
        var end = line.AsSpan(0, EndOfAction(line, out _, withAddress: false, withSemicolon: false));
        end = end.EndsWith(";") ? end[..^1].TrimEnd() : end;
        end = end.EndsWith("then", StringComparison.OrdinalIgnoreCase) ? end[..^4].TrimEnd() : end;
        return end.EndsWith(")");
    }

    /// <summary>
    ///     Decides whether an arrow follows a test, as in <c>(more?) -&gt; text</c>.
    /// </summary>
    /// <param name="text">The text from the test on.</param>
    /// <returns>True when one does.</returns>
    private static bool HasArrowAfterTest(ReadOnlySpan<char> text)
    {
        var lastHead = text.LastIndexOf("->");
        for (var i = 0; i < lastHead; i++)
        {
            if (text[i] == ')' && text[(i + 1)..].TrimStart() is var after && (after.StartsWith("->") || after.StartsWith("-[")))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Skips a word, without regard to case, and the white space after it.
    /// </summary>
    /// <param name="text">The text; shortened when it starts with the word.</param>
    /// <param name="word">The word.</param>
    /// <returns>True when the text starts with the word.</returns>
    private static bool SkipWord(ref ReadOnlySpan<char> text, string word)
    {
        if (!text.StartsWith(word, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        text = text[word.Length..].TrimStart();
        return true;
    }

    /// <summary>
    ///     Skips <c>elseif</c> or <c>else if</c>, also after the label of its arrow (<c>(label) elseif</c>).
    /// </summary>
    /// <param name="text">The text; shortened when it starts so.</param>
    /// <returns>True when the text starts so.</returns>
    private static bool SkipElseIf(ref ReadOnlySpan<char> text)
    {
        var rest = text.StartsWith("(") ? text[(text.IndexOf(')') + 1)..].TrimStart() : text;
        if (!SkipWord(ref rest, "else") || !SkipWord(ref rest, "if"))
        {
            return false;
        }

        text = rest;
        return true;
    }

    /// <summary>
    ///     Finds the colon after one color at the start of a statement (<c>#red:if (a) then</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The index of the colon, or -1 when the statement starts otherwise, or with a color of several parts.</returns>
    private static int ColonOfColor(string text)
    {
        var end = text.StartsWith('#') ? text.AsSpan().IndexOfAny(" \t:;") : -1;
        return end > 0 && text[end] == ':' ? end : -1;
    }

    /// <summary>
    ///     Finds the test, loop or connector that follows a color and a colon: <c>#red:if (a) then</c>,
    ///     <c>#red:repeat</c>, <c>#red:(B)</c>. As in PlantUML, another statement that ends like an action is one.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The index of the keyword or of the connector, or -1 when the statement is an action.</returns>
    internal static int StartOfColoredKeyword(string text)
    {
        var start = ColonOfColor(text) + 1;
        var rest = text.AsSpan(start);
        if (start == 0)
        {
            return -1;
        }

        if (SkipWord(ref rest, "repeat"))
        {
            var hasAction = rest.StartsWith(":");
            var end = EndOfAction(rest.ToString(), out _, withAddress: false, withSemicolon: hasAction);
            return (hasAction ? end >= 0 : end == 0) ? start : -1;
        }

        if (rest.Length == 3 && rest[0] == '(' && !char.IsWhiteSpace(rest[1]) && rest[2] == ')')
        {
            return start;
        }

        var hasTest = SkipWord(ref rest, "if") || SkipElseIf(ref rest) || SkipWord(ref rest, "while") || SkipWord(ref rest, "switch");
        return hasTest && rest.StartsWith("(") && !EndsAction(text) && EndsTest(text) ? start : -1;
    }

    /// <summary>
    ///     Finds the last line of the text of an arrow (<c>-&gt; one</c>, then <c>two;</c>): as in PlantUML, the next line
    ///     that ends with a semicolon, whatever it is.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="index">The index of a statement.</param>
    /// <param name="semicolon">
    ///     The line that an earlier search found, zero at first. A search starts anew only after that line, so all
    ///     searches together read each line once.
    /// </param>
    /// <returns>The index of the last line, or the same index when the statement is one line.</returns>
    internal static int EndOfArrowText(IReadOnlyList<SourceStatement> statements, int index, ref int semicolon)
    {
        var text = statements[index].Text;
        if (EndOfArrowHead(text) is var head && (head < 0 || head == text.Length || text.EndsWith(';')))
        {
            return index;
        }

        if (semicolon <= index)
        {
            semicolon = index + 1;
            while (semicolon < statements.Count && !statements[semicolon].Text.EndsWith(';'))
            {
                semicolon++;
            }
        }

        return semicolon < statements.Count ? semicolon : index;
    }

    /// <summary>
    ///     Finds the end of the arrow <c>-&gt;</c> or <c>-[options]-&gt;</c> at the start of a text. The options are colors
    ///     and line styles with commas or semicolons between them.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The index after the arrow, or -1 when the text does not start with one.</returns>
    internal static int EndOfArrowHead(ReadOnlySpan<char> text)
    {
        if (text.StartsWith("->"))
        {
            return 2;
        }

        var close = text.StartsWith("-[") ? text.IndexOf("]->") : -1;
        return close > 0 && text[2..close].ToString().Split(',', ';').All(IsArrowOption) ? close + 3 : -1;

        static bool IsArrowOption(string option) => ArrowOptions.Contains(option)
            || (option.StartsWith('#') && option.Length > 1 && FirstWord(option[1..]).Length == option.Length - 1)
            || (option.StartsWith("thickness=", StringComparison.OrdinalIgnoreCase) && option.Length > 10 && option.AsSpan(10).IndexOfAnyExceptInRange('0', '9') < 0);
    }

    /// <summary>
    ///     Gets the keyword that closes a multi-line text block opened by a statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The closing keyword, or null when the statement opens no text block.</returns>
    internal static string? BlockCloser(string text)
    {
        if (OpensAction(text))
        {
            return ActionCloser;
        }

        text = text[SequenceMessageSyntax.ReadPrefix(text).Start..];
        var word = FirstWord(text).ToLowerInvariant();
        switch (word)
        {
            case "note" or "hnote" or "rnote" or "ref" or "participant" when SequenceMessageSyntax.IsMessage(text):
                return null;
            case "note" when OpensNoteInBraces(text):
                return NoteBraceCloser;
            case "note" or "hnote" or "rnote" or "floating":
                // A note with its text after a colon, or in quotes (note "text" as N), is on one line
                return HasTextAfterColon(text) || (text[word.Length..].TrimStart() is { Length: > 0 } rest && SvekSyntax.IsQuote(rest[0])) ? null
                    : IsNoteAtStatement(text[word.Length..]) ? NoteAtStatementCloser : "end note";
            case "legend":
                return CommonStatements.LegendPosition(text[word.Length..]) is null ? null : "endlegend";
            case "title" or "header" or "footer" or "caption":
                // A keyword alone on its line opens a block; with text it is one line
                return text.Trim().Length == word.Length ? "end" + word : null;
            case "left" or "right" or "center" when IsAlignedPageText(text, word):
                // An aligned header or footer alone on its line opens a block too
                var pageText = text[word.Length..].Trim();
                return pageText.Length == FirstWord(pageText).Length ? "end" + pageText.ToLowerInvariant() : null;
            case "ref":
                return HasTextAfterColon(text) ? null : "end ref";
            case "participant" when text.EndsWith('['):
                return ParticipantCloser;
            case "skinparam" when SkinParams.IsSkinParam(text):
                return text.TrimEnd().EndsWith('{') ? SkinParamCloser : null;
            case "sprite" when CommonStatements.IsSprite(text):
                // (its picture is no statement; the parser refuses the sprite)
                return text.EndsWith('{') ? NoteBraceCloser
                    : text.Contains("<svg", StringComparison.OrdinalIgnoreCase) && !IsCloser(text, SvgCloser) ? SvgCloser : null;
            default:
                return text.StartsWith("<style", StringComparison.OrdinalIgnoreCase) ? "</style>" : null;
        }
    }

    /// <summary>
    ///     Gets what closes the text that a statement of any type opens over the next lines: a text block, a test, the text
    ///     of an arrow or of an element, or the body of a class.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="previous">The statement before it, or an empty text.</param>
    /// <returns>The closer, or null when the next line is a statement.</returns>
    internal static string? TextCloser(string text, string previous) =>
        BlockCloser(text)
            ?? (OpensBackward(text) ? ActionCloser
                : OpensTest(text) ? TestCloser
                : EndOfArrowHead(text) is var head and > 0 && head < text.Length && !text.EndsWith(';') ? ArrowTextCloser
                : OpensBody(text, previous) ? NoteBraceCloser
                : ElementTextCloser(text));

    /// <summary>
    ///     Decides whether a note without a text is at the statement before it: no participant follows its side.
    /// </summary>
    /// <param name="text">The text after the keyword.</param>
    /// <returns>True when it is.</returns>
    private static bool IsNoteAtStatement(string text)
    {
        var i = 0;
        Stereotype.ReadNames(text, ref i);
        SvekSyntax.SkipSpaces(text, ref i);
        var side = FirstWord(text[i..]);
        i += side.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        return side.ToLowerInvariant() is "left" or "right" or "top" or "bottom" && (i == text.Length || text[i] is '#' or '<' or '[');
    }

    /// <summary>
    ///     Cuts off what a sequence diagram may have before a statement.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>The statement itself.</returns>
    private static SourceStatement WithoutPrefix(SourceStatement statement) =>
        SequenceMessageSyntax.ReadPrefix(statement.Text).Start is > 0 and var start ? statement.Slice(start, statement.Text.Length - start) : statement;

    /// <summary>
    ///     Finds the end of a color and of the look that may follow it (<c>#red;line:blue;line.dashed</c>): parts with
    ///     a semicolon between them, where a part with a name (<see cref="IsNamedPart"/>) takes a value.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="hash">The index of the hash.</param>
    /// <returns>The index after the last part.</returns>
    internal static int EndOfColor(string text, int hash)
    {
        var i = hash;
        do
        {
            var name = ++i;
            SkipColorWord(text, ref i);

            // The colon of a value (line:blue), not the one before a text (#red : x)
            if (i + 1 < text.Length && text[i] == ':' && !char.IsWhiteSpace(text[i + 1]) && IsNamedPart(text[name..i]))
            {
                i++;
                SkipColorWord(text, ref i);
            }
        }
        while (i < text.Length && text[i] == ';');
        return i;
    }

    /// <summary>
    ///     Finds the colors at the end of a title (<c>Name #red;line:blue</c>). As in PlantUML, every part after the
    ///     first needs a name, so <c>Bug #12;13</c> is a title without colors.
    /// </summary>
    /// <param name="title">The title, trimmed.</param>
    /// <returns>The index of the hash, or -1 when the title ends otherwise.</returns>
    internal static int ColorsAtEnd(string title)
    {
        var hash = title.LastIndexOf(' ') + 1;
        if (hash == 0 || title[hash] != '#' || title.EndsWith('"') || EndOfColor(title, hash) != title.Length)
        {
            return -1;
        }

        var word = title[hash..];
        if (word.AsSpan().IndexOfAny(':', ';', '.') < 0)
        {
            return SkinParams.TryParseColor(word, out _) ? hash : -1;
        }

        var parts = word[1..].TrimEnd(';').Split(';');
        return (parts.Length > 1 || IsNamedPart(parts[0])) && parts.Skip(1).All(IsNamedPart) ? hash : -1;
    }

    /// <summary>
    ///     Decides whether a part of a color starts with the name of what it colors, or of a line style.
    /// </summary>
    /// <param name="part">The part, with or without its value.</param>
    /// <returns>True when it does.</returns>
    private static bool IsNamedPart(string part) => part.Split(':')[0].ToLowerInvariant() is
        "back" or "header" or "line" or "text" or "shadowing" or "line.dashed" or "line.dotted" or "line.bold";

    /// <summary>
    ///     Skips one word of a color, which may start with its own hash (<c>line:#0000FF</c>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the word; advanced past it.</param>
    internal static void SkipColorWord(string text, ref int index)
    {
        if (index < text.Length && text[index] == '#')
        {
            index++;
        }

        while (index < text.Length && !char.IsWhiteSpace(text[index]) && text[index] is not (':' or ';' or '#' or '(' or ')' or '[' or ']' or '{' or '}' or '<' or '>'))
        {
            index++;
        }
    }

    /// <summary>
    ///     Decides whether a note or a reference has a colon that starts its text, which the colons of a look
    ///     (<c>#red;line:blue</c>), of a stereotype, of an address, and of what the note stands beside (<c>A::x</c>,
    ///     <c>:Ann:</c>) do not.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it has one.</returns>
    internal static bool HasTextAfterColon(string text)
    {
        // A note has one address at most, and no stereotype starts after the last end of one. Trying each bracket of a
        // long line would take seconds.
        var (quoted, mayHoldAddress, lastEnd) = (false, true, text.LastIndexOf(">>", StringComparison.Ordinal));
        for (var i = EndOfNameWithColon(text); i < text.Length; i++)
        {
            var at = i;
            switch (text[i])
            {
                case ':':
                    return true;
                case '"':
                    quoted = !quoted;
                    break;
                case '#' when !quoted:
                    i = EndOfColor(text, i) - 1;
                    break;
                case '<' when !quoted && i < lastEnd && Stereotype.ReadNames(text, ref at).Count > 0:
                    i = at - 1;
                    break;
                case '[' when !quoted && mayHoldAddress && string.CompareOrdinal(text, i, "[[", 0, 2) == 0:
                    mayHoldAddress = false;
                    i = SvekSyntax.SkipAddress(text, ref at) ? at - 1 : i;
                    break;
            }
        }

        return false;
    }

    /// <summary>
    ///     Gets the end of the member (<c>note left of A::x</c>) or of the actor between colons (<c>note top of :Ann:</c>)
    ///     that a note stands beside.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The index after the name, or 0 for any other statement.</returns>
    private static int EndOfNameWithColon(string text)
    {
        var i = 0;
        if (!SvekSyntax.TryKeyword(text, ref i, "note"))
        {
            return 0;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        var hasMembers = SvekSyntax.TryKeyword(text, ref i, "left") || SvekSyntax.TryKeyword(text, ref i, "right");
        if (!hasMembers && !SvekSyntax.TryKeyword(text, ref i, "top") && !SvekSyntax.TryKeyword(text, ref i, "bottom"))
        {
            return 0;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        if (!SvekSyntax.TryKeyword(text, ref i, "of"))
        {
            return 0;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return (hasMembers && SvekSyntax.TryReadMember(text, ref i, out _, out _))
            || (i < text.Length && text[i] == ':' && SvekSyntax.TryReadName(text, ref i, out _)) ? i : 0;
    }

    /// <summary>
    ///     Checks whether a statement closes a multi-line text block.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="closer">The closing keyword.</param>
    /// <returns>True when it does.</returns>
    internal static bool IsCloser(string text, string closer)
    {
        if (closer == ActionCloser)
        {
            return EndsAction(text);
        }

        var compact = SvekSyntax.Compact(text);
        return closer switch
        {
            "end note" => compact is "end note" or "endnote" or "end hnote" or "endhnote" or "end rnote" or "endrnote",
            "end ref" => compact is "end ref" or "endref" or "end",
            NoteBraceCloser => compact == "}",
            BracketCloser => text.EndsWith(']') && text.IndexOfAny(['[', ']']) == text.Length - 1,
            QuoteCloser => text.Length > 0 && SvekSyntax.IsQuote(text[^1]),
            ParticipantCloser => text.EndsWith(']') && text.AsSpan(0, text.Length - 1).IndexOfAny('[', ']') < 0,
            TestCloser => EndsTest(text),
            ArrowTextCloser => text.EndsWith(';'),
            SvgCloser => text.EndsWith("</svg>", StringComparison.OrdinalIgnoreCase),
            _ => compact == closer || (closer.StartsWith("end", StringComparison.Ordinal) && compact == "end " + closer[3..]),
        };
    }

    /// <summary>
    ///     Checks whether a statement closes the open multi-line block, counting the nested blocks of a skin parameter
    ///     block (<c>element {</c> lines, each closed by its own brace).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="closer">The closing keyword of the open block.</param>
    /// <param name="depth">The number of nested blocks open inside it; updated.</param>
    /// <returns>True when the statement closes the open block.</returns>
    internal static bool ClosesBlock(string text, string closer, ref int depth)
    {
        if (closer == SkinParamCloser && text.TrimEnd().EndsWith('{'))
        {
            depth++;
            return false;
        }

        if (!IsCloser(text, closer))
        {
            return false;
        }

        if (depth > 0)
        {
            depth--;
            return false;
        }

        return true;
    }

    /// <summary>
    ///     The family of a statement by its leading keyword.
    /// </summary>
    internal enum StatementFamily
    {
        /// <summary>A statement both drawn types accept (title, note, skinparam, ...).</summary>
        Common,

        /// <summary>A statement of the sequence diagram only.</summary>
        Sequence,

        /// <summary>A statement of the activity diagram only.</summary>
        Activity,

        /// <summary>A statement of neither drawn type.</summary>
        Other,
    }

    /// <summary>
    ///     Classifies a statement by its leading keyword or arrow.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The family.</returns>
    internal static StatementFamily Classify(string text)
    {
        var word = FirstWord(text);
        if (IsSequenceSeparator(text) || SequenceMessageSyntax.ReadActivation(text) is not null || SequenceMessageSyntax.ReadMeasure(text) is not null)
        {
            return StatementFamily.Sequence;
        }

        // (- text and * text are actions too, in a list)
        if (text is [':' or '|' or '-' or '*', ..] || ActivityKeywords.Contains(word) || IsDecoratedAction(text) ||
            (word.Equals("link", StringComparison.OrdinalIgnoreCase) && text.AsSpan(word.Length).TrimStart().StartsWith("#")) ||
            (word.Equals("end", StringComparison.OrdinalIgnoreCase) && IsActivityEnd(text)))
        {
            return StatementFamily.Activity;
        }

        // (a participant may have the name of a common keyword: end -> B)
        if (SequenceMessageSyntax.IsMessage(text))
        {
            return StatementFamily.Sequence;
        }

        if (IsPageBreak(text) || IsCommon(text, word) || IsAlignedPageText(text, word) || text.StartsWith("<style", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("</style", StringComparison.OrdinalIgnoreCase) || text.StartsWith('!') || CommonStatements.IsSprite(text))
        {
            return StatementFamily.Common;
        }

        // (actor/ is an actor of a business use case diagram)
        if ((ParticipantKeywords.Contains(word) && !text.AsSpan(word.Length).StartsWith("/")) || SequenceKeywords.Contains(word) || IsSequenceArrow(text) ||
            IsSequenceSeparator(text) || SvekSyntax.IsUrl(text, out _) || text.StartsWith("@newpage", StringComparison.OrdinalIgnoreCase))
        {
            return StatementFamily.Sequence;
        }

        return StatementFamily.Other;
    }

    /// <summary>
    ///     Decides whether a statement is <c>newpage</c> without a title, which sequence diagrams and most graphs have.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    internal static bool IsPageBreak(string text) => text.Equals("newpage", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///     Decides whether a statement starts with a common keyword that is not a name: <c>title.a -&gt; B</c>,
    ///     <c>note.x -&gt; B</c>, <c>page -&gt; B</c> and <c>rotate : x</c> are about elements.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="word">Its first word.</param>
    /// <returns>True when it does.</returns>
    private static bool IsCommon(string text, string word) => PageKeywords.Contains(word)
        ? CommonStatements.EndsWord(text, word.Length)
        : SettingKeywords.Contains(word)
            ? CommonStatements.IsSetting(text) || IsWrongSetting(text, word)
            : word.Equals("skinparam", StringComparison.OrdinalIgnoreCase)
                ? SkinParams.IsSkinParam(text)
                : CommonKeywords.Contains(word) && !text.AsSpan(word.Length).StartsWith(".");

    /// <summary>
    ///     Decides whether a word, a number or a tag follows a word of the settings (<c>hide A</c>, <c>page 2</c>), or what
    ///     else names elements to hide (<c>hide *A</c>). No statement about an element of that name goes on so, and the
    ///     parser says what is wrong.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="word">Its first word.</param>
    /// <returns>True when one follows, and no arrow does.</returns>
    private static bool IsWrongSetting(string text, string word)
    {
        var rest = text.AsSpan(word.Length);
        var next = rest.TrimStart();

        // (hide *-- A and hide "1"-->A are links, and hide "a.b" is none)
        var closer = next.Length == 0 ? '\0' : next[0] switch { '"' => '"', '[' => ']', '(' => ')', _ => '\0' };
        var afterName = closer == '\0' ? next : next[(next[1..].IndexOf(closer) + 1)..];
        return next.Length > 0 && next.Length < rest.Length && !StartsWithArrowFromFirstWord(text)
            && (char.IsLetterOrDigit(next[0]) || next[0] is '@' or '$'
                || (next[0] is '*' or '_' or '#' or '"' or '[' or '(' && !afterName.ContainsAny("-.=~") && SvekVisibility.IsStatement(text)));
    }

    /// <summary>
    ///     Decides whether a statement is an aligned header or footer (<c>left header</c>, <c>right footer</c>, ...).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="word">Its first word.</param>
    /// <returns>True for an aligned page text.</returns>
    private static bool IsAlignedPageText(string text, string word)
    {
        if (!word.Equals("left", StringComparison.OrdinalIgnoreCase) && !word.Equals("right", StringComparison.OrdinalIgnoreCase) &&
            !word.Equals("center", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var rest = text[word.Length..].TrimStart();
        var next = FirstWord(rest);
        return next.ToLowerInvariant() is "header" or "footer" && CommonStatements.EndsWord(rest, next.Length);
    }

    /// <summary>
    ///     Decides whether a sequence diagram accepts a statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when the statement is a sequence or common statement.</returns>
    internal static bool AcceptsSequence(string text)
    {
        var word = FirstWord(text);
        if (word.Equals("end", StringComparison.OrdinalIgnoreCase) && !IsActivityEnd(text))
        {
            return true;
        }

        if (IsPartition(text))
        {
            return true;
        }

        // A participant may have the name of an activity keyword (Switch -> Router)
        if (ActivityKeywords.Contains(word) && StartsWithArrowFromFirstWord(text))
        {
            return IsSequenceArrow(text);
        }

        // ('||' is a separator of a state diagram; a space has a third bar)
        return text != "||" && Classify(text) is StatementFamily.Common or StatementFamily.Sequence && !IsActivityOnly(text);
    }

    /// <summary>
    ///     Decides whether a statement opens a partition with a title, which a sequence diagram has too: there <c>end</c>
    ///     closes it, and a brace after the title is text. A partition alone makes no sequence diagram.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for a partition.</returns>
    private static bool IsPartition(string text) =>
        FirstWord(text).Equals("partition", StringComparison.OrdinalIgnoreCase) && text.AsSpan().IndexOfAny(' ', '\t') > 0 && !SequenceMessageSyntax.IsMessage(text);

    /// <summary>
    ///     Decides whether an activity diagram of the new syntax accepts a statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when the statement is an activity or common statement.</returns>
    internal static bool AcceptsActivity(string text)
    {
        if (Classify(text) is StatementFamily.Common or StatementFamily.Activity || IsConnector(text))
        {
            return true;
        }

        // Group closers, colored tests, the group keywords, and labeled elseif or backward statements
        var word = FirstWord(text).ToLowerInvariant();
        return text == "}" || (text.StartsWith('#') && ColoredKeyword(text)) || word is "group" or "endgroup" or "groupend" or "break" ||
               word is "package" or "rectangle" or "card" ||
               (text.StartsWith('(') && (text.Contains("elseif", StringComparison.OrdinalIgnoreCase) ||
                                         text.Contains("else if", StringComparison.OrdinalIgnoreCase) ||
                                         text.Contains("backward", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    ///     Decides whether a statement is an action with a color or a stereotype before it (<c>#red:text;</c>,
    ///     <c>&lt;&lt;S&gt;&gt; :text;</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for such an action.</returns>
    private static bool IsDecoratedAction(string text) => ColonOfAction(text, text.StartsWith('#') ? EndOfColor(text, 0) : 0) > 0;

    /// <summary>
    ///     Decides whether a statement that starts with a color continues with an activity keyword
    ///     (<c>#red if (...)</c>, <c>#red while (...)</c>, <c>#red repeat</c>, <c>#red (A)</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for a colored activity statement.</returns>
    private static bool ColoredKeyword(string text)
    {
        var space = text.IndexOfAny([' ', '\t', '(']);
        if (space < 0)
        {
            return false;
        }

        var rest = text[space..].TrimStart();
        var word = FirstWord(rest).ToLowerInvariant();
        return word is "if" or "while" or "repeat" || rest.StartsWith('(');
    }

    /// <summary>
    ///     Decides whether a statement opens an action that continues on the next lines (<c>:text</c> without its
    ///     ending <c>;</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when the action continues.</returns>
    internal static bool OpensAction(string text)
    {
        var colon = -1;
        if (text.StartsWith(':'))
        {
            colon = 0;
        }
        else if (text.StartsWith('#'))
        {
            colon = text.IndexOf(':', StringComparison.Ordinal);
        }

        if (colon < 0 || (colon > 0 && text[..colon].Contains(' ', StringComparison.Ordinal)) || StartOfColoredKeyword(text) >= 0)
        {
            return false;
        }

        return !EndsAction(text[(colon + 1)..]);
    }

    /// <summary>
    ///     Decides whether a statement opens a <c>backward</c> whose text continues on the next lines.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when the text continues.</returns>
    private static bool OpensBackward(string text)
    {
        var rest = text.AsSpan();
        return SkipWord(ref rest, "backward") && rest.StartsWith(":") && EndOfBackward(text, 0, out _).End < 0;
    }

    /// <summary>
    ///     Finds the end of the text of a <c>backward</c> of one line: as in PlantUML, the first semicolon with nothing
    ///     but stereotypes and the text of the arrow back, in parentheses, after it.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="start">The index of the colon.</param>
    /// <param name="stereotypes">Receives the stereotypes after the semicolon.</param>
    /// <returns>
    ///     The index of the semicolon, or -1 when the text continues on the next line, and the index of the opening
    ///     parenthesis, or -1 when the arrow has no text.
    /// </returns>
    internal static (int End, int Open) EndOfBackward(string text, int start, out IReadOnlyList<string> stereotypes)
    {
        for (var i = text.IndexOf(';', start); i >= 0; i = text.IndexOf(';', i + 1))
        {
            var end = i + 1;
            stereotypes = ReadStereotypes(text, ref end);
            if (end == text.Length || (text[end] == '(' && text.EndsWith(')')))
            {
                return (i, end == text.Length ? -1 : end);
            }
        }

        stereotypes = [];
        return (-1, -1);
    }

    /// <summary>
    ///     Decides whether a line ends an action (see <see cref="EndOfAction"/>).
    /// </summary>
    /// <param name="text">The line.</param>
    /// <returns>True when the line ends the action.</returns>
    internal static bool EndsAction(string text) => EndOfAction(text, out _) >= 0;

    /// <summary>
    ///     Finds the end of the text of an action or of another statement: the first place after which only stereotypes
    ///     and one address follow.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="stereotypes">Receives the stereotypes after the text.</param>
    /// <param name="withAddress">Whether an address may follow; PlantUML reads none after a test and in a loop.</param>
    /// <param name="withSemicolon">Whether a semicolon ends the text, as in an action, or the statement has none.</param>
    /// <returns>
    ///     The index of the semicolon, or -1 when the action goes on after the line. Without a semicolon, the index after
    ///     the text and before the white space that follows it.
    /// </returns>
    internal static int EndOfAction(string text, out IReadOnlyList<string> stereotypes, bool withAddress = true, bool withSemicolon = true)
    {
        var end = 0;
        while (text.AsSpan(end).IndexOfAny(withSemicolon ? ";" : "<[") is var next and >= 0)
        {
            var start = end + next;
            end = withSemicolon ? start + 1 : start;
            stereotypes = ReadStereotypes(text, ref end);
            if (withAddress)
            {
                SvekSyntax.SkipAddress(text, ref end);
            }

            if (end == text.Length)
            {
                return withSemicolon ? start : text.AsSpan(0, start).TrimEnd().Length;
            }

            // (No text can end inside what was read, so that a long line is read once)
            end = Math.Max(end, start + 1);
        }

        stereotypes = [];
        return withSemicolon ? -1 : text.AsSpan().TrimEnd().Length;
    }

    /// <summary>
    ///     Reads the stereotypes after the text of a statement, with the white space around them. As in PlantUML, they hold
    ///     no angle bracket, so that <c>&lt;&lt;b; &lt;&lt;c&gt;&gt;</c> is a text and a stereotype.
    /// </summary>
    /// <param name="text">The line.</param>
    /// <param name="index">The index after the text; advanced past what is read.</param>
    /// <returns>The texts between the brackets.</returns>
    internal static IReadOnlyList<string> ReadStereotypes(ReadOnlySpan<char> text, ref int index)
    {
        var names = new List<string>();
        while (true)
        {
            index = text.Length - text[index..].TrimStart().Length;
            var rest = text[index..];
            var length = rest.StartsWith("<<") ? rest[2..].IndexOfAny('<', '>') : -1;
            if (length <= 0 || !rest[(length + 2)..].StartsWith(">>"))
            {
                return names;
            }

            names.Add(rest.Slice(2, length).Trim().ToString());
            index += length + 4;
        }
    }

    /// <summary>
    ///     Finds the colon that starts an action, after the stereotypes that may come before it. As in PlantUML, these
    ///     end at the first <c>&gt;&gt;</c> before a colon, whatever they hold.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="start">The index after the color, or 0.</param>
    /// <returns>The index of the colon, or -1 when the statement goes on otherwise.</returns>
    internal static int ColonOfAction(string text, int start)
    {
        SvekSyntax.SkipSpaces(text, ref start);
        if (string.CompareOrdinal(text, start, "<<", 0, 2) != 0)
        {
            return start < text.Length && text[start] == ':' ? start : -1;
        }

        for (var close = start + 3 <= text.Length ? text.IndexOf(">>", start + 3, StringComparison.Ordinal) : -1; close >= 0; close = text.IndexOf(">>", close + 1, StringComparison.Ordinal))
        {
            var colon = close + 2;
            SvekSyntax.SkipSpaces(text, ref colon);
            if (colon < text.Length && text[colon] == ':')
            {
                return colon;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Decides whether a statement is an activity connector <c>(A)</c>: a short name in parentheses alone, or with a
    ///     semicolon.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for a connector.</returns>
    private static bool IsConnector(string text)
    {
        var name = text.EndsWith(';') ? text[..^1] : text;
        return name.Length is >= 3 and <= 34 && name[0] == '(' && name.IndexOf(')', StringComparison.Ordinal) == name.Length - 1;
    }

    /// <summary>
    ///     Gets the type of diagram, drawn or not, that a statement declares something of, or null.
    /// </summary>
    /// <remarks>
    ///     A keyword that is the left end of an arrow (<c>Agent -&gt; : x</c>) names a participant, not a type
    ///     (see <see cref="StartsWithArrowFromFirstWord"/>).
    /// </remarks>
    /// <param name="text">The statement text.</param>
    /// <returns>The type, or null.</returns>
    internal static string? OtherType(string text)
    {
        // Markers written with brackets come first: [*] at an arrow is a state, [x] a component, (x) a use case, and
        // [x] followed by a gantt verb a gantt chart
        if (TryFindMessageArrow(text, out var left, out var run, out var right)
            && (left.StartsWith("[*]", StringComparison.Ordinal) || run.EndsWith("[*]", StringComparison.Ordinal) || right.StartsWith("[*]", StringComparison.Ordinal)))
        {
            return "state";
        }

        if (text.StartsWith('[') && IsGantt(text))
        {
            return "gantt";
        }

        if (text.StartsWith('['))
        {
            return "component";
        }

        if (text.StartsWith('(') && text.Contains(')', StringComparison.Ordinal))
        {
            return "usecase";
        }

        // A keyword names a type only when it declares something: a word that an arrow starts from is a name, and one with
        // values in parentheses a macro
        var word = DeclarationWord(text);
        foreach (var (keyword, type) in OtherTypeKeywords)
        {
            if (word.Equals(keyword, StringComparison.OrdinalIgnoreCase))
            {
                return type;
            }
        }

        // A timing diagram's time statements start with @
        return text.StartsWith('@') && text.Length > 1 && (char.IsAsciiDigit(text[1]) || text[1] == '+') ? "timing" : null;
    }

    /// <summary>
    ///     Gives the hint of a type that is not drawn.
    /// </summary>
    /// <param name="detected">The detected type.</param>
    /// <returns>The hint.</returns>
    public static string UnsupportedHint(DetectedDiagram detected)
    {
        ArgumentNullException.ThrowIfNull(detected);
        var drawn = SupportedTypes.Count == 0
            ? "no PlantUML diagram type yet"
            : "only " + JoinTypes(SupportedTypes.Order(StringComparer.Ordinal).ToList()) + " diagrams";
        return string.Create(
            CultureInfo.InvariantCulture,
            $"this version draws {drawn}; render this '{detected.DiagramType}' diagram with PlantUML itself");
    }

    /// <summary>
    ///     Gets the first word of a statement: the letters (and digits) before the first other character.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The word, possibly empty.</returns>
    internal static string FirstWord(string text)
    {
        var i = 0;
        while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] == '_'))
        {
            i++;
        }

        return text[..i];
    }

    /// <summary>
    ///     Decides whether an <c>end</c> statement belongs to an activity diagram (<c>end fork</c>, <c>end split</c>,
    ///     <c>end merge</c>, <c>end while</c>, or <c>end</c> as the end node is ambiguous and taken as a sequence
    ///     block end).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for an activity-only end.</returns>
    private static bool IsActivityEnd(string text)
    {
        var rest = text[3..].Trim().ToLowerInvariant();
        return rest is "fork" or "split" or "merge" or "while" or "switch" or "repeat";
    }

    /// <summary>
    ///     Decides whether a statement accepted by keyword is still only an activity statement (an <c>else</c> with a
    ///     parenthesized label).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for an activity-only statement.</returns>
    private static bool IsActivityOnly(string text)
    {
        var word = FirstWord(text).ToLowerInvariant();
        var rest = text[word.Length..].TrimStart();
        return word == "else" && rest.StartsWith('(');
    }

    /// <summary>
    ///     Decides whether a statement is a sequence separator: a divider <c>== x ==</c>, a delay <c>...</c> (also with the
    ///     one character that has three dots, at both ends), or a space <c>|||</c> / <c>||45||</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for a separator.</returns>
    private static bool IsSequenceSeparator(string text) =>
        text.StartsWith("==", StringComparison.Ordinal) || text.StartsWith("...", StringComparison.Ordinal) ||
        text.StartsWith("||", StringComparison.Ordinal) ||
        (text.StartsWith('\u2026') && (text.EndsWith('\u2026') || text.EndsWith("...", StringComparison.Ordinal)));

    /// <summary>
    ///     Decides whether a statement is a sequence message: a participant (or an end on the diagram border), an arrow
    ///     and a participant (or an end on the diagram border).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for a message.</returns>
    internal static bool IsSequenceArrow(string text) =>
        TryFindMessageArrow(text, out var left, out var run, out var right)
        && (IsParticipantEnd(left, isLeft: true) || IsBorderStart(left))
        && (IsParticipantEnd(right, isLeft: false) || IsBorderEnd(run, right));

    /// <summary>
    ///     Decides whether the first word of a statement is the whole left end of an arrow (<c>Agent -&gt; Bob</c>,
    ///     <c>Agent -&gt; : call tool</c>, <c>node --&gt; db</c>).
    /// </summary>
    /// <remarks>
    ///     Such a word names a participant or an element that the arrow starts from; it does not declare one, even when
    ///     it is spelled like a declaration keyword (<c>agent</c>, <c>node</c>, <c>class</c>, <c>state</c>, ...). The
    ///     keyword rules of the other types and of the graph families ignore it, so that one unreadable message from a
    ///     participant named <c>Agent</c> stays a sequence syntax error at its own line instead of turning the whole
    ///     diagram into a deployment diagram. A declaration followed by an arrow (<c>agent A --&gt; B</c>) keeps its
    ///     keyword, because its left end holds more than the first word.
    /// </remarks>
    /// <param name="text">The statement text.</param>
    /// <returns>True when the first word is the left end of an arrow.</returns>
    internal static bool StartsWithArrowFromFirstWord(string text)
    {
        var word = FirstWord(text);
        return word.Length > 0 && TryFindMessageArrow(text, out var left, out _, out _)
            && left.Equals(word, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Finds the arrow of a message before its label: the first run of arrow characters that holds a dash or a
    ///     dot and a head or a dash pair.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="left">Receives the trimmed text before the arrow.</param>
    /// <param name="run">Receives the arrow.</param>
    /// <param name="right">Receives the trimmed text after the arrow, up to the label.</param>
    /// <returns>True when the statement has an arrow before its label.</returns>
    private static bool TryFindMessageArrow(string text, out string left, out string run, out string right)
    {
        // The label starts at the first colon outside a quoted name
        var colon = 0;
        while (colon < text.Length && text[colon] != ':')
        {
            colon = EndOfQuoted(text, colon) + 1;
        }

        var head = text[..Math.Min(colon, text.Length)];
        for (var i = 0; i < head.Length; i++)
        {
            i = EndOfQuoted(head, i);
            if (head[i] is not ('-' or '.'))
            {
                continue;
            }

            if (IsArrowRun(head, i, out var runStart, out var runEnd))
            {
                left = head[..runStart].Trim();
                run = head[runStart..runEnd];
                right = head[runEnd..].Trim();
                return true;
            }

            // When a run is no arrow, no part of it is one. Reading each part of a long run again would take seconds
            i = runEnd - 1;
        }

        left = run = right = string.Empty;
        return false;
    }

    /// <summary>
    ///     Gets the index of the quote that closes a quoted name.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of a character.</param>
    /// <returns>The index of the closing quote, or the same index when no quoted name starts there.</returns>
    private static int EndOfQuoted(string text, int index) =>
        text[index] == '"' && text.IndexOf('"', index + 1) is var close and > 0 ? close : index;

    /// <summary>
    ///     Decides whether the end before an arrow is on the diagram border: <c>[</c>, <c>]</c>, or <c>?</c>, optionally
    ///     followed by a circle <c>o</c> or a cross <c>x</c>.
    /// </summary>
    /// <param name="end">The trimmed text before the arrow.</param>
    /// <returns>True for a border end.</returns>
    private static bool IsBorderStart(string end) =>
        end.Length is 1 or 2 && end[0] is '[' or ']' or '?' && (end.Length == 1 || end[1] is 'o' or 'x');

    /// <summary>
    ///     Decides whether the end after an arrow is on the diagram border: a <c>?</c> (or a lone bracket) after the
    ///     arrow, or an arrow that ends with <c>]</c> after its head or body (a circle or a cross between them),
    ///     followed only by the activation shorthands.
    /// </summary>
    /// <param name="run">The arrow.</param>
    /// <param name="right">The trimmed text after the arrow, up to the label.</param>
    /// <returns>True for a border end.</returns>
    private static bool IsBorderEnd(string run, string right)
    {
        var rest = right.TrimEnd('+', '-', '*', '!', ' ');
        if (rest is "?" or "]" or "[")
        {
            return true;
        }

        if (rest.Length > 0 || !run.EndsWith(']'))
        {
            return false;
        }

        // The ']' must follow the head or the body (not close a color, as in -[#red])
        var body = run[..^1];
        if (body.Length > 0 && body[^1] is 'o' or 'x')
        {
            body = body[..^1];
        }

        return body.Length > 0 && body[^1] is '>' or '-' or '<' or '/' or '\\';
    }

    /// <summary>
    ///     Finds the run of arrow characters around a dash or a dot and checks that it is an arrow.
    /// </summary>
    /// <param name="head">The part of the statement before the label.</param>
    /// <param name="index">The index of a dash or a dot.</param>
    /// <param name="runStart">Receives the start of the run.</param>
    /// <param name="runEnd">Receives the end of the run (exclusive).</param>
    /// <returns>True when the run is an arrow (a head, or at least two dashes).</returns>
    private static bool IsArrowRun(string head, int index, out int runStart, out int runEnd)
    {
        static bool IsArrowChar(char c) => c is '-' or '.' or '<' or '>' or '\\' or '/' or 'x' or 'o' or '*' or '[' or ']' or '#';
        runStart = index;
        while (runStart > 0 && head[runStart - 1] is '<' or '\\' or '/' or '-' or '.')
        {
            runStart--;
        }

        // A circle or a cross after white space is part of the arrow (Class x<- B), not a name (x->B)
        if (runStart > 1 && head[runStart - 1] is 'x' or 'o' && char.IsWhiteSpace(head[runStart - 2]))
        {
            runStart--;
        }

        // A color in brackets (-[#red]>) is part of the arrow
        runEnd = index;
        while (runEnd < head.Length && (IsArrowChar(head[runEnd]) || (runEnd > index && head[runEnd - 1] == '[' && head[runEnd] != ']')))
        {
            if (head[runEnd] == '[')
            {
                var close = head.IndexOf(']', runEnd);
                runEnd = close < 0 ? head.Length : close + 1;
                continue;
            }

            if (head[runEnd] is 'x' or 'o' && runEnd + 1 < head.Length && char.IsAsciiLetterOrDigit(head[runEnd + 1]))
            {
                break;
            }

            runEnd++;
        }

        var run = head[runStart..runEnd];
        return run.Contains('>', StringComparison.Ordinal) || run.Contains('<', StringComparison.Ordinal) ||
               run.Contains("--", StringComparison.Ordinal) || run.Contains("-\\", StringComparison.Ordinal) ||
               run.Contains("-/", StringComparison.Ordinal) || run.Contains("\\-", StringComparison.Ordinal) ||
               run.Contains("/-", StringComparison.Ordinal) || run.EndsWith("-x", StringComparison.Ordinal) ||
               run.EndsWith("-o", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Decides whether one end of a message can be a sequence participant: a name not in brackets or parentheses
    ///     (which belong to other types).
    /// </summary>
    /// <param name="end">The trimmed text of the end.</param>
    /// <param name="isLeft">Whether it is the end before the arrow.</param>
    /// <returns>True when the end can be a participant.</returns>
    private static bool IsParticipantEnd(string end, bool isLeft)
    {
        if (end.Length == 0)
        {
            return false;
        }

        // The end after the arrow may carry the activation shorthands (++, --, **, !!) and a color
        if (!isLeft)
        {
            end = end.TrimEnd('+', '-', '*', '!', ' ');
        }

        return end.Length > 0 && end[0] is not '(' and not '[' && end[^1] is not ')' and not ']';
    }
    /// <summary>
    ///     Decides whether a bracketed statement is a gantt task statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True for a gantt statement.</returns>
    private static bool IsGantt(string text)
    {
        var close = text.IndexOf(']', StringComparison.Ordinal);
        var rest = close < 0 ? string.Empty : text[(close + 1)..].TrimStart().ToLowerInvariant();
        return rest.StartsWith("lasts", StringComparison.Ordinal) || rest.StartsWith("requires", StringComparison.Ordinal) ||
               rest.StartsWith("starts", StringComparison.Ordinal) || rest.StartsWith("ends", StringComparison.Ordinal) ||
               rest.StartsWith("happens", StringComparison.Ordinal) || rest.StartsWith("is ", StringComparison.Ordinal);
    }

    /// <summary>
    ///     Shortens a statement for a message. A pair of surrogates stays whole, because an XML writer refuses half of one.
    /// </summary>
    /// <param name="text">The statement.</param>
    /// <returns>At most 60 characters.</returns>
    internal static string Shorten(string text)
    {
        // Of a statement of several lines, a message shows the first
        if (text.IndexOf('\n', StringComparison.Ordinal) is var end && end >= 0)
        {
            text = text[..end] + "...";
        }

        return text.Length <= 60 ? text : string.Concat(text.AsSpan(0, char.IsHighSurrogate(text[56]) ? 56 : 57), "...");
    }

    /// <summary>
    ///     Computes the Levenshtein distance of two words, for the nearest-tag hint.
    /// </summary>
    /// <param name="a">The first word.</param>
    /// <param name="b">The second word.</param>
    /// <returns>The number of edits.</returns>
    internal static int EditDistance(string a, string b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }
}

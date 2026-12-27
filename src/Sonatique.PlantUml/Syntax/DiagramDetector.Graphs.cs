// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Text.RegularExpressions;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Syntax;

/// <content>
///     The detection of the diagram families that PlantUML lays out with Graphviz, tried in the order of PlantUML's
///     factories (<c>PSystemBuilder</c>): the class family (class and object diagrams), the description family (use
///     case, component, and deployment diagrams), and the state diagram.
/// </content>
internal static partial class DiagramDetector
{
    /// <summary>The keywords that start a statement of the class family.</summary>
    private static readonly HashSet<string> ClassFamilyKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "abstract", "interface", "enum", "annotation", "entity", "exception", "struct", "protocol", "metaclass",
        "stereotype", "record", "dataclass", "static", "circle", "diamond", "object", "map", "json", "package",
        "namespace", "together", "remove", "restore", "url",
    };

    /// <summary>
    ///     The keywords of the class family whose opening brace may stand alone on the line after the declaration.
    /// </summary>
    private static readonly HashSet<string> BraceOnNextLineKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "abstract", "interface", "enum", "annotation", "entity", "exception", "struct", "protocol", "metaclass",
        "stereotype", "record", "dataclass", "static", "package",
    };

    /// <summary>The keywords that open a frame of a class diagram in another shape than a package's.</summary>
    private static readonly HashSet<string> FrameKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "rectangle", "hexagon", "node", "artifact", "folder", "file", "frame", "cloud", "action", "process", "database",
        "storage", "component", "card", "queue", "stack",
    };

    /// <summary>The keywords that declare an element of the description family.</summary>
    private static readonly HashSet<string> DescriptionKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "actor", "usecase", "component", "interface", "node", "artifact", "cloud", "folder", "frame", "storage",
        "rectangle", "card", "file", "stack", "agent", "hexagon", "person", "boundary", "control", "entity",
        "collections", "queue", "database", "label", "port", "portin", "portout", "package", "together", "action",
        "process", "archimate", "remove", "restore", "circle",
    };

    /// <summary>
    ///     The keywords that take any text after them, wherever they stand (<c>skinparam</c> is among them because every
    ///     parser reads it as a setting, so a link that starts with it would get lost, and <c>scale</c> because
    ///     <c>scale 0.5</c> would read as a link from 0 to 5).
    /// </summary>
    private static readonly HashSet<string> TextKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "alt", "opt", "loop", "par", "par2", "break", "critical", "group", "partition", "box", "newpage", "mainframe", "title",
        "header", "footer", "caption", "legend", "skinparam", "scale",
    };

    /// <summary>The keywords that name a use case diagram among the description family.</summary>
    private static readonly HashSet<string> UseCaseKeywords = new(StringComparer.OrdinalIgnoreCase) { "actor", "usecase" };

    /// <summary>The keywords that name a component diagram among the description family.</summary>
    private static readonly HashSet<string> ComponentKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "component", "interface", "port", "portin", "portout",
    };

    /// <summary>
    ///     Detects the kinds that PlantUML tries after a graph diagram that <see cref="Detect"/> found, when that one
    ///     refuses a name (see <see cref="PlantUmlException.NextKindMayDraw"/>).
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The other graph families that accept every statement, in PlantUML's order.</returns>
    public static IEnumerable<DetectedDiagram> DetectNext(PreprocessedSource source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        return DetectGraphs([.. source.Block.Statements.Where(s => s.Text.Length > 0)], cancellationToken).Skip(1);
    }

    /// <summary>
    ///     Detects the graph diagram families in PlantUML's order: the class family, the description family, and the
    ///     state diagram.
    /// </summary>
    /// <param name="statements">The non-empty statements.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The types of the families that accept every statement, each found when it is asked for.</returns>
    private static IEnumerable<DetectedDiagram> DetectGraphs(IReadOnlyList<SourceStatement> statements, CancellationToken cancellationToken)
    {
        var outer = Each(OuterStatements(statements, withActions: false, cancellationToken), cancellationToken);
        var isAlone = true;
        var elements = Each(OuterStatements(statements, withActions: false, cancellationToken, withElementTexts: true), cancellationToken);

        // The class family: every statement outside the bodies is a class statement, or declares an element of another kind
        var classOuter = Each(ClassOuterStatements(elements), cancellationToken);
        var mixes = false;
        bool AcceptsMixed(string text)
        {
            var allows = MixedElements.AllowsMixing(text);
            mixes |= allows;
            return allows || MixedElements.Declares(text, mixes) || MixedElements.TextCloser(text) is not null;
        }

        var isClass = classOuter.All(s => AcceptsMixed(s.Text) || AcceptsClass(s));
        if (isClass && !mixes && classOuter.Any(s => MixedElements.TextCloser(s.Text) is not null))
        {
            // An element with a text over several lines is in both families, also one that starts with a word of the class
            // family, so there the exact form of the others decides
            var beforeBrace = statements.Zip(statements.Skip(1)).Where(p => p.Second.Text == "{").Select(p => p.First).ToHashSet();
            isClass = !classOuter.Any(s => MixedElements.TextCloser(s.Text) is null && IsOtherwiseInClass(s.Text, beforeBrace.Contains(s)));
        }

        elements = Each(ClassOuterStatements(elements, tablesOnly: true), cancellationToken);
        var isDescription = new Lazy<bool>(() => elements.All(AcceptsDescription));

        // (a text that PlantUML's class diagram refuses is a class diagram here when no description diagram draws it)
        var hasTexts = classOuter.Any(s => MixedElements.TextCloser(s.Text) is not null);
        var descriptionFirst = isClass && !mixes && !hasTexts && HasElementOfDescription(outer) && isDescription.Value;
        if (descriptionFirst)
        {
            yield return Description() with { NextKindMayDraw = true };
        }

        if (isClass)
        {
            isAlone = false;
            var first = classOuter.FirstOrDefault(s => Classify(s.Text) != StatementFamily.Common) ?? classOuter.First();
            var declaration = classOuter.FirstOrDefault(s => FirstWord(s.Text) is not ("package" or "namespace" or "together") && DeclaresClass(s));
            var type = declaration is not null && FirstWord(declaration.Text).ToLowerInvariant() is "object" or "map" ? "object" : "class";
            yield return new DetectedDiagram(type, FirstWord(first.Text), first.Location);
        }

        if (!descriptionFirst && isDescription.Value)
        {
            yield return Description();
        }

        // The state diagram. A name in quotes at a transition, which PlantUML refuses, is only read where no other family
        // accepts the text
        outer = Each(ClassOuterStatements(outer, tablesOnly: true), cancellationToken);
        if (outer.All(s => AcceptsState(s, isAlone)) && outer.Any(s => Classify(s.Text) != StatementFamily.Common) && LegacyBar(outer) is null)
        {
            var first = outer.First(s => Classify(s.Text) != StatementFamily.Common);
            yield return new DetectedDiagram("state", FirstWord(first.Text), first.Location);
        }

        // The description family: use case, then component, then deployment by the constructs it uses
        DetectedDiagram Description()
        {
            isAlone = false;
            var first = elements.FirstOrDefault(s => Classify(s.Text) != StatementFamily.Common) ?? elements.First();
            var type = "deployment";
            if (elements.Any(IsUseCaseConstruct))
            {
                type = "usecase";
            }
            else if (elements.Any(IsComponentConstruct))
            {
                type = "component";
            }

            return new DetectedDiagram(type, FirstWord(first.Text), first.Location);
        }
    }

    /// <summary>
    ///     Decides whether a statement without a body reads as a package but is a link in PlantUML's class diagram:
    ///     <c>package x=y</c> and <c>namespace x.y</c> link <c>y</c> to a class with the name of the keyword.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it is.</returns>
    internal static bool IsLinkOfPackage(SourceStatement statement)
    {
        var word = FirstWord(statement.Text).ToLowerInvariant();
        return word is "package" or "namespace" && statement.Text[^1] is not ('{' or '}')
            && SvekSyntax.TryReadLink(statement, out var link) && (word == "namespace" || link.Arrow.Doubled);
    }

    /// <summary>
    ///     Decides whether a statement that <see cref="AcceptsClass"/> accepts is one that PlantUML has in a description
    ///     diagram only: a package without a body (but <c>package x=y</c> is a link), an interface, a circle or an entity
    ///     with two names without quotes (<c>interface Foo as F</c>), and a circle with a tag at its name (<c>() D$x</c>).
    /// </summary>
    /// <param name="outer">The statements outside multi-line text blocks.</param>
    /// <returns>True when there is such a statement.</returns>
    private static bool HasElementOfDescription(IEnumerable<SourceStatement> outer)
    {
        var package = false;
        foreach (var statement in outer)
        {
            // (a class diagram draws package x.-y as a link, and only it takes the brace of a package on the next line)
            var text = statement.Text;
            if (package)
            {
                return true;
            }

            var word = DeclarationWord(text).ToLowerInvariant();
            package = word == "package" && DeclaresClass(statement) && text[^1] is not ('{' or '}')
                && !(SvekSyntax.TryReadLink(statement, out var link) && link.Arrow.Text.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '~')));
            var i = word.Length;
            if ((word is "interface" or "circle" or "entity" && NextIsPlainName() && SvekSyntax.TryKeyword(text, ref i, "as") && NextIsPlainName())
                || (text.StartsWith("()", StringComparison.Ordinal) && SvekSyntax.TryReadName(text, ref i, out var circle) && circle.Text.IndexOf('$', StringComparison.Ordinal) > 0))
            {
                return true;
            }

            bool NextIsPlainName()
            {
                SvekSyntax.SkipSpaces(text, ref i);
                var isPlain = SvekSyntax.TryReadName(text, ref i, out var name) && name.Kind == SvekNameKind.Plain;
                SvekSyntax.SkipSpaces(text, ref i);
                return isPlain;
            }
        }

        return package;
    }

    /// <summary>
    ///     Finds what closes the text of an element that goes on over the next lines, as PlantUML's
    ///     <c>CommandCreateElementMultilines</c> and <c>CommandArchimateMultilines</c> read it: <c>component C [</c> or
    ///     <c>component C as "</c>, with stereotypes, an address and a color after the name.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The closer, or null when the statement opens no such text.</returns>
    internal static string? ElementTextCloser(string text)
    {
        var word = FirstWord(text);
        if (!DescriptionKeywords.Contains(word) || text.EndsWith(']'))
        {
            return null;
        }

        // (usecase/ is a business use case)
        var i = word.Length;
        i += i < text.Length && text[i] == '/' ? 1 : 0;
        SvekSyntax.SkipSpaces(text, ref i);
        if (word.Equals("archimate", StringComparison.OrdinalIgnoreCase))
        {
            SkipColor(ref i);
        }

        var name = i;
        while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '.'))
        {
            i++;
        }

        if (i == name || !char.IsWhiteSpace(text[name - 1]))
        {
            return null;
        }

        Stereotype.ReadNames(text, ref i);
        SvekSyntax.SkipAddress(text, ref i);
        SvekSyntax.SkipSpaces(text, ref i);
        SkipColor(ref i);
        if (i < text.Length && text[i] == '[')
        {
            return BracketCloser;
        }

        if (!SvekSyntax.TryKeyword(text, ref i, "as"))
        {
            return null;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return i < text.Length && SvekSyntax.IsQuote(text[i]) && !text.Skip(i + 1).Any(SvekSyntax.IsQuote) ? QuoteCloser : null;

        void SkipColor(ref int at)
        {
            if (at < text.Length && text[at] == '#')
            {
                at = EndOfColor(text, at);
                SvekSyntax.SkipSpaces(text, ref at);
            }
        }
    }

    /// <summary>
    ///     Decides whether a statement is a link of the legacy activity diagram: one from the start <c>(*)</c> or
    ///     <c>(*top)</c>, or one to the end <c>(*)</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    private static bool IsLegacyLink(string text) =>
        Classify(text) != StatementFamily.Common && TryFindMessageArrow(text, out var left, out _, out var right)
        && (left.StartsWith("(*)", StringComparison.Ordinal) || left.StartsWith("(*top)", StringComparison.OrdinalIgnoreCase)
            || right.StartsWith("(*)", StringComparison.Ordinal));

    /// <summary>
    ///     Finds the bar <c>==b==</c> of a diagram that PlantUML reads as a legacy activity diagram, which it tries before
    ///     the state diagram: every statement is a link of its form, without a label after a colon, or a common one.
    /// </summary>
    /// <param name="outer">The statements outside multi-line text blocks.</param>
    /// <returns>The first statement with a bar, or null when there is none or the diagram is no such one.</returns>
    private static SourceStatement? LegacyBar(IEnumerable<SourceStatement> outer)
    {
        var bar = outer.FirstOrDefault(s => s.Text.Contains("==", StringComparison.Ordinal) && SvekSyntax.TryReadLink(s, out var link) && link.HasBar);
        return bar is not null && outer.All(s => LegacyStatement().IsMatch(s.Text) || (FormOfNote(s.Text) is null && Classify(s.Text) == StatementFamily.Common))
            ? bar
            : null;
    }

    /// <summary>A note beside the last element, or a link of a legacy activity diagram (without a name or an arrow twice, so in linear time).</summary>
    [GeneratedRegex(
        @"\A(?:note\s+(?:(?:left|right|top|bottom|on|link)\s*)+(?!\s*of\b).*"
        + @"|(?:(?>[\p{L}\p{N}][\p{L}\p{N}_]*)(?:(?=\.)|(?>[\p{L}\p{N}_.]*))|==+[\p{L}\p{N}_.]+==+|""[^""]+"")\s*[-.][^>\s]*>\s*(?:\[[^\]]+\]\s*)?(?:\w.*|==+[\p{L}\p{N}_.]+==+|""[^""]+""))\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LegacyStatement();

    /// <summary>
    ///     Finds the statements whose keyword takes the rest of the line as its text (<c>loop</c>, <c>title</c>, ...), so
    ///     that a link after it is no link (<c>loop "a" -- "b"</c>). <c>return</c> does so after a message only, and
    ///     <c>else</c>, <c>also</c> and <c>end</c> after the start of a group only; elsewhere, and in a message
    ///     (<c>loop -&gt; B</c>), they are names.
    /// </summary>
    /// <param name="outer">The statements outside multi-line text blocks.</param>
    /// <returns>The statements that hold a text.</returns>
    private static HashSet<SourceStatement> StatementsWithText(IEnumerable<SourceStatement> outer)
    {
        var found = new HashSet<SourceStatement>();
        var (inGroup, afterMessage) = (false, false);
        foreach (var statement in outer)
        {
            var word = FirstWord(statement.Text).ToLowerInvariant();
            if (!SequenceMessageSyntax.IsMessage(statement.Text)
                && ((TextKeywords.Contains(word) && (!CommonKeywords.Contains(word) || IsCommon(statement.Text, word))) || (word == "return" && afterMessage) || (word is "else" or "also" or "end" && inGroup)))
            {
                found.Add(statement);
                inGroup |= SequenceKeywords.Contains(word) || word == "partition";
            }
            else
            {
                afterMessage |= IsSequenceArrow(statement.Text);
            }
        }

        return found;
    }

    /// <summary>
    ///     Finds the statements that a sequence diagram has for its life lines and that read as links too, because the name
    ///     holds a dotted arrow (<c>activate x.y</c>) or a color follows the arrow (<c>A--#red</c>). As in PlantUML, a life
    ///     line ends after a message or its own activation only, and the message after <c>create x.y</c> goes to
    ///     <c>x.y</c>; elsewhere they are links.
    /// </summary>
    /// <param name="outer">The statements outside multi-line text blocks.</param>
    /// <returns>The statements that are no links.</returns>
    private static HashSet<SourceStatement> StatementsOfLifeLines(IEnumerable<SourceStatement> outer)
    {
        var found = new HashSet<SourceStatement>();
        var active = new HashSet<string>(StringComparer.Ordinal);
        var afterMessage = false;
        (SourceStatement Statement, string Name)? create = null;
        foreach (var statement in outer)
        {
            var text = statement.Text;
            if (SequenceMessageSyntax.IsMessage(text))
            {
                var message = SequenceMessageSyntax.Read(text);
                var (from, to) = message.Reversed ? (message.Right, message.Left) : (message.Left, message.Right);
                if (create is var (creation, created) && (to ?? from)?.Code == created && (to is null || from?.Code != created))
                {
                    found.Add(creation);
                }

                (create, afterMessage) = (null, true);
            }
            else if (SequenceMessageSyntax.ReadActivation(text) is var (name, opens, end))
            {
                if (opens)
                {
                    active.Add(name);
                }
                else if ((afterMessage || active.Contains(name)) && text[end..] is ['#', .. var color] && color.All(char.IsAsciiLetterOrDigit) && SkinParams.TryParseColor(text[end..], out _))
                {
                    found.Add(statement);
                }
            }
            else if (FirstWord(text).ToLowerInvariant() is "activate" or "deactivate" or "destroy" or "create" && DeclaresElement(text, isParticipant: true, out var nameEnd))
            {
                var word = FirstWord(text).ToLowerInvariant();
                var participant = text[word.Length..nameEnd].Trim();
                if (word == "create")
                {
                    if (create is var (earlier, _))
                    {
                        found.Add(earlier);
                    }

                    create = (statement, participant);
                }
                else if (word == "activate" || afterMessage || active.Contains(participant))
                {
                    active.Add(participant);
                    found.Add(statement);
                }
            }
        }

        if (create is var (last, _))
        {
            found.Add(last);
        }

        return found;
    }

    /// <summary>
    ///     Decides whether a statement is a relationship that only the graph families draw, so a sequence diagram refuses
    ///     it: a link that is no message in PlantUML's grammar (for its ends, its arrow, or what stands at the arrow),
    ///     also one with a waved body, which only a description diagram has.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it is.</returns>
    internal static bool IsClassOnlyLink(SourceStatement statement)
    {
        ArgumentNullException.ThrowIfNull(statement);

        // ('?o-> A' reads as a link with the end '?o', and 'participant x.y' as one with a cross; '==a== --> ==b==' is a
        // divider in a sequence diagram)
        return !SequenceMessageSyntax.IsMessage(statement.Text)
            && !DeclaresParticipant(statement.Text)
            && !(statement.Text.StartsWith("==", StringComparison.Ordinal) && statement.Text.EndsWith("==", StringComparison.Ordinal))
            && (SvekSyntax.TryReadLink(statement, out _) || (SvekSyntax.TryReadLink(statement, out var link, description: true) && link.Arrow.Waved));
    }

    /// <summary>
    ///     Decides whether a statement that may read as a link declares a participant whose name holds a dotted arrow
    ///     (<c>participant x.y</c>). As in PlantUML, several colors leave it a link.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    private static bool DeclaresParticipant(string text) =>
        ParticipantKeywords.Contains(FirstWord(text)) && DeclaresElement(text, isParticipant: true, out var end)
        && !(text.AsSpan(end).TrimStart() is ['#', ..] colors && colors.IndexOfAny(';', ':') >= 0);

    /// <summary>
    ///     Decides whether a statement that starts with a keyword and may read as a link declares a participant or an
    ///     element. As in PlantUML, a name without quotes has only dots of an arrow: <c>node x.y</c> does,
    ///     <c>node x=y</c> does not. Only a participant has an at sign in it, and only an element a tag after it.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="isParticipant">Whether it is for a sequence diagram.</param>
    /// <param name="end">Receives the index after a name without quotes, else the index of the name.</param>
    /// <returns>True when it does.</returns>
    private static bool DeclaresElement(string text, bool isParticipant, out int end)
    {
        end = FirstWord(text).Length;
        SvekSyntax.SkipSpaces(text, ref end);
        while (end < text.Length && SequenceMessageSyntax.IsNameChar(text[end]) && (isParticipant || text[end] != '@'))
        {
            end++;
        }

        return SvekSyntax.IsDeclarationOfName(text)
            && (end == text.Length || char.IsWhiteSpace(text[end]) || text[end] is '#' or '<' or '[' or '"' || (text[end] == '$' && !isParticipant));
    }

    /// <summary>
    ///     What a note is for, which tells a sequence diagram from a graph.
    /// </summary>
    private enum NoteForm
    {
        /// <summary>A note at a participant or an element: <c>note left of A</c>, <c>note left A</c>, <c>note over A</c>.</summary>
        Participant,

        /// <summary>A note at the statement before it: <c>note left</c>.</summary>
        Previous,

        /// <summary>
        ///     A note that only graphs have: with a name (<c>note "text" as N</c>), on a link, in braces, above or below
        ///     an element, at an element in brackets (<c>[A]</c>, <c>(A)</c>), with a tag (<c>$x</c>), or at the statement
        ///     before it with a color of several parts.
        /// </summary>
        Graph,
    }

    /// <summary>
    ///     Gets the form of a note statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The form, or null when the statement is not a note.</returns>
    private static NoteForm? FormOfNote(string text)
    {
        var i = 0;
        if (!SvekSyntax.TryKeyword(text, ref i, "note"))
        {
            return null;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        Stereotype.ReadNames(text, ref i);
        if (SvekSyntax.TryKeyword(text, ref i, "over"))
        {
            return NoteForm.Participant;
        }

        if ((i < text.Length && SvekSyntax.IsQuote(text[i])) || SvekSyntax.TryKeyword(text, ref i, "as") || OpensNoteInBraces(text))
        {
            return NoteForm.Graph;
        }

        var side = FirstWord(text[i..]).ToLowerInvariant();
        if (side is "left" or "right" or "top" or "bottom")
        {
            i += side.Length;
            SvekSyntax.SkipSpaces(text, ref i);
        }

        var form = NoteForm.Previous;
        if (SvekSyntax.TryKeyword(text, ref i, "of"))
        {
            SvekSyntax.SkipSpaces(text, ref i);
            if (side is not ("left" or "right") || (i < text.Length && text[i] is '[' or '('))
            {
                return NoteForm.Graph;
            }

            form = NoteForm.Participant;
            SvekSyntax.TryReadName(text, ref i, out _);
        }

        Stereotype.ReadNames(text, ref i);
        SvekSyntax.SkipSpaces(text, ref i);
        return (i < text.Length && text[i] == '$')
            || (form == NoteForm.Previous && (SvekSyntax.TryKeyword(text, ref i, "on")
                || (i < text.Length && text[i] == '#' && text.AsSpan(i..EndOfColor(text, i)).ContainsAny(':', ';'))))
            ? NoteForm.Graph
            : form == NoteForm.Participant || (side is "left" or "right" && i < text.Length && (SvekSyntax.IsQuote(text[i]) || SequenceMessageSyntax.IsNameChar(text[i]))) ? NoteForm.Participant : NoteForm.Previous;
    }

    /// <summary>
    ///     Decides whether a statement opens a note in braces: <c>note left|right|top|bottom [of Name] [#color] {</c>.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    private static bool OpensNoteInBraces(string text)
    {
        var i = 0;
        if (!text.EndsWith('{') || !SvekSyntax.TryKeyword(text, ref i, "note") || HasTextAfterColon(text))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        var side = FirstWord(text[i..]).ToLowerInvariant();
        i += side.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        return side is "left" or "right" or "top" or "bottom" && !SvekSyntax.TryKeyword(text, ref i, "on");
    }

    /// <summary>
    ///     Decides whether a declaration of the class family takes an opening brace that stands alone on the next line:
    ///     a class or one of its kin, or a package (not an object, a map, or a namespace, as in PlantUML).
    /// </summary>
    /// <param name="text">The text of the declaration.</param>
    /// <returns>True when it does.</returns>
    internal static bool TakesBraceOfNextLine(string text) =>
        !text.EndsWith('{') && !text.EndsWith('}') && BraceOnNextLineKeywords.Contains(ClassWord(text));

    /// <summary>
    ///     Leaves out the visibility character before the keyword of a class (<c>-class A</c>, <c># enum E</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The text from the keyword on.</returns>
    internal static string WithoutVisibility(string text) =>
        text.Length > 1 && text[0] is '+' or '-' or '#' or '~' ? text[1..].TrimStart() : text;

    /// <summary>
    ///     Gets the statements of a class diagram outside the bodies of its classes, objects, maps, and json blocks
    ///     (whose lines are members, not statements) and outside multi-line text blocks.
    /// </summary>
    /// <param name="statements">The statements outside multi-line text blocks.</param>
    /// <param name="tablesOnly">Whether only maps and json blocks have a body, as in the other graph diagrams.</param>
    /// <returns>
    ///     The outer statements, the openers and closers of the bodies included (a brace alone on the line after its
    ///     declaration is part of the declaration, so it is left out).
    /// </returns>
    private static List<SourceStatement> ClassOuterStatements(IEnumerable<SourceStatement> statements, bool tablesOnly = false)
    {
        var outer = new List<SourceStatement>();
        var inBody = false;
        var inJson = false;
        var inJsonText = false;
        var openBraces = 0;
        var previous = string.Empty;
        foreach (var statement in statements)
        {
            var text = statement.Text;
            if (inBody)
            {
                // The objects inside a json block have braces of their own
                openBraces += inJson ? OpenBraces(text, ref inJsonText) : 0;
                if (text == "}" && (!inJson || openBraces < 0))
                {
                    outer.Add(statement);
                    inBody = false;
                }

                continue;
            }

            inBody = tablesOnly ? text.EndsWith('{') && DeclaresTable(text) : OpensBody(text, previous);
            if (text == "{" && !tablesOnly && TakesBraceOfNextLine(previous))
            {
                previous = text;
                continue;
            }

            outer.Add(statement);
            inJson = inBody && FirstWord(text).Equals("json", StringComparison.OrdinalIgnoreCase);
            (inJsonText, openBraces) = (false, 0);
            previous = text;
        }

        return outer;
    }

    /// <summary>
    ///     Decides whether a statement opens the body of a class, an object, a map or a json block, whose lines are texts.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="previous">The statement before it: a brace alone on its line belongs to it.</param>
    /// <returns>True when it does.</returns>
    private static bool OpensBody(string text, string previous)
    {
        var declaration = text == "{" && TakesBraceOfNextLine(previous) ? previous : text;
        return text.EndsWith('{') && ClassFamilyKeywords.Contains(ClassWord(declaration))
            && FirstWord(declaration).ToLowerInvariant() is not ("package" or "namespace" or "together");
    }

    /// <summary>
    ///     Decides whether a statement declares a map or a table of json.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when a name follows the keyword.</returns>
    internal static bool DeclaresTable(string text)
    {
        var i = DeclarationWord(text).Length;
        if (i == text.Length || !char.IsWhiteSpace(text[i]) || FirstWord(text).ToLowerInvariant() is not ("map" or "json"))
        {
            return false;
        }

        // (map as M is an actor)
        SvekSyntax.SkipSpaces(text, ref i);
        return i < text.Length && (SvekSyntax.IsIdentifierChar(text[i]) || SvekSyntax.IsQuote(text[i])) && !SvekSyntax.TryKeyword(text, ref i, "as");
    }

    /// <summary>
    ///     Counts the braces that a line of a json block opens and does not close.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="inText">Whether the line starts inside a text in quotes, whose braces do not count; updated to its end.</param>
    /// <returns>The opening braces minus the closing ones.</returns>
    private static int OpenBraces(string line, ref bool inText)
    {
        var open = 0;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                inText = !inText;
            }
            else if (!inText)
            {
                open += line[i] switch { '{' => 1, '}' => -1, _ => 0 };
            }
            else if (line[i] == '\\')
            {
                i++;
            }
        }

        return open;
    }

    /// <summary>
    ///     Gets the word of a statement that may be a declaration keyword of a graph family: its first word, or an
    ///     empty word when the first word is the left end of an arrow (<c>Node -&gt; : x</c> names an element, it does
    ///     not declare a node).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The first word, or empty.</returns>
    private static string DeclarationWord(string text) =>
        StartsWithArrowFromFirstWord(text) ? string.Empty : FirstWord(text);

    /// <summary>
    ///     Gets the word of a statement that may be a declaration keyword of the class family: the one after a
    ///     visibility character, also when the name after it holds an arrow (<c>class x--y</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The word, or empty.</returns>
    private static string ClassWord(string text)
    {
        var declaration = WithoutVisibility(text);
        return SvekSyntax.IsDeclarationOfName(declaration) ? FirstWord(declaration) : DeclarationWord(declaration);
    }

    /// <summary>
    ///     Decides whether a statement starts with a keyword of the class family that is not the name of the first end of
    ///     a link (<c>Object "1" --&gt; B</c>).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it does.</returns>
    private static bool DeclaresClass(SourceStatement statement) =>
        ClassFamilyKeywords.Contains(DeclarationWord(statement.Text))
        && (SvekSyntax.IsDeclarationOfName(statement.Text) || !SvekSyntax.TryReadLink(statement, out _));

    /// <summary>
    ///     Decides whether a class diagram accepts a statement: a common statement, a declaration of the class family, a
    ///     circle <c>() x</c>, a diamond <c>&lt;&gt; x</c>, the opener of a frame, a closing brace, a direction, a member
    ///     (<c>Name : text</c>), stereotypes (<c>Name &lt;&lt;S&gt;&gt;</c>), a small circle at an element
    ///     (<c>A -() x</c>), a constraint between links, or a relationship between named elements.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it does.</returns>
    private static bool AcceptsClass(SourceStatement statement)
    {
        var text = statement.Text;
        var word = DeclarationWord(text);
        if (Classify(text) == StatementFamily.Common || text == "}" || ClassFamilyKeywords.Contains(ClassWord(text)) || SvekSyntax.TryReadDirection(text, out _)
            || SvekSyntax.TryReadStereotypesOfName(text, out _, out _) || SvekSyntax.IsDottedCircle(text) || text.Equals("layout_new_line", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (SvekSyntax.TryReadLollipop(statement, out _) || SvekSyntax.TryReadConstraint(text, out _, out _))
        {
            return true;
        }

        // (node x.y declares a node here, which PlantUML refuses; in a description diagram it is a link with a cross.
        // node x=y is a link here)
        if (SvekSyntax.TryReadLink(statement, out var link))
        {
            var first = FirstWord(text).ToLowerInvariant();
            return !link.Arrow.HasSeveralStyles
                && !((first is "state" || (first is not "archimate" && DescriptionKeywords.Contains(first))) && DeclaresElement(text, isParticipant: false, out _))
                && new[] { link.From, link.To }.All(n => IsClassName(n) || SvekSyntax.CoupleOf(n) is not null);
        }

        // (PlantUML's circle has white space after its parentheses here, not in a description diagram)
        if ((text.StartsWith("()", StringComparison.Ordinal) && text.Length > 2 && char.IsWhiteSpace(text[2]))
            || text.StartsWith("<>", StringComparison.Ordinal)
            || (text.EndsWith('{') && FrameKeywords.Contains(word)))
        {
            return true;
        }

        // A member: a name, white space, and a colon (file :Ann: is an actor of a description diagram)
        var i = 0;
        if (SvekSyntax.TryReadName(text, ref i, out var name) && IsClassName(name))
        {
            SvekSyntax.SkipSpaces(text, ref i);
            return i < text.Length && text[i] == ':' && (!DescriptionKeywords.Contains(word) || (i + 1 < text.Length && char.IsWhiteSpace(text[i + 1])));
        }

        return false;
    }

    /// <summary>
    ///     Decides whether a class diagram of PlantUML does not have the form of a statement that <see cref="AcceptsClass"/>
    ///     takes by its first word: a package without a brace, no name, <c>as</c> after stereotypes, and <c>as</c> without
    ///     quotes on exactly one side (but <c>package P as Q {</c> is one). It also does for a package whose name has marks
    ///     (<c>package [P] {</c>), which the class parser does not read.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="hasBraceBelow">Whether the next line is an opening brace.</param>
    /// <returns>True when it does not.</returns>
    private static bool IsOtherwiseInClass(string text, bool hasBraceBelow)
    {
        var word = ClassWord(text).ToLowerInvariant();
        if (!ClassFamilyKeywords.Contains(word) || word is "together" or "remove" or "restore" or "url")
        {
            return false;
        }

        text = WithoutVisibility(text);
        var i = word.Length;
        SvekSyntax.SkipSpaces(text, ref i);
        if (i + 1 < text.Length && text[i] == ':' && char.IsWhiteSpace(text[i + 1]))
        {
            // (package : x gives the class 'package' a member)
            return false;
        }

        var isPackage = word is "package" or "namespace";
        if ((isPackage && !hasBraceBelow && text[^1] is not ('{' or '}')) || !TryReadEnd(ref i, out var isQuoted))
        {
            return true;
        }

        var hasStereotypes = Stereotype.ReadNames(text, ref i).Count > 0;
        SvekSyntax.SkipSpaces(text, ref i);
        if (!SvekSyntax.TryKeyword(text, ref i, "as"))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return hasStereotypes || !TryReadEnd(ref i, out var isAliasQuoted) || (!isPackage && isQuoted == isAliasQuoted);

        bool TryReadEnd(ref int index, out bool isInQuotes)
        {
            isInQuotes = index < text.Length && SvekSyntax.IsQuote(text[index]);
            var start = index;
            var hasName = SvekSyntax.TryReadName(text, ref index, out var name);
            if (isPackage || isInQuotes)
            {
                return hasName && IsClassName(name);
            }

            // (a class can have the name [I], but not [I J])
            var end = SvekSyntax.DeclaredNameEnd(text, start);
            var isWhole = end > start && index <= end;
            index = end;
            return isWhole;
        }
    }

    /// <summary>
    ///     Decides whether a description diagram accepts a statement: a common statement, a declaration of an element or
    ///     a container, a map or a table of json, a closing brace, a direction, an address of an element, a use case <c>(x)</c>, a component <c>[x]</c>, an interface
    ///     <c>() x</c>, an actor <c>:x:</c> or <c>x</c> (each with what follows it: an alias, stereotypes, a color), or a
    ///     link between such elements.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it does.</returns>
    private static bool AcceptsDescription(SourceStatement statement)
    {
        var text = statement.Text;
        if (Classify(text) == StatementFamily.Common || text == "}" || DescriptionKeywords.Contains(DeclarationWord(text)) || SvekSyntax.TryReadDirection(text, out _)
            || SvekSyntax.IsUrl(text, out _) || DeclaresTable(text))
        {
            return true;
        }

        if (SvekSyntax.TryReadLink(statement, out var link, description: true))
        {
            return !IsLegacyLink(text) && !link.HasBar && link.From.Kind is not (SvekNameKind.Star or SvekNameKind.History or SvekNameKind.DeepHistory)
                && link.To.Kind is not (SvekNameKind.Star or SvekNameKind.History or SvekNameKind.DeepHistory);
        }

        // ((Buy) --> shop; is the end of an action)
        return !text.EndsWith(';') && (text.StartsWith("()", StringComparison.Ordinal) || (text.StartsWith('(') && text.IndexOf(')', 1) > 1)
            || (text.StartsWith('[') && text.Contains(']', StringComparison.Ordinal) && !IsGantt(text)) || IsActor(text));
    }

    /// <summary>
    ///     Decides whether a statement declares an actor without a keyword: <c>:x:</c>, or a name, alone or with an
    ///     alias, stereotypes, a tag, an address, or a color. As in PlantUML, a word alone is no statement.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it does.</returns>
    internal static bool IsActor(string text)
    {
        var i = 0;
        if (SvekSyntax.IsUrl(text, out _) || !SvekSyntax.TryReadName(text, ref i, out var name) || name.Kind is not (SvekNameKind.Colon or SvekNameKind.Plain or SvekNameKind.Quoted))
        {
            return false;
        }

        if (i == text.Length)
        {
            return name.Kind != SvekNameKind.Plain;
        }

        Stereotype.ReadNames(text, ref i);
        SvekSyntax.SkipSpaces(text, ref i);
        SvekSyntax.SkipAddress(text, ref i);
        return i == text.Length || text[i] == '$' || (text[i] == '#' && EndOfColor(text, i) == text.Length)
            || SvekSyntax.TryKeyword(text, ref i, "as");
    }

    /// <summary>
    ///     Decides whether a state diagram accepts a statement: a common statement, a state declaration, a frame, a map or
    ///     a table of json, a closing brace, a concurrent region separator, a direction, an address of a state, a
    ///     description (<c>Name : text</c>), a transition, or <c>remove</c> and <c>restore</c>.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="withQuotes">Whether a transition may have a name in quotes.</param>
    /// <returns>True when it does.</returns>
    private static bool AcceptsState(SourceStatement statement, bool withQuotes)
    {
        var text = statement.Text;
        if (Classify(text) == StatementFamily.Common || text == "}" || StateParser.IsConcurrentSeparator(text) || SvekSyntax.TryReadDirection(text, out _)
            || DeclarationWord(text).Equals("state", StringComparison.OrdinalIgnoreCase) || StateParser.OpensFrame(text)
            || FirstWord(text).Equals("set", StringComparison.OrdinalIgnoreCase) || SvekSyntax.IsUrl(text, out _) || DeclaresTable(text) || SvekVisibility.IsStatement(text))
        {
            return true;
        }

        if (!SvekSyntax.IsTextOfDottedName(text, spaces: false) && SvekSyntax.TryReadLink(statement, out var link))
        {
            return !link.Arrow.HasSeveralStyles
                && (withQuotes || (link.From.Kind != SvekNameKind.Quoted && link.To.Kind != SvekNameKind.Quoted))
                && link.From.Kind is not (SvekNameKind.Parenthesized or SvekNameKind.Bracketed or SvekNameKind.Colon or SvekNameKind.Interface)
                && link.To.Kind is not (SvekNameKind.Parenthesized or SvekNameKind.Bracketed or SvekNameKind.Colon or SvekNameKind.Interface);
        }

        var i = 0;
        if (SvekSyntax.TryReadName(text, ref i, out var name) && name.Kind is SvekNameKind.Plain or SvekNameKind.Quoted)
        {
            SvekSyntax.SkipSpaces(text, ref i);
            return i < text.Length && text[i] == ':';
        }

        return false;
    }

    /// <summary>
    ///     Joins type names as a list in prose: <c>a</c>, <c>a and b</c>, or <c>a, b, and c</c>.
    /// </summary>
    /// <param name="types">The type names.</param>
    /// <returns>The list.</returns>
    internal static string JoinTypes(IReadOnlyList<string> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return types.Count switch
        {
            0 => string.Empty,
            1 => types[0],
            2 => types[0] + " and " + types[1],
            _ => string.Join(", ", types.Take(types.Count - 1)) + ", and " + types[^1],
        };
    }

    /// <summary>
    ///     Decides whether a name can be an element of a class diagram (a plain or quoted name).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True when it can.</returns>
    private static bool IsClassName(SvekName name) => name.Kind is SvekNameKind.Plain or SvekNameKind.Quoted;

    /// <summary>
    ///     Decides whether a statement uses a construct of a use case diagram (<c>actor</c>, <c>usecase</c>,
    ///     <c>(name)</c>, <c>:name:</c>, or a name with an alias, which is an actor).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it does.</returns>
    private static bool IsUseCaseConstruct(SourceStatement statement)
    {
        var text = statement.Text;
        var word = FirstWord(text);

        // (node <<blade>> as Blade is a node, and hide $x is no actor)
        if (UseCaseKeywords.Contains(word) || (text.StartsWith('(') && !text.StartsWith("()", StringComparison.Ordinal)) || text.StartsWith(':')
            || (!DescriptionKeywords.Contains(word) && Classify(text) != StatementFamily.Common && IsActor(text)))
        {
            return true;
        }

        return SvekSyntax.TryReadLink(statement, out var link, description: true)
            && (link.From.Kind is SvekNameKind.Parenthesized or SvekNameKind.Colon || link.To.Kind is SvekNameKind.Parenthesized or SvekNameKind.Colon);
    }

    /// <summary>
    ///     Decides whether a statement uses a construct of a component diagram (<c>component</c>, <c>interface</c>,
    ///     <c>[name]</c>, <c>() name</c>, ports).
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when it does.</returns>
    private static bool IsComponentConstruct(SourceStatement statement)
    {
        var text = statement.Text;
        if (ComponentKeywords.Contains(FirstWord(text)) || text.StartsWith('[') || text.StartsWith("()", StringComparison.Ordinal))
        {
            return true;
        }

        return SvekSyntax.TryReadLink(statement, out var link, description: true)
            && (link.From.Kind is SvekNameKind.Bracketed or SvekNameKind.Interface || link.To.Kind is SvekNameKind.Bracketed or SvekNameKind.Interface);
    }
}

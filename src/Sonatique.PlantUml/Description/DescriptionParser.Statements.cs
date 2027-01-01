// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Description;

/// <summary>
///     The statements of <see cref="DescriptionParser"/>: declarations, containers, ports, links, notes, and the common
///     statements.
/// </summary>
internal sealed partial class DescriptionParser
{
    /// <summary>The keywords that declare an element, with their symbols (PlantUML's <c>ALL_TYPES</c>).</summary>
    private static readonly Dictionary<string, DescriptionSymbol> SymbolKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["component"] = DescriptionSymbol.Component,
        ["interface"] = DescriptionSymbol.Interface,
        ["actor"] = DescriptionSymbol.Actor,
        ["actor/"] = DescriptionSymbol.BusinessActor,
        ["usecase"] = DescriptionSymbol.UseCase,
        ["usecase/"] = DescriptionSymbol.BusinessUseCase,
        ["node"] = DescriptionSymbol.Node,
        ["rectangle"] = DescriptionSymbol.Rectangle,
        ["folder"] = DescriptionSymbol.Folder,
        ["package"] = DescriptionSymbol.Package,
        ["frame"] = DescriptionSymbol.Frame,
        ["cloud"] = DescriptionSymbol.Cloud,
        ["database"] = DescriptionSymbol.Database,
        ["card"] = DescriptionSymbol.Card,
        ["artifact"] = DescriptionSymbol.Artifact,
        ["storage"] = DescriptionSymbol.Storage,
        ["file"] = DescriptionSymbol.File,
        ["queue"] = DescriptionSymbol.Queue,
        ["stack"] = DescriptionSymbol.Stack,
        ["agent"] = DescriptionSymbol.Agent,
        ["hexagon"] = DescriptionSymbol.Hexagon,
        ["person"] = DescriptionSymbol.Person,
        ["boundary"] = DescriptionSymbol.Boundary,
        ["control"] = DescriptionSymbol.Control,
        ["entity"] = DescriptionSymbol.Entity,
        ["collections"] = DescriptionSymbol.Collections,
        ["label"] = DescriptionSymbol.Label,
        ["action"] = DescriptionSymbol.Action,
        ["process"] = DescriptionSymbol.Process,
        ["circle"] = DescriptionSymbol.Circle,
        ["port"] = DescriptionSymbol.Port,
        ["portin"] = DescriptionSymbol.Port,
        ["portout"] = DescriptionSymbol.PortOut,
    };

    /// <summary>The symbols that can be containers (PlantUML's <c>CommandPackageWithUSymbol</c>).</summary>
    private static readonly HashSet<DescriptionSymbol> ContainerSymbols =
    [
        DescriptionSymbol.Package, DescriptionSymbol.Rectangle, DescriptionSymbol.Hexagon, DescriptionSymbol.Node,
        DescriptionSymbol.Artifact, DescriptionSymbol.Folder, DescriptionSymbol.File, DescriptionSymbol.Frame,
        DescriptionSymbol.Cloud, DescriptionSymbol.Action, DescriptionSymbol.Process, DescriptionSymbol.Database,
        DescriptionSymbol.Storage, DescriptionSymbol.Component, DescriptionSymbol.Card, DescriptionSymbol.Queue,
        DescriptionSymbol.Stack,
    ];

    /// <summary>
    ///     Gets the symbol of a keyword that opens a container, for the frames of a class diagram.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    /// <returns>The symbol, or null for another word.</returns>
    internal static DescriptionSymbol? ContainerSymbol(string keyword) =>
        SymbolOf(keyword) is { } symbol && ContainerSymbols.Contains(symbol) ? symbol : null;

    /// <summary>
    ///     Gets the symbol of a keyword that declares an element.
    /// </summary>
    /// <param name="keyword">The keyword.</param>
    /// <returns>The symbol, or null for another word.</returns>
    internal static DescriptionSymbol? SymbolOf(string keyword) => SymbolKeywords.TryGetValue(keyword, out var symbol) ? symbol : null;

    /// <summary>The keywords of the statements of other diagram types, which a description diagram refuses.</summary>
    private static readonly HashSet<string> MixingKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "abstract", "enum", "annotation", "exception", "struct", "protocol", "metaclass", "stereotype", "record",
        "dataclass", "object", "namespace", "state", "participant",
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

        if (text == "}")
        {
            Close(statement);
            return index;
        }

        if (_common.TryRead(_statements, ref index))
        {
            return index;
        }

        if (SvekSyntax.TryReadDirection(text, out var direction))
        {
            _rankDir = direction;
            return index;
        }

        // A link first, as PlantUML tries its link command before its declarations and notes (a note alias may start
        // with a keyword: Note .. A)
        if (SvekSyntax.TryReadLink(statement, out var link, description: true) && !link.HasBar)
        {
            ReadLink(link);
            return index;
        }

        if (ReadVisibility(statement))
        {
            return index;
        }

        var word = SvekSyntax.FirstWord(text);

        if (ReadKeywordStatement(index, word) is { } last)
        {
            return last;
        }

        // A declaration without a keyword: [C], () I, (U), :A:, or a name with 'as'
        if (IsShorthand(text))
        {
            return ReadDeclaration(index, 0, null);
        }

        if (MixingKeywords.Contains(word))
        {
            throw Error(
                $"'{word}' is not an element of a {_type} diagram, which {_typeLine.NameFor(statement.Location)} makes this",
                statement.Location,
                MixingHint);
        }

        throw CommonStatements.Mistake(statement) ?? CommonStatements.ColorBeforeName(statement, 0) ?? Error(
            $"'{Shorten(text)}' is not a {_type} diagram statement",
            statement.Location,
            "declare an element with 'component Name' or '[Name]', and a link with 'A --> B : label'");
    }

    /// <summary>
    ///     Reads a statement that starts with a keyword of the description diagram.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="word">The first word, in lower case.</param>
    /// <returns>The index of the last statement read, or null when the statement does not start with such a keyword.</returns>
    private int? ReadKeywordStatement(int index, string word)
    {
        var statement = _statements[index];
        var text = statement.Text;
        if (SymbolKeywords.TryGetValue(word, out var symbol) && IsDeclaration(text, word.Length))
        {
            return ReadDeclaration(index, word.Length, symbol);
        }

        switch (word)
        {
            case "archimate" when IsDeclaration(text, word.Length):
                return ReadArchimate(index);
            case "note":
                return ReadNote(index);
            case "together" when SvekSyntax.OpensTogether(text):
                Open(new OpenBlock(CurrentContainer, CurrentPlace, new SvekTogether(CurrentTogether), statement.Location, "together group"));
                return index;
            case "json" or "map" when DiagramDetector.DeclaresTable(text):
                return MixedElements.ReadTable<DescriptionNode>(
                    _statements,
                    index,
                    _limits,
                    (name, reuse) => PlaceOf(name, reuse, statement.Location),
                    (place, table) => Create(place, DescriptionSymbol.Table, statement.Location).Table = table);
            case "hide" or "show" when !IsShorthand(text):
                throw SvekSyntax.VisibilityError(statement);
            case "set":
                _names.Separator = NameSeparator.Read(statement);
                return index;
            case "url" when SvekSyntax.TryReadUrl(statement, name => PlaceOf(name.Text, reuse: true, statement.Location).Data is not null):
                return index;
        }

        return null;
    }

    /// <summary>
    ///     Reads a statement that hides or shows portions of elements, or hides or removes elements. The only portion an
    ///     element of this diagram has is its stereotypes.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <returns>True when the statement is one.</returns>
    /// <exception cref="PlantUmlException">Thrown when it names no element, or its pattern is not supported.</exception>
    private bool ReadVisibility(SourceStatement statement)
    {
        if (SvekPortionStatement.Read(statement.Text) is not { } read)
        {
            return _visibility.TryRead(statement, _names.PrefixIn(CurrentPlace));
        }

        var isName = read.Gender is { } gender && !SvekPortionStatement.IsKind(gender) && !gender.StartsWith("<<", StringComparison.Ordinal);
        var element = isName ? PlaceOf(read.Gender!, reuse: true, statement.Location).Data : null;
        if (isName && element is null)
        {
            throw Error($"there is no element '{Shorten(read.Gender!)}'", statement.Location, "declare the element before the statement that names it");
        }

        if (read.Portion == SvekPortion.Stereotype)
        {
            _labels.Add((read.Show, read.Gender, element));
        }

        return true;
    }

    /// <summary>
    ///     Decides whether a statement that starts with a keyword is a declaration: the keyword is followed by white
    ///     space and the start of a name, or by a block opener (an anonymous container).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <param name="length">The length of the keyword.</param>
    /// <returns>True when it is.</returns>
    private static bool IsDeclaration(string text, int length)
    {
        var i = length;
        if (i >= text.Length || !char.IsWhiteSpace(text[i]))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        return i < text.Length && (SvekSyntax.IsIdentifierChar(text[i]) || SvekSyntax.IsQuote(text[i]) || text[i] is '[' or '(' or ':' or '{' or '#' or '<');
    }

    /// <summary>
    ///     Decides whether a statement is a declaration without a keyword: it starts with a component <c>[C]</c>, an
    ///     interface <c>() I</c>, a use case <c>(U)</c>, or an actor <c>:A:</c>, or it is a name with <c>as</c>, a
    ///     stereotype, or a color, which is an actor.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    private static bool IsShorthand(string text)
    {
        if (text[0] is '[' or '(' or ':')
        {
            return true;
        }

        var i = 0;
        if (!SvekSyntax.TryReadName(text, ref i, out _))
        {
            return false;
        }

        SvekSyntax.SkipSpaces(text, ref i);
        Stereotype.ReadNames(text, ref i);
        return SvekSyntax.TryKeyword(text, ref i, "as") || DiagramDetector.IsActor(text);
    }

    /// <summary>
    ///     Reads a declaration: <c>[keyword] name [&lt;&lt;S&gt;&gt;] [as name] [$tag] [&lt;&lt;S&gt;&gt;] [$tag] [[[url]]]
    ///     [#color]</c>, followed by nothing, a block opener <c>{</c> (a container), or the opener of a multi-line
    ///     description (<c>[</c>, or <c>as "</c>).
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="start">The index after the keyword, or 0 without one.</param>
    /// <param name="keyword">The symbol of the keyword, or null without one.</param>
    /// <returns>The index of the last statement read.</returns>
    /// <exception cref="PlantUmlException">Thrown when the declaration cannot be read.</exception>
    private int ReadDeclaration(int index, int start, DescriptionSymbol? keyword)
    {
        var statement = _statements[index];
        var text = statement.Text;
        var i = start;
        SvekSyntax.SkipSpaces(text, ref i);

        // A container without a name: the keyword, optional stereotypes and colors, and the opener
        if (keyword is { } anonymous && (text[i] == '{' || (text[i] is '#' or '<' && text.TrimEnd().EndsWith('{'))))
        {
            if (!ContainerSymbols.Contains(anonymous))
            {
                throw Error($"the {SymbolKeyword(anonymous)} symbol cannot hold elements", statement.Locate(i), "hold elements in a container symbol such as node, package, or rectangle");
            }

            // PlantUML reads a first stereotype without white space, quotes, and braces as the name, which is then the
            // title, also before 'as' and another name
            var end = i;
            while (!char.IsWhiteSpace(text[end]) && text[end] is not ('#' or '{' or '}') && !SvekSyntax.IsQuote(text[end]))
            {
                end++;
            }

            var name = text[i..end];
            var named = name.StartsWith("<<", StringComparison.Ordinal) && name.EndsWith(">>", StringComparison.Ordinal);
            var groupTitle = SvekSyntax.Guillemets(name);
            var at = end;
            SvekSyntax.SkipSpaces(text, ref at);
            if (named && SvekSyntax.TryKeyword(text, ref at, "as"))
            {
                SvekSyntax.SkipSpaces(text, ref at);
                if (SvekSyntax.TryReadName(text, ref at, out var second) && second.Kind is SvekNameKind.Plain or SvekNameKind.Quoted)
                {
                    (name, groupTitle) = second.Kind == SvekNameKind.Plain ? (second.Text, groupTitle) : (name, second.Text);
                    CheckLabel(second.Text, statement.Location);
                    end = at;
                }
            }

            var (group, groupPlace) = named
                ? Declare(name, anonymous, groupTitle, statement, container: true)
                : Declare(NextAnonymousName(), anonymous, string.Empty, statement, container: true);
            i = named ? end : i;
            SvekSyntax.SkipSpaces(text, ref i);
            if (!named)
            {
                group.KnownName = groupPlace.KnownName = _names.PrefixIn(groupPlace.Parent!) + "##";
            }

            ReadAttributes(statement, ref i, group, []);
            ReadOpener(statement, i, group, groupPlace, anonymous);
            return index;
        }

        // The names: a code, a display with 'as', and the symbol their shape gives
        var closer = DiagramDetector.ElementTextCloser(text);
        var container = text.EndsWith('{') && closer is null;
        var (code, display, symbol, multiline, early) = ReadNames(statement, ref i, keyword, container);
        if (symbol is DescriptionSymbol.Port or DescriptionSymbol.PortOut)
        {
            if (CurrentContainer is null)
            {
                throw Error("a port can only be declared inside an element", statement.Location, "declare the port inside a container, such as 'component C {' ... '}'");
            }

            if (multiline || closer is not null)
            {
                throw Error($"the port '{Shorten(code)}' cannot have a description of several lines", statement.Location, "write a name of several lines as \"one\\ntwo\"");
            }
        }

        if (multiline)
        {
            // component C as " ... " over several lines
            var (lines, last) = ReadMultiline(_statements, index, display ?? string.Empty, DiagramDetector.QuoteCloser, _limits);
            var (element, _) = Declare(code, symbol, lines, statement, container: false);
            SetStereotypes(element, early, statement);
            return last;
        }

        if (container && !ContainerSymbols.Contains(symbol))
        {
            throw Error($"the {SymbolKeyword(symbol)} '{Shorten(code)}' cannot hold elements", statement.Locate(i), "hold elements in a container symbol such as node, package, or rectangle");
        }

        var (declared, place) = Declare(code, symbol, display, statement, container);
        ReadAttributes(statement, ref i, declared, early);
        if (closer is not null)
        {
            // component C [ ... ] or component C #red as "..." over several lines: the description replaces the name
            var opener = closer == DiagramDetector.BracketCloser ? text.IndexOf('[', i) : text.LastIndexOfAny(['"', '\u201C', '\u201D']);
            var (lines, last) = ReadMultiline(_statements, index, text[(opener + 1)..], closer, _limits);
            declared.Display = lines;
            return last;
        }

        ReadOpener(statement, i, declared, place, symbol);
        return index;
    }

    /// <summary>
    ///     Reads the names of a declaration and the symbol their shape gives: a component <c>[x]</c>, an interface
    ///     <c>() x</c>, a use case <c>(x)</c>, or an actor <c>:x:</c> overrides the keyword, as in PlantUML. It does not
    ///     in a container, where the name comes after <c>as</c>, unless that one is quoted and the first is not.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index of the first name; advanced past the names and the white space after them.</param>
    /// <param name="keyword">The symbol of the keyword, or null without one.</param>
    /// <param name="container">Whether the declaration opens a container.</param>
    /// <returns>
    ///     The code, the display (or null for the code), the symbol, whether a quoted display continues on the next lines,
    ///     and the stereotypes written before <c>as</c>.
    /// </returns>
    /// <exception cref="PlantUmlException">Thrown when the names cannot be read.</exception>
    private (string Code, string? Display, DescriptionSymbol Symbol, bool Multiline, IReadOnlyList<string> Stereotypes) ReadNames(SourceStatement statement, ref int i, DescriptionSymbol? keyword, bool container)
    {
        var text = statement.Text;
        var start = i;
        SvekName first;
        if (SvekSyntax.TryReadShownNameBeforeAs(text, ref i, out var shown))
        {
            first = new SvekName(shown, SvekNameKind.Quoted);
        }
        else if (!TryReadElementName(text, ref i, out first))
        {
            throw CommonStatements.ColorBeforeName(statement, i) ?? Error("the element needs a name", statement.Locate(i), "write for example 'component Web', '[Web]', or 'node \"Long name\" as N'");
        }

        // (the sign of a tag belongs to the name of a container)
        var tagged = !text.EndsWith('{');
        var end = i;
        SvekSyntax.SkipSpaces(text, ref i);
        var at = i;
        var early = Stereotype.ReadNames(text, ref at, trim: false);
        var (code, display) = (first, (SvekName?)null);
        var multiline = false;
        if (!SvekSyntax.TryKeyword(text, ref at, "as"))
        {
            early = [];
            if (tagged)
            {
                SvekSyntax.EndAtTag(text, ref end, ref first);
                (code, i) = (first, end);
                SvekSyntax.SkipSpaces(text, ref i);
            }
        }
        else
        {
            SvekSyntax.SkipSpaces(text, ref at);
            if (SvekSyntax.TryReadShownNameAfterAs(text, ref at, out shown))
            {
                if (container && first.Kind == SvekNameKind.Quoted)
                {
                    (code, display) = (new SvekName(shown, SvekNameKind.Quoted), first);
                }
                else if (first.Kind == SvekNameKind.Quoted || (!container && SvekSyntax.IsQuote(text[end - 1])))
                {
                    // PlantUML reads "a" as "b" as one name, from the first quote to the last, also after ()
                    (code, early) = (first with { Text = text[(SvekSyntax.IndexOfQuote(text, start) + 1)..(at - 1)] }, []);
                }
                else
                {
                    display = new SvekName(shown, SvekNameKind.Quoted);
                }

                i = at;
            }
            else if (TryReadElementName(text, ref at, out var second) && second.Kind != SvekNameKind.Interface)
            {
                if (tagged)
                {
                    SvekSyntax.EndAtTag(text, ref at, ref second);
                }

                // "Display" as Code, Display as Code, and Code as "Display" (PlantUML's three forms)
                (code, display) = container || second.Kind == SvekNameKind.Plain || first.Kind != SvekNameKind.Plain ? (second, first) : (first, second);
                i = at;
            }
            else if (at < text.Length && SvekSyntax.IsQuote(text[at]) && keyword is not null && first.Kind == SvekNameKind.Plain)
            {
                // Code as "first line ... continued on the next lines
                display = new SvekName(text[(at + 1)..], SvekNameKind.Quoted);
                multiline = true;
                i = text.Length;
            }
            else
            {
                throw Error("'as' needs a name", statement.Locate(at), "write for example 'component \"Long name\" as L'");
            }

            SvekSyntax.SkipSpaces(text, ref i);
        }

        // (in a container PlantUML has an error at '() x', and shows '(x)/' and ':x:/' before 'as' with their marks: they
        // stay refused)
        var isContainerName = container && first.Kind != SvekNameKind.Interface && display is not { Business: true };
        var symbol = (isContainerName ? keyword : null) ?? ShapeSymbol(first) ?? ShapeSymbol(code) ?? (display is { } d ? ShapeSymbol(d) : null) ?? keyword ?? DescriptionSymbol.Actor;
        if (symbol is DescriptionSymbol.UseCase && keyword is DescriptionSymbol.BusinessUseCase)
        {
            symbol = DescriptionSymbol.BusinessUseCase;
        }
        else if (symbol is DescriptionSymbol.Actor && keyword is DescriptionSymbol.BusinessActor)
        {
            symbol = DescriptionSymbol.BusinessActor;
        }

        CheckLabel(code.Text, statement.Location);
        CheckLabel(display?.Text, statement.Location);
        return (code.Text, display?.Text, symbol, multiline, early);
    }

    /// <summary>
    ///     Reads the name of an element at an index: a name of the shared reader, with the history marks read as
    ///     components (<see cref="Normalize"/>).
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="i">The index; advanced past the name when one is read.</param>
    /// <param name="name">Receives the name.</param>
    /// <returns>True when a name of an element is read (not <c>[*]</c> or <c>X[H]</c>).</returns>
    internal static bool TryReadElementName(string text, ref int i, out SvekName name)
    {
        var at = i;
        if (!SvekSyntax.TryReadName(text, ref at, out var read))
        {
            name = default;
            return false;
        }

        name = Normalize(read);
        if (name.Kind is SvekNameKind.Star or SvekNameKind.History or SvekNameKind.DeepHistory)
        {
            return false;
        }

        i = at;
        return true;
    }

    /// <summary>
    ///     Reads the history marks of a state diagram as the components they are in a description diagram:
    ///     <c>[H]</c> and <c>[H*]</c> are components named <c>H</c> and <c>H*</c> (PlantUML's description names exclude
    ///     only <c>[*]</c>).
    /// </summary>
    /// <param name="name">The name as the shared reader read it.</param>
    /// <returns>The name of a description diagram.</returns>
    private static SvekName Normalize(SvekName name) => name switch
    {
        { Kind: SvekNameKind.History, Text.Length: 0 } => new SvekName("H", SvekNameKind.Bracketed),
        { Kind: SvekNameKind.DeepHistory, Text.Length: 0 } => new SvekName("H*", SvekNameKind.Bracketed),
        _ => name,
    };

    /// <summary>
    ///     Gets the symbol the shape of a name gives (PlantUML's <c>getCharEncoding</c>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The symbol, or null for a plain or quoted name.</returns>
    private static DescriptionSymbol? ShapeSymbol(SvekName name) => name.Kind switch
    {
        SvekNameKind.Bracketed => DescriptionSymbol.Component,
        SvekNameKind.Interface => DescriptionSymbol.Interface,
        SvekNameKind.Parenthesized => name.Business ? DescriptionSymbol.BusinessUseCase : DescriptionSymbol.UseCase,
        SvekNameKind.Colon => name.Business ? DescriptionSymbol.BusinessActor : DescriptionSymbol.Actor,
        _ => null,
    };

    /// <summary>
    ///     Declares an element, or finds the one the name already declares (PlantUML refuses a declaration that changes
    ///     its symbol: "This element is already defined"). The opener of a container makes the element that has the name
    ///     already a container of its symbol, which keeps its text.
    /// </summary>
    /// <param name="code">The name.</param>
    /// <param name="symbol">The symbol.</param>
    /// <param name="display">The display, or null for the name (empty for an anonymous container).</param>
    /// <param name="statement">The statement.</param>
    /// <param name="container">Whether the declaration opens a container.</param>
    /// <returns>The element, and the place of its name.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is already used otherwise, or a limit is exceeded.</exception>
    private (DescriptionElement Element, NamePlace<DescriptionNode> Place) Declare(string code, DescriptionSymbol symbol, string? display, SourceStatement statement, bool container)
    {
        var place = PlaceOf(code, reuse: false, statement.Location);
        if (place.Data is DescriptionNote)
        {
            throw Error($"the name '{Shorten(code)}' is already used by a note", statement.Location, "give the element another name");
        }

        if (place.Data is not DescriptionElement element)
        {
            // (a container may open again elsewhere, so the open ones do not count the ones around this one)
            if (container && place.Depth > _limits.MaxNestingDepth)
            {
                throw NestingError(statement.Location);
            }

            element = Create(place, symbol, statement.Location, isContainer: container);
        }
        else if (container)
        {
            if (element.Table is not null)
            {
                throw Unsupported($"'{Shorten(code)}' becomes a container here, and the table it has is not drawn", statement.Location);
            }

            (element.IsContainer, element.Symbol) = (true, symbol);
            display = _implied.Remove(element) ? display : element.Display;
        }
        else if (element.Symbol != symbol || element.IsContainer)
        {
            throw Error(
                $"the element '{Shorten(code)}' is already defined as {Article(element)}",
                statement.Location,
                "declare each element once, before the links that use it, or give this one another name");
        }

        // As in PlantUML, a container keeps its first title, and another element takes the name of its last declaration
        element.Display = (container ? element.Display : null) ?? display ?? SvekSyntax.CleanName(element.Name);
        return (element, place);
    }

    /// <summary>
    ///     Describes an element for a message: its symbol with an article, and whether it is a container.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>For example <c>a component container</c>, or <c>a name only written in links</c>.</returns>
    private static string Article(DescriptionElement element)
    {
        if (element.Symbol == DescriptionSymbol.Unknown)
        {
            return "a name of a link";
        }

        var keyword = SymbolKeyword(element.Symbol);
        var article = keyword[0] is 'a' or 'e' or 'i' or 'o' ? "an " : "a ";
        return article + keyword + (element.IsContainer ? " container" : string.Empty);
    }

    /// <summary>
    ///     Gives an element the stereotypes of a declaration, which replace those of an earlier one, as in PlantUML. An
    ///     element that holds none shows no spot (<c>&lt;&lt;(C,red) x&gt;&gt;</c> is «x»); a container shows the text as
    ///     written.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <param name="names">The stereotypes.</param>
    /// <param name="statement">The statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the element is a port, where PlantUML leaves the stereotypes out.</exception>
    private void SetStereotypes(DescriptionElement element, IReadOnlyList<string> names, SourceStatement statement)
    {
        if (names.Count > 0 && element.Symbol is DescriptionSymbol.Port or DescriptionSymbol.PortOut)
        {
            throw StereotypeOfPort(element.Name, statement.Location);
        }

        foreach (var name in names)
        {
            CheckLabel(name, statement.Location);
        }

        if (names.Count > 0)
        {
            element.Stereotypes = element.IsContainer ? names : Stereotype.From(names, statement.Location).Labels;
        }
    }

    /// <summary>
    ///     Creates the refusal of the stereotype of a port, which PlantUML leaves out.
    /// </summary>
    /// <param name="name">The name of the port.</param>
    /// <param name="location">The location of the declaration.</param>
    /// <returns>The exception.</returns>
    internal static PlantUmlException StereotypeOfPort(string name, PlantUmlLocation location) =>
        Unsupported($"the stereotype of the port '{Shorten(name)}' is not drawn; a port shows only its name", location);

    /// <summary>
    ///     Reads what may follow the names of a declaration: tags, stereotypes, an address (neither tags nor the address
    ///     are drawn), and colors.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index; advanced past what was read.</param>
    /// <param name="element">The element that receives it.</param>
    /// <param name="early">The stereotypes written before <c>as</c>.</param>
    private void ReadAttributes(SourceStatement statement, ref int i, DescriptionElement element, IReadOnlyList<string> early)
    {
        var text = statement.Text;
        var tagged = SvekSyntax.ReadTags(text, ref i, element.Tags);
        var names = early.Concat(Stereotype.ReadNames(text, ref i, trim: false)).ToList();
        SvekSyntax.ReadTags(text, ref i, tagged ? [] : element.Tags);
        SvekSyntax.SkipAddress(text, ref i);
        ReadColors(statement, ref i, element);
        names.AddRange(Stereotype.ReadNames(text, ref i, trim: false));
        SetStereotypes(element, names, statement);
    }

    /// <summary>
    ///     Reads the end of a declaration: nothing, or the block opener of a container.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index of the rest.</param>
    /// <param name="element">The element.</param>
    /// <param name="place">The place of its name.</param>
    /// <param name="symbol">The symbol of the declaration.</param>
    /// <exception cref="PlantUmlException">Thrown when something else follows.</exception>
    private void ReadOpener(SourceStatement statement, int i, DescriptionElement element, NamePlace<DescriptionNode> place, DescriptionSymbol symbol)
    {
        var rest = statement.Text[i..].Trim();
        if (rest.Length == 0)
        {
            return;
        }

        if (rest == "{" && element.IsContainer)
        {
            Open(new OpenBlock(element, place, null, statement.Location, SymbolKeyword(symbol)));
            return;
        }

        if (rest.StartsWith(':'))
        {
            throw Error("a description after a colon is not a description diagram statement", statement.Locate(i), "write a multi-line description in brackets: 'component C [' ... ']'");
        }

        throw Error($"'{Shorten(rest)}' cannot follow {Called(SymbolKeyword(symbol), element)}", statement.Locate(i), "open a container with '{', or write the declaration alone");
    }

    /// <summary>
    ///     Reads the lines of a multi-line description up to the line that ends with its closer (PlantUML's
    ///     <c>CommandCreateElementMultilines</c>).
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="index">The index of the opening statement.</param>
    /// <param name="first">The text after the opener on the first line.</param>
    /// <param name="closer">The closer: <see cref="DiagramDetector.BracketCloser"/> or <see cref="DiagramDetector.QuoteCloser"/>.</param>
    /// <param name="limits">The limits.</param>
    /// <returns>The lines joined with line feeds, and the index of the closing statement.</returns>
    /// <exception cref="PlantUmlException">Thrown when the description is not closed.</exception>
    internal static (string Text, int Index) ReadMultiline(IReadOnlyList<SourceStatement> statements, int index, string first, string closer, PlantUmlLimits limits)
    {
        var i = index + 1;
        while (i < statements.Count)
        {
            var line = statements[i].Text.Trim();
            if (DiagramDetector.IsCloser(line, closer))
            {
                var lines = SourceStatement.BlockLines(statements, index + 1, i, "]");
                if (first.Length > 0)
                {
                    lines.Insert(0, first);
                }

                var last = line[..^1];
                if (last.Length > 0)
                {
                    lines.Add(last);
                }

                var text = SourceStatement.JoinLines(lines);
                SvekSyntax.CheckLabel(text, statements[index].Location, limits);
                return (text, i);
            }

            i++;
        }

        throw Error("the multi-line description is not closed", statements[index].Location, $"close it with a line that ends with '{closer}'");
    }

    /// <summary>
    ///     Reads the colors of a declaration (see <see cref="ElementColors.Read"/>); a declaration without colors takes
    ///     those of an earlier one away, as in PlantUML. The older form <c>##line</c> is refused, as PlantUML refuses it
    ///     in a description diagram.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="i">The index; advanced past the colors and the white space after them.</param>
    /// <param name="element">The element that receives them.</param>
    /// <exception cref="PlantUmlException">Thrown when a color or a line style cannot be read.</exception>
    private static void ReadColors(SourceStatement statement, ref int i, DescriptionElement element)
    {
        var text = statement.Text;
        var start = i;
        element.Colors = ElementColors.Read(text, ref i, statement.Locate(i));
        var older = text.IndexOf("##", start, i - start, StringComparison.Ordinal);
        if (older >= 0)
        {
            var word = DiagramDetector.Shorten(text[older..i].TrimEnd());
            throw Error($"'{word}' is not a color of a description diagram element", statement.Locate(older), "write a line color as '#line:color' or '#back;line:color'");
        }
    }

    /// <summary>
    ///     Resolves an end of a link or the target of a note: a floating note, or an element (found, or created with
    ///     the symbol its shape gives; only a note creates none).
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="ofNote">Whether the name is the target of a note.</param>
    /// <returns>The node.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the name is a pseudo-state of a state diagram, a note names no element, or a limit is exceeded.
    /// </exception>
    private DescriptionNode ResolveEnd(SvekName name, PlantUmlLocation location, bool ofNote = false)
    {
        name = Normalize(name);
        if (name.Kind is SvekNameKind.Star or SvekNameKind.History or SvekNameKind.DeepHistory)
        {
            var mark = name.Kind switch
            {
                SvekNameKind.Star => "[*]",
                SvekNameKind.History => name.Text + "[H]",
                _ => name.Text + "[H*]",
            };
            throw Error($"'{Shorten(mark)}' is a pseudo-state of a state diagram", location, MixingHint);
        }

        var place = PlaceOf(name.Text, reuse: true, location);
        if (ofNote && place.Data is null)
        {
            throw SvekSyntax.NothingToNote(name, location);
        }

        return place.Data ?? Create(place, ShapeSymbol(name) ?? DescriptionSymbol.Unknown, location);
    }

    /// <summary>
    ///     Reads a link and adds it, refusing the parts that are not drawn.
    /// </summary>
    /// <param name="read">The link statement.</param>
    /// <exception cref="PlantUmlException">Thrown when an end cannot be resolved or a limit is exceeded.</exception>
    private void ReadLink(SvekLinkStatement read)
    {
        var location = read.Location;
        var from = ResolveEnd(read.From, location);
        var to = ResolveEnd(read.To, location);
        var arrow = read.Arrow;
        if (read.TailRole is not null || read.HeadRole is not null)
        {
            throw Unsupported("roles of a link ('/role') are not drawn", location);
        }

        if (read.TailQualifier is not null || read.HeadQualifier is not null)
        {
            throw Unsupported("qualifiers of a link ('[key]') are not drawn", location);
        }

        // (the stereotypes of a link only pick a style, and 'remove' finds the link by them)
        foreach (var label in new[] { read.Label, read.TailLabel, read.HeadLabel })
        {
            CheckLabel(label, location);
        }

        if (_links.Count >= _limits.MaxEdges)
        {
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.LimitExceeded,
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxEdges} links"),
                location,
                "split the diagram, or raise PlantUmlLimits.MaxEdges when the source is trusted");
        }

        var link = new DescriptionLink(NextLinkId(), from, to, location)
        {
            TailDecor = arrow.TailDecor,
            HeadDecor = arrow.HeadDecor,
            Middle = arrow.Middle,
            Style = arrow.ResolveStyle(doubledIsBold: true),
            Thickness = arrow.Thickness,
            Color = arrow.Color ?? read.Color,
            Colors = arrow.Colors,
            TextColor = read.TextColor,
            Length = arrow.Length,
            Direction = arrow.Direction,
            NoRank = arrow.NoRank,
            Label = read.Label,
            LabelArrow = read.LabelArrow,
            TailLabel = read.TailLabel,
            HeadLabel = read.HeadLabel,
            Weight = read.Weight ?? 1,
            Stereotypes = read.Stereotypes,
        };
        _links.Add(link);
        _lastLink = link.TouchesNote ? _lastLink : link;
    }

    /// <summary>
    ///     Reads a note statement and attaches the note to its element, to the last link, or keeps it floating.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <returns>The index of the last statement read.</returns>
    /// <exception cref="PlantUmlException">Thrown when the note cannot be read or attached, or a limit is exceeded.</exception>
    private int ReadNote(int index)
    {
        var statement = _statements[index];
        if (!SvekSyntax.TryReadNote(_statements, ref index, out var read, tagEndsName: true))
        {
            throw Error($"'{Shorten(statement.Text)}' is not a note", statement.Location, "write 'note left of A : text', 'note on link : text', or 'note \"text\" as N'");
        }

        CheckLabel(read.Text, statement.Location);
        CountNode(statement.Location);
        if (read.IsFloating)
        {
            var place = read.Alias is { } alias ? PlaceOf(alias, reuse: false, statement.Location) : null;
            if (place is { Data: not null })
            {
                throw Error($"the name '{Shorten(read.Alias!)}' is already used", statement.Location, "give the note another name");
            }

            var container = place is null ? CurrentContainer : EnsureContainer(place.Parent!, statement.Location);
            var floating = new DescriptionNote(place?.Id ?? NextNoteId(), read.Text, read.Location) { Colors = read.Colors, Container = container, Together = CurrentTogether, KnownName = place?.KnownName ?? UnnamedNote(), Stereotypes = read.Stereotypes };
            floating.Tags.AddRange(read.Tags);
            _notes.Add(floating);
            _lastNode = floating;
            if (place is not null)
            {
                place.Data = floating;
            }

            return index;
        }

        // (a note on a link lies beside the link, not in the block)
        var note = new DescriptionNote(NextNoteId(), read.Text, read.Location)
        {
            Colors = read.Colors,
            Position = read.Position ?? NotePosition.Right,
            Container = read.OnLink ? null : CurrentContainer,
            KnownName = UnnamedNote(),
        };
        note.Tags.AddRange(read.Tags);
        _notes.Add(note);
        if (read.OnLink)
        {
            note.OnLink = _lastLink ?? throw Error("'note on link' needs a link before it", statement.Location, "write the note after the link it describes");
            return index;
        }

        var whole = _names.Get(CurrentPlace, read.WholeName);
        SvekSyntax.RefuseMember(read, whole);
        note.Target = whole ?? (read.Target is { } target ? ResolveEnd(target, statement.Location, ofNote: true) : _lastNode)
            ?? throw Error("the note needs an element before it", statement.Location, "write 'note left of A : text'");
        _lastNode = note;
        return index;
    }
}

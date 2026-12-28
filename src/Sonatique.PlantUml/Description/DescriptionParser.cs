// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Description;

/// <summary>
///     Reads the statements of a description diagram (a use case, component, or deployment diagram) into a
///     <see cref="DescriptionModel"/>.
/// </summary>
/// <remarks>
///     <para>
///         The parser reads PlantUML's description diagram statements one by one, by their leading keywords and with the
///         shared Svek readers, without regular expressions, as PlantUML's <c>DescriptionDiagramFactory</c> does:
///         elements of every symbol (<c>component</c>, <c>interface</c>, <c>actor</c>, <c>usecase</c>, <c>node</c>,
///         <c>database</c>, ...) with display names (<c>"Long" as L</c>, <c>L as "Long"</c>), stereotypes, colors, and
///         multi-line descriptions (<c>component C [</c> ... <c>]</c>); the shorthands <c>[C]</c>, <c>() I</c>,
///         <c>(U)</c>, <c>(U)/</c>, <c>:A:</c>, and <c>:A:/</c>; containers (an element of a container symbol declared with
///         <c>{</c> ... <c>}</c>, nested) and <c>together</c>; links (<c>A --&gt; B : label</c>, with every decoration,
///         lengths, direction hints, styles in brackets, and end labels); notes; page texts; the direction;
///         <c>scale</c>; and <c>skinparam</c>.
///     </para>
///     <para>
///         Names are resolved as PlantUML resolves them (see <see cref="NameTree{T}.Find"/>): a name is one element in
///         the whole diagram, wherever it is declared; after <c>set separator</c> a name has parts, a declaration names
///         an element of the current container (whose id is the container's id and the name joined with a dot,
///         <c>Server.DB</c>), and the parts before the last one are packages. A link to a new name creates an element in
///         the current container, whose symbol the way it is written gives (<c>[x]</c> a component, <c>() x</c> an
///         interface, <c>(x)</c> a use case, <c>:x:</c> an actor). A name only written in links becomes an actor when the
///         diagram has a use case or an actor, and an interface otherwise. A block with the name of an element, wherever
///         it is, makes this element the container. Declaring an element again with another symbol, a port outside a
///         container, and a statement of another diagram type are located
///         <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>s. A statement PlantUML accepts but this version does not
///         draw (roles, a <c>hide</c> with a regular expression, an <c>archimate</c> element with an icon, ...) is
///         refused as <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>.
///         The elements and notes, the links, the label lengths, and the container nesting are bounded
///         by <see cref="PlantUmlLimits"/> (<see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>).
///     </para>
///     <para>
///         An instance reads one diagram on one thread; <see cref="Parse"/> is thread-safe.
///     </para>
/// </remarks>
internal sealed partial class DescriptionParser
{
    /// <summary>The hint of a statement of another diagram type.</summary>
    private const string MixingHint = "write 'allowmixing' first and declare each element with its keyword, which makes it a class diagram, or draw it in a separate diagram";

    /// <summary>The statements of the diagram.</summary>
    private readonly IReadOnlyList<SourceStatement> _statements;

    /// <summary>The limits of the call.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>The detected type (<c>usecase</c>, <c>component</c>, or <c>deployment</c>), for the messages.</summary>
    private readonly string _type;

    /// <summary>The place of the line that decided the type.</summary>
    private readonly PlantUmlLocation _typeLine;

    /// <summary>The skin parameters in order.</summary>
    private readonly List<SkinParamEntry> _skin = [];

    /// <summary>The elements in order of creation.</summary>
    private readonly List<DescriptionElement> _elements = [];

    /// <summary>The names of the elements and the floating notes.</summary>
    private readonly NameTree<DescriptionNode> _names;

    /// <summary>The packages that no statement declares, only the names of the elements in them.</summary>
    private readonly HashSet<DescriptionElement> _implied = [];

    /// <summary>The notes in order.</summary>
    private readonly List<DescriptionNote> _notes = [];

    /// <summary>The links in order.</summary>
    private readonly List<DescriptionLink> _links = [];

    /// <summary>The open containers and <c>together</c> blocks, innermost last.</summary>
    private readonly List<OpenBlock> _open = [];

    /// <summary>How many blocks of the pages before this one may still be closed.</summary>
    private int _closers;

    /// <summary>The statements about stereotypes, each with the stereotype it names, or null for all, and the element it names.</summary>
    private readonly List<(bool Show, string? Gender, DescriptionNode? Element)> _labels = [];

    /// <summary>The statements that hide and remove elements.</summary>
    private readonly SvekVisibility _visibility = new();

    /// <summary>The page texts and the size read so far.</summary>
    private readonly CommonStatements _common;

    /// <summary>The rank direction.</summary>
    private SvekRankDir _rankDir;

    /// <summary>The element that is no container, or the note, created last (the target of a note without <c>of</c>), or null.</summary>
    private DescriptionNode? _lastNode;

    /// <summary>The link between two elements read last (the target of <c>note on link</c>), or null.</summary>
    private DescriptionLink? _lastLink;

    /// <summary>The number of notes without an alias created.</summary>
    private int _noteCount;

    /// <summary>The number of containers without a name created.</summary>
    private int _anonymousCount;

    /// <summary>
    ///     Initializes a parser.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="detected">The detected type.</param>
    private DescriptionParser(IReadOnlyList<SourceStatement> statements, PlantUmlLimits limits, DetectedDiagram detected)
    {
        _statements = statements;
        _limits = limits;
        _type = detected.DiagramType;
        _typeLine = detected.Location;
        _names = new NameTree<DescriptionNode>(NameSeparator.None, limits);
        _common = new CommonStatements(limits);
    }

    /// <summary>
    ///     Gets the container that receives the elements being read (the innermost open container), or null at the top.
    /// </summary>
    private DescriptionElement? CurrentContainer => _open.LastOrDefault()?.Container;

    /// <summary>
    ///     Gets the place of the innermost open container, or the top of the diagram.
    /// </summary>
    private NamePlace<DescriptionNode> CurrentPlace => _open.LastOrDefault()?.Place ?? _names.Root;

    /// <summary>
    ///     Gets the <c>together</c> block that receives the elements being read, or null when the innermost block is
    ///     another one.
    /// </summary>
    private SvekTogether? CurrentTogether => _open.LastOrDefault()?.Together;

    /// <summary>
    ///     Reads a description diagram.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="detected">The detected type (use case, component, or deployment).</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The <see cref="DescriptionModel"/>, or one for each page.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a statement is not valid or not drawn, or a limit is exceeded.</exception>
    public static IPlantUmlDiagram Parse(PreprocessedSource source, DetectedDiagram detected, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(limits);
        return PagedDiagram.Read(detected.Location, source.Settings, limits, start =>
        {
            var parser = new DescriptionParser(source.Block.Statements, limits, detected);
            parser._skin.AddRange(start.Settings);
            var next = parser.ReadPage(start, cancellationToken);
            return (parser.Build(start.Location), next);
        });
    }

    /// <summary>
    ///     Reads the statements up to the next <c>newpage</c> or the end, where every block must be closed.
    /// </summary>
    /// <param name="page">Where the page starts.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>Where the next page starts, or null.</returns>
    private PageStart? ReadPage(PageStart page, CancellationToken cancellationToken)
    {
        _closers = page.Closers;
        var i = page.Index;
        while (i < _statements.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DiagramDetector.IsPageBreak(_statements[i].Text))
            {
                return new PageStart(i + 1, _closers + _open.Count, _statements[i].Location);
            }

            if (_statements[i].Text.Length > 0)
            {
                i = ReadStatement(i);
            }

            i++;
        }

        if (_open.Count > 0)
        {
            var block = _open[^1];
            throw Error($"the {block.Keyword} is not closed", block.Location, "close it with '}'");
        }

        return null;
    }

    /// <summary>
    ///     Builds the model: gives the names only written in links their symbol (PlantUML's <c>makeDiagramReady</c>)
    ///     and applies the skin parameters.
    /// </summary>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    /// <returns>The model.</returns>
    private DescriptionModel Build(PlantUmlLocation keywordLocation)
    {
        // A name only written in links is an actor in a diagram with a use case or an actor, else an interface
        var usecase = _elements.Any(e => e.Symbol is DescriptionSymbol.UseCase or DescriptionSymbol.Actor);
        foreach (var element in _elements.Where(e => e.Symbol == DescriptionSymbol.Unknown))
        {
            element.Symbol = usecase ? DescriptionSymbol.Actor : DescriptionSymbol.Interface;
        }

        var shows = SvekPortionStatement.ShownLabels(_labels.Select(l => (l.Show, l.Gender)));
        foreach (var element in _elements)
        {
            // (a map and a table of json show all their stereotypes or none, as an object does)
            bool Names((bool Show, string? Gender, DescriptionNode? Element) l) =>
                l.Gender is null || l.Element == element || element.Stereotypes.Any(s => SvekPortionStatement.Bracketed(s) == l.Gender);
            element.ShownStereotypes = element.Table is null
                ? element.Stereotypes.Where(shows).Select(Stereotype.Shown).ToList()
                : _labels.Where(Names).Select(l => l.Show).LastOrDefault(true) ? element.Stereotypes : [];
        }

        var (nodeSep, rankSep) = SvekSyntax.ReadLayoutSettings(_skin);
        var theme = SkinParams.Apply(SkinTheme.Description, _skin, graph: true, description: true);
        return new DescriptionModel(_elements, _notes, _links, _common.Page, theme, keywordLocation)
        {
            RankDir = _rankDir,
            NodeSep = nodeSep,
            RankSep = rankSep,
            LineType = SvekSyntax.ReadLineType(_skin),
            Scale = _common.Scale,
            Visibility = _visibility,
        };
    }

    /// <summary>
    ///     Gets the keyword of a symbol, for the messages.
    /// </summary>
    /// <param name="symbol">The symbol.</param>
    /// <returns>The keyword (<c>actor/</c> for a business actor, <c>usecase/</c> for a business use case).</returns>
    internal static string SymbolKeyword(DescriptionSymbol symbol) => symbol switch
    {
        DescriptionSymbol.BusinessActor => "actor/",
        DescriptionSymbol.UseCase => "usecase",
        DescriptionSymbol.BusinessUseCase => "usecase/",
        _ => symbol.ToString().ToLowerInvariant(),
    };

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
                string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} elements and notes"),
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
    ///     Finds the place of a name (see <see cref="NameTree{T}.Find"/>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="reuse">Whether the statement uses the name; false when it declares it.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The place.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is too long or cannot be split.</exception>
    private NamePlace<DescriptionNode> PlaceOf(string name, bool reuse, PlantUmlLocation location)
    {
        CheckLabel(name, location);
        return _names.Find(CurrentPlace, name, reuse, location);
    }

    /// <summary>
    ///     Creates an element at a place, and the packages around it that no statement declared.
    /// </summary>
    /// <param name="place">The place, which holds nothing.</param>
    /// <param name="symbol">The symbol.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="implied">Whether no statement declares it; it is then in no <c>together</c> block.</param>
    /// <param name="isContainer">Whether it is a container.</param>
    /// <returns>The element.</returns>
    private DescriptionElement Create(NamePlace<DescriptionNode> place, DescriptionSymbol symbol, PlantUmlLocation location, bool implied = false, bool isContainer = false)
    {
        var container = EnsureContainer(place.Parent!, location);
        CountNode(location);
        var element = new DescriptionElement(place.Id, place.Name, symbol, location) { Container = container, KnownName = place.KnownName, Together = implied ? null : CurrentTogether };
        _elements.Add(element);
        place.Data = element;
        element.IsContainer = isContainer;
        _lastNode = isContainer ? _lastNode : element;
        return element;
    }

    /// <summary>
    ///     Gets the container at a place, creating a package there when there is nothing.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The container, or null at the top of the diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is an element that holds none or a note, or the containers nest too deeply.</exception>
    private DescriptionElement? EnsureContainer(NamePlace<DescriptionNode> place, PlantUmlLocation location)
    {
        if (place.Parent is null || place.Data is DescriptionElement { IsContainer: true })
        {
            return place.Data as DescriptionElement;
        }

        if (place.Data is { } other)
        {
            throw Error($"the name '{Shorten(place.Name)}' is already used by {(other is DescriptionNote ? "a note" : "an element")}; a container cannot have it", location, "give the container another name");
        }

        if (place.Depth > _limits.MaxNestingDepth)
        {
            throw NestingError(location);
        }

        var package = Create(place, DescriptionSymbol.Package, location, implied: true, isContainer: true);
        _implied.Add(package);
        return package;
    }

    /// <summary>
    ///     Creates the exception of containers that nest too deeply.
    /// </summary>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The exception.</returns>
    private PlantUmlException NestingError(PlantUmlLocation location) => new(
        PlantUmlDiagnosticCodes.LimitExceeded,
        string.Create(CultureInfo.InvariantCulture, $"the containers nest more than {_limits.MaxNestingDepth} deep"),
        location,
        "nest fewer containers, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");

    /// <summary>
    ///     Opens a block, bounded by <see cref="PlantUmlLimits.MaxNestingDepth"/>.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <exception cref="PlantUmlException">Thrown when the blocks nest too deeply.</exception>
    private void Open(OpenBlock block)
    {
        // A block that opens a container again, or stands in one, may lie deeper than the open blocks
        var around = block.Together is { } together
            ? together.Depth + (block.Container is { } container ? container.Depth + 1 : 0) - 1
            : block.Container!.Depth;
        if (Math.Max(_open.Count, around) >= _limits.MaxNestingDepth)
        {
            throw NestingError(block.Location);
        }

        _open.Add(block);
    }

    /// <summary>
    ///     Closes the innermost block.
    /// </summary>
    /// <param name="statement">The closing statement.</param>
    /// <exception cref="PlantUmlException">Thrown when no block is open.</exception>
    private void Close(SourceStatement statement)
    {
        if (_open.Count == 0 && _closers > 0)
        {
            // (the block was opened on a page before this one, which closed it)
            _closers--;
            return;
        }

        if (_open.Count == 0)
        {
            throw Error("'}' closes no container", statement.Location, "remove the '}', or open a container with 'node Name {'");
        }

        _open.RemoveAt(_open.Count - 1);
    }

    /// <summary>
    ///     Gets the id of the next note without an alias: <c>note</c>, a line feed, and a number. No name or alias holds a
    ///     line feed (a statement is one line; a name in brackets, parentheses, or colons may hold a quote), so the id
    ///     never takes the id of an element or of a floating note.
    /// </summary>
    /// <returns>The id.</returns>
    private string NextNoteId() => "note\n" + (++_noteCount).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     Gets the whole name of a note without one: PlantUML's, but without the number after it, which counts all that
    ///     the program has made so far.
    /// </summary>
    /// <returns>The whole name.</returns>
    private string UnnamedNote() => _names.PrefixIn(CurrentPlace) + "GMN";

    /// <summary>
    ///     Gets the name of the next container without a name: <c>group</c>, a line feed, and a number, which no name can
    ///     hold.
    /// </summary>
    /// <returns>The name.</returns>
    private string NextAnonymousName() => "group\n" + (++_anonymousCount).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     Names an element for a reason, by the name in the text and not by its id.
    /// </summary>
    /// <param name="kind">What it is.</param>
    /// <param name="element">The element.</param>
    /// <returns>The words, for example <c>the node 'Web'</c>.</returns>
    private static string Called(string kind, DescriptionElement element) =>
        element.Name.Contains('\n') ? "a container without a name" : $"the {kind} '{Shorten(element.Name)}'";

    /// <summary>
    ///     Gets the id of the next link.
    /// </summary>
    /// <returns>The id.</returns>
    private string NextLinkId() => "link#" + (_links.Count + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     An open container or <c>together</c> group.
    /// </summary>
    /// <param name="Container">The container, or for a group the container it stands in (null at the top).</param>
    /// <param name="Place">The place of its name.</param>
    /// <param name="Together">The <c>together</c> group, or null for a container.</param>
    /// <param name="Location">The location of the opening statement.</param>
    /// <param name="Keyword">What the block is, for the error of an unclosed block.</param>
    private sealed record OpenBlock(DescriptionElement? Container, NamePlace<DescriptionNode> Place, SvekTogether? Together, PlantUmlLocation Location, string Keyword);
}

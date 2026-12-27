// Portions derived from PlantUML (MIT); see NOTICES.md
using System.Globalization;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <summary>
///     Reads the statements of a class or object diagram into a <see cref="ClassModel"/>.
/// </summary>
/// <remarks>
///     <para>
///         The parser reads PlantUML's class diagram statements one by one, by their leading keywords and with the
///         shared Svek readers, without regular expressions, as PlantUML's <c>ClassDiagramFactory</c> does: classes and
///         their kin (<c>class</c>, <c>abstract</c>, <c>interface</c>, <c>enum</c>, <c>annotation</c>, <c>entity</c>,
///         <c>exception</c>, <c>struct</c>, <c>protocol</c>, <c>metaclass</c>, <c>stereotype</c>, <c>record</c>,
///         <c>dataclass</c>) with display names, generic parameters, stereotypes, colors, <c>extends</c> and
///         <c>implements</c>, and bodies; objects and maps; members added with <c>Name : text</c> and stereotypes added
///         with <c>Name &lt;&lt;S&gt;&gt;</c>; relationships, also to members, association classes, small circles on a line, and constraints on links; packages and namespaces (nested, the names with parts
///         making implicit packages, <c>set separator</c> choosing what separates the parts, stereotypes choosing their
///         outline), frames in the shape of an element (<c>node N {</c>), and <c>together</c>; JSON tables; notes;
///         <c>hide</c>, <c>show</c>, <c>remove</c> and <c>restore</c>, and the tags they find elements by; page texts;
///         pages; the direction; <c>scale</c>; and <c>skinparam</c>.
///     </para>
///     <para>
///         A statement PlantUML accepts but this version does not draw (a stereotype at a circle on a line, the
///         color of a constraint on links, ...) is refused as <see cref="PlantUmlDiagnosticCodes.StatementUnsupported"/>. An element
///         of a description diagram (an actor, a use case, a component, ...) is a located
///         <see cref="PlantUmlDiagnosticCodes.SyntaxError"/>, as PlantUML refuses to mix them without <c>allowmixing</c>.
///         The entities and notes, the links, the label lengths, and the package nesting are bounded by
///         <see cref="PlantUmlLimits"/> (<see cref="PlantUmlDiagnosticCodes.LimitExceeded"/>).
///     </para>
///     <para>
///         An instance reads one diagram on one thread; <see cref="Parse"/> is thread-safe.
///     </para>
/// </remarks>
internal sealed partial class ClassParser
{
    /// <summary>The hint of a statement that mixes description elements into a class diagram.</summary>
    private const string MixingHint = "write 'allowmixing' before it and declare it with its keyword, for example 'component Web', or draw it in a separate diagram";

    /// <summary>The keywords of the elements of the other graph diagrams, which a class diagram refuses.</summary>
    private static readonly HashSet<string> MixingKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "actor", "usecase", "component", "node", "artifact", "cloud", "folder", "frame", "storage", "rectangle",
        "card", "file", "stack", "agent", "hexagon", "person", "boundary", "control", "database", "collections",
        "queue", "label", "port", "portin", "portout", "action", "process", "state", "participant",
    };

    /// <summary>The statements of the diagram.</summary>
    private readonly IReadOnlyList<SourceStatement> _statements;

    /// <summary>The limits of the call.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>The skin parameters in order.</summary>
    private readonly List<SkinParamEntry> _skin = [];

    /// <summary>The entities in order of declaration.</summary>
    private readonly List<ClassEntity> _entities = [];

    /// <summary>The names of the entities, the packages and the floating notes.</summary>
    private readonly NameTree<ClassNode> _names;

    /// <summary>The packages in order of declaration.</summary>
    private readonly List<ClassPackage> _packages = [];

    /// <summary>The packages that only a dotted name made: a statement may still title them, until a class is created.</summary>
    private readonly HashSet<ClassPackage> _untitled = [];

    /// <summary>The notes in order.</summary>
    private readonly List<ClassNote> _notes = [];

    /// <summary>The links in order.</summary>
    private readonly List<ClassLink> _links = [];

    /// <summary>The hide and show rules in order.</summary>
    private readonly List<ClassHideRule> _rules = [];

    /// <summary>The visibilities whose fields (false) or methods (true) are hidden.</summary>
    private readonly HashSet<(MemberVisibility Visibility, bool IsMethod)> _hiddenMembers = [];

    /// <summary>The statements that hide and remove elements.</summary>
    private readonly SvekVisibility _visibility = new();

    /// <summary>The open blocks (packages, namespaces, frames, and <c>together</c>), innermost last.</summary>
    private readonly List<OpenBlock> _open = [];

    /// <summary>How many blocks of the pages before this one may still be closed.</summary>
    private int _closers;

    /// <summary>The number of entities before the statement that is read.</summary>
    private int _earlier;

    /// <summary>The page texts and the size read so far.</summary>
    private readonly CommonStatements _common;

    /// <summary>Whether elements of other kinds may be declared (<c>allowmixing</c>).</summary>
    private bool _allowsMixing;

    /// <summary>Declares a table in the diagram of another kind that has it, or null when a class diagram is read.</summary>
    private Func<SvekName, ClassKind, string?, SourceStatement, ClassEntity>? _declareTable;

    /// <summary>The rank direction.</summary>
    private SvekRankDir _rankDir;

    /// <summary>The class declared last, or the entity or the note created last (the target of a note without <c>of</c>), or null.</summary>
    private ClassNode? _lastNode;

    /// <summary>The nodes and their sides that have a note on a member.</summary>
    private readonly HashSet<(ClassNode Target, NotePosition Rank)> _besideMembers = [];

    /// <summary>The link between two elements read last (the target of <c>note on link</c>), or null.</summary>
    private ClassLink? _lastLink;

    /// <summary>The names in quotes that are links to members of elements that a later line declares, or null for all.</summary>
    private readonly HashSet<string>? _quotedMembers;

    /// <summary>
    ///     The names in quotes with a <c>::</c> that were read as one name: each with its place and the part before the last
    ///     <c>::</c>.
    /// </summary>
    private readonly List<(NamePlace<ClassNode> Place, string Owner, string Name)> _wholeNames = [];

    /// <summary>The elements that a link to their member in quotes made, and that no declaration, member or link has named yet.</summary>
    private readonly HashSet<ClassNode> _guessed = [];

    /// <summary>The number of links created.</summary>
    private int _linkCount;

    /// <summary>The number of notes without an alias created.</summary>
    private int _noteCount;

    /// <summary>The number of frames without a name created.</summary>
    private int _anonymousCount;

    /// <summary>
    ///     Initializes a parser.
    /// </summary>
    /// <param name="statements">The statements.</param>
    /// <param name="limits">The limits.</param>
    /// <param name="quotedMembers">The names in quotes that are links to members of elements that a later line declares, or null for all.</param>
    private ClassParser(IReadOnlyList<SourceStatement> statements, PlantUmlLimits limits, HashSet<string>? quotedMembers)
    {
        _statements = statements;
        _quotedMembers = quotedMembers;
        _limits = limits;
        _names = new NameTree<ClassNode>(NameSeparator.Dot, limits);
        _common = new CommonStatements(limits);
    }

    /// <summary>
    ///     Gets the package that receives the elements being read (the innermost open package), or null at the top.
    /// </summary>
    private ClassPackage? CurrentPackage => _open.LastOrDefault()?.Package;

    /// <summary>
    ///     Gets the place of the innermost open package, or the top of the diagram.
    /// </summary>
    private NamePlace<ClassNode> CurrentPlace => _open.LastOrDefault()?.Place ?? _names.Root;

    /// <summary>
    ///     Gets the <c>together</c> block that receives the elements being read, or null when the innermost block is
    ///     another one.
    /// </summary>
    private SvekTogether? CurrentTogether => _open.LastOrDefault()?.Together;

    /// <summary>
    ///     Reads a class or object diagram.
    /// </summary>
    /// <param name="source">The preprocessed source.</param>
    /// <param name="detected">The detected type (class or object).</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The <see cref="ClassModel"/>, or one for each page.</returns>
    /// <exception cref="PlantUmlException">Thrown, located, when a statement is not valid or not drawn, or a limit is exceeded.</exception>
    public static IPlantUmlDiagram Parse(PreprocessedSource source, DetectedDiagram detected, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(limits);
        return PagedDiagram.Read(detected.Location, source.Settings, limits, start =>
        {
            var parser = Create([]);
            PageStart? next;
            try
            {
                next = parser.ReadPage(start, cancellationToken);
            }
            catch (PlantUmlException mistake) when (parser._wholeNames.Count > 0 && mistake.Code != PlantUmlDiagnosticCodes.LimitExceeded)
            {
                // It may be a statement about an element that a later line declares, so all these names are tried as
                // members: they are, when each element is also named without its member
                parser = Create(null);
                try
                {
                    next = parser.ReadPage(start, cancellationToken);
                    if (parser._guessed.Count == 0)
                    {
                        return (parser.Build(start.Location), next);
                    }
                }
                catch (PlantUmlException second)
                {
                    // The first mistake is the one to give. To PlantUML all these names are members, so it tries its next
                    // kind after the second one too
                    mistake.NextKindMayDraw |= second.NextKindMayDraw;
                }

                throw;
            }

            // Only at the end it is known whether the page has the element before the '::' of a name in quotes
            // (a table cannot be declared after a link to it, so PlantUML draws the whole name beside the table)
            var members = parser._wholeNames.Where(n => parser._names.Get(n.Place, n.Owner) is not (null or ClassEntity { Kind: ClassKind.Map or ClassKind.Json })).Select(n => n.Name).ToHashSet(StringComparer.Ordinal);
            if (members.Count > 0)
            {
                parser = Create(members);
                next = parser.ReadPage(start, cancellationToken);
            }

            return (parser.Build(start.Location), next);

            ClassParser Create(HashSet<string>? quotedMembers)
            {
                var created = new ClassParser(source.Block.Statements, limits, quotedMembers);
                created._skin.AddRange(start.Settings);
                return created;
            }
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
                _earlier = _entities.Count;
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
    ///     Builds the model and applies the skin parameters.
    /// </summary>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    /// <returns>The model.</returns>
    /// <exception cref="PlantUmlException">Thrown when the packages without members make too many elements.</exception>
    private ClassModel Build(PlantUmlLocation keywordLocation)
    {
        _entities.RemoveAll(e => e.OpenedAs is not null);

        // A link of length 1 crosses the direction of the diagram
        foreach (var link in _links)
        {
            var isVertical = link.Length == 1 == (_rankDir == SvekRankDir.LeftToRight);
            if (IsLollipop(link.To))
            {
                ((ClassEntity)link.To).LineSide = isVertical ? LinkDirection.Up : LinkDirection.Left;
            }
            else if (IsLollipop(link.From))
            {
                ((ClassEntity)link.From).LineSide = isVertical ? LinkDirection.Down : LinkDirection.Right;
            }
        }

        // Only here it is known which packages are drawn as elements
        var room = _limits.MaxNodes - _entities.Count - _notes.Count - _points.Count;
        if (_packages.Where(p => !p.HasMembers).Skip(room).FirstOrDefault() is { } tooMany)
        {
            throw NodesError(tooMany.Location);
        }

        var (nodeSep, rankSep) = SvekSyntax.ReadLayoutSettings(_skin);
        var theme = SkinParams.Apply(SkinTheme.Description, _skin, graph: true, description: true);
        return new ClassModel(_entities, _packages, _notes, _links, _rules, _common.Page, theme, keywordLocation)
        {
            RankDir = _rankDir,
            NodeSep = nodeSep,
            RankSep = rankSep,
            LineType = SvekSyntax.ReadLineType(_skin),
            Scale = _common.Scale,
            HiddenMembers = _hiddenMembers.Count == 0 ? null : _hiddenMembers,
            Visibility = _visibility,
            Points = _points,
            Constraints = _constraints,
        };
    }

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

        // (As in PlantUML, 'title : x' adds a member to a class of that name, and 'title -- B' links it)
        var isName = DiagramDetector.PageKeywords.Contains(SvekSyntax.FirstWord(text)) && (HasSpacedColon(text) || SvekSyntax.IsClassLinkAfterPageWord(statement));
        if (!isName && _common.TryRead(_statements, ref index))
        {
            return index;
        }

        if (SvekSyntax.TryReadDirection(text, out var direction))
        {
            _rankDir = direction;
            return index;
        }

        // (before the links, as in PlantUML: 'remove --> B' removes nothing)
        if (ReadVisibility(statement))
        {
            return index;
        }

        if (MixedElements.TextCloser(text) is { } closer)
        {
            var element = MixedElements.ReadWithText(_statements, ref index, closer, _limits);
            DeclareMixed(element, statement, hasText: true);
            return index;
        }

        // A class may have the name of a keyword (Circle "1" *-- "0..*" Point), and the name of a declared class may
        // hold an arrow (class o.B); a.b : text, a.b <<S>>, and () a.b hold none
        var hasStereotypes = SvekSyntax.TryReadStereotypesOfName(text, out var name, out var stereotypes);
        if (!hasStereotypes && SvekSyntax.TryReadLollipop(statement, out var lollipop))
        {
            ReadLollipop(statement, lollipop);
            return index;
        }

        if (SvekSyntax.TryReadConstraint(text, out var constraint, out var colorAt))
        {
            ReadConstraint(statement, constraint, colorAt);
            return index;
        }

        SvekLinkStatement? link = null;
        var isLink = !hasStereotypes && !SvekSyntax.IsTextOfDottedName(text, spaces: true) && !SvekSyntax.IsDottedCircle(text) && SvekSyntax.TryReadLink(statement, out link) && !link.HasBar;
        var mayDeclare = !isLink || (SvekSyntax.IsDeclarationOfName(text) && (BraceIsOnNextLine(index) || !DiagramDetector.IsLinkOfPackage(statement)));
        if (mayDeclare && ReadKeywordStatement(index, SvekSyntax.FirstWord(text)) is { } last)
        {
            return last;
        }

        if (mayDeclare && !hasStereotypes && MixedElements.Declares(text, _allowsMixing))
        {
            DeclareMixed(MixedElements.Read(statement, _limits), statement);
            return index;
        }

        if (isLink)
        {
            ReadLink(statement, link!);
            return index;
        }

        if (hasStereotypes)
        {
            ReadStereotypesOf(name, stereotypes, statement);
            return index;
        }

        if (text.StartsWith("()", StringComparison.Ordinal))
        {
            ReadCircle(statement);
            return index;
        }

        if (text.StartsWith("<>", StringComparison.Ordinal))
        {
            ReadDiamond(statement);
            return index;
        }

        // A member added to an entity (but actor :Bob: is an actor, and as in PlantUML state :Bob: names the state 'state')
        var word = SvekSyntax.FirstWord(text);
        var at = word.Length;
        SvekSyntax.SkipSpaces(text, ref at);
        var isActor = MixingKeywords.Contains(word) && DescriptionParser.SymbolOf(word) is not null && at + 1 < text.Length && !char.IsWhiteSpace(text[at + 1])
            && SvekSyntax.TryReadName(text, ref at, out var shown) && shown.Kind == SvekNameKind.Colon;
        if (!isActor && TryReadMemberStatement(statement))
        {
            return index;
        }

        if (MixingKeywords.Contains(word))
        {
            throw SvekSyntax.Error($"'{word}' is not an element of a class diagram", statement.Location, MixingHint, nextKindMayDraw: isActor);
        }

        // (PlantUML takes the first one for the stereotypes of A, and makes a class of the last letter of the second)
        var i = 0;
        if (SvekSyntax.TryReadName(text, ref i, out name) && Stereotype.ReadNames(text, ref i).Count > 0 && SvekSyntax.TryReadArrow(text, i, out _, out _))
        {
            throw Error(
                $"the link after the stereotype of '{Shorten(name.Text)}' would be lost",
                statement.Location,
                "write the link on a line of its own, and the stereotype in the declaration: 'class A <<S>>'");
        }

        if (RoleWithoutClass(text) is { } role)
        {
            throw Error($"the role '{Shorten(role)}' has no class after it", statement.Location, "write the class after the role: 'A --> /role B'");
        }

        throw CommonStatements.Mistake(statement) ?? Error(
            $"'{Shorten(text)}' is not a class diagram statement",
            statement.Location,
            "declare a class with 'class Name', a member with 'Name : member', and a relationship with 'A <|-- B'");
    }

    /// <summary>
    ///     Finds a role after an arrow that no class follows (<c>A --&gt; /role : label</c>).
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>The role with its slash, or null.</returns>
    private static string? RoleWithoutClass(string text)
    {
        var label = text.IndexOf(" :", StringComparison.Ordinal);
        var link = (label < 0 ? text : text[..label]).TrimEnd();
        var slash = link.LastIndexOf('/');
        return slash > 0 && link.Length - slash > 2 && !link.Skip(slash).Any(char.IsWhiteSpace) && link[..slash].TrimEnd() is [.., '-' or '.' or '=' or '>' or '|' or '*']
            ? link[slash..]
            : null;
    }

    /// <summary>
    ///     Decides whether a statement is a word, a colon with white space at both sides, and a text.
    /// </summary>
    /// <param name="text">The statement text.</param>
    /// <returns>True when it is.</returns>
    internal static bool HasSpacedColon(string text)
    {
        var word = SvekSyntax.FirstWord(text).Length;
        var i = word;
        SvekSyntax.SkipSpaces(text, ref i);
        return i > word && i + 1 < text.Length && text[i] == ':' && char.IsWhiteSpace(text[i + 1]);
    }

    /// <summary>
    ///     Reads a statement that starts with a keyword of the class diagram.
    /// </summary>
    /// <param name="index">The index of the statement.</param>
    /// <param name="word">The first word, in lower case.</param>
    /// <returns>The index of the last statement read, or null when the statement does not start with such a keyword.</returns>
    private int? ReadKeywordStatement(int index, string word)
    {
        var statement = _statements[index];
        var text = statement.Text;
        switch (word)
        {
            case "class" or "abstract" or "interface" or "enum" or "annotation" or "entity" or "exception" or "struct" or "protocol"
                or "metaclass" or "stereotype" or "record" or "dataclass" or "static" or "circle" or "diamond"
                when IsDeclaration(text, word):
                return ReadDeclaration(index, 0);
            case "object" when IsDeclaration(text, word):
                return ReadObject(index);
            case "map" when IsDeclaration(text, word):
                return ReadMap(index);
            case "package" when HasNameOfFrame(text):
                ReadFrame(statement, word, null);
                return index;
            case "package" when _allowsMixing && text[^1] is not ('{' or '}') && !BraceIsOnNextLine(index):
                // (an element with the look of a package)
                return null;
            case "package" or "namespace" when IsDeclaration(text, word):
                return ReadPackage(index, word);
            case "note":
                return ReadNote(index);
            case "hide" or "show" when !IsTextOfKeyword(text):
                throw SvekSyntax.VisibilityError(statement);
            case "together" when SvekSyntax.OpensTogether(text):
                Open(new OpenBlock(CurrentPackage, CurrentPlace, new SvekTogether(CurrentTogether), statement.Location, "together group"));
                return index;
            case "set" when !text.AsSpan(word.Length).TrimStart().StartsWith(":"):
                _names.Separator = NameSeparator.Read(statement);
                return index;
            case "json" when IsDeclaration(text, word):
                return ReadJson(index);
            case "allowmixing" or "allow_mixing" when MixedElements.AllowsMixing(text):
                _allowsMixing = true;
                return index;
            case "layout_new_line" when text.Length == word.Length:
                // (PlantUML reads it, and its drawing is the same without it)
                return index;
            case "url" when SvekSyntax.TryReadUrl(statement, name => PlaceOf(name, reuse: true, statement).Data is not null):
                return index;
        }

        if (text.EndsWith('{') && word != "package" && DescriptionParser.ContainerSymbol(word) is { } symbol && IsFrame(text, word))
        {
            ReadFrame(statement, word, symbol);
            return index;
        }

        // A declaration after a visibility character (+class A)
        var declaration = DiagramDetector.WithoutVisibility(text);
        var keyword = SvekSyntax.FirstWord(declaration);
        if (declaration.Length < text.Length && IsDeclaration(declaration, keyword))
        {
            if (IsClassKeyword(keyword))
            {
                return ReadDeclaration(index, text.Length - declaration.Length);
            }

            if (keyword == "package")
            {
                throw Unsupported("the visibility of a package is not drawn", statement.Location);
            }
        }

        return null;
    }

    /// <summary>
    ///     Opens a block, bounded by <see cref="PlantUmlLimits.MaxNestingDepth"/>.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <exception cref="PlantUmlException">Thrown when the blocks nest too deeply.</exception>
    private void Open(OpenBlock block)
    {
        // (a package that is not at its first opening may lie deeper than the open blocks, but was checked there)
        if (_open.Count >= _limits.MaxNestingDepth || (block.Together is { } together && DepthIn(block.Package, together) > _limits.MaxNestingDepth))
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
            throw Error("'}' closes no package", statement.Location, "remove the '}', or open a package with 'package Name {'");
        }

        _open.RemoveAt(_open.Count - 1);
    }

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
    ///     Checks texts against <see cref="PlantUmlLimits.MaxLabelLength"/>.
    /// </summary>
    /// <param name="texts">The texts.</param>
    /// <param name="location">The location.</param>
    private void CheckLabels(IReadOnlyList<string> texts, PlantUmlLocation location)
    {
        foreach (var text in texts)
        {
            CheckLabel(text, location);
        }
    }

    /// <summary>
    ///     Counts a node (an entity or a note) against <see cref="PlantUmlLimits.MaxNodes"/>.
    /// </summary>
    /// <param name="location">The location of the statement.</param>
    /// <exception cref="PlantUmlException">Thrown when the diagram has too many.</exception>
    private void CountNode(PlantUmlLocation location)
    {
        if (_entities.Count + _notes.Count + _points.Count >= _limits.MaxNodes)
        {
            throw NodesError(location);
        }
    }

    /// <summary>
    ///     Creates the error of too many elements and notes.
    /// </summary>
    /// <param name="location">The location.</param>
    /// <returns>The exception.</returns>
    private PlantUmlException NodesError(PlantUmlLocation location) =>
        new(
            PlantUmlDiagnosticCodes.LimitExceeded,
            string.Create(CultureInfo.InvariantCulture, $"the diagram has more than {_limits.MaxNodes} elements and notes"),
            location,
            "split the diagram, or raise PlantUmlLimits.MaxNodes when the source is trusted");

    /// <summary>
    ///     Gets the number of blocks around a member of a package that a <c>together</c> block creates.
    /// </summary>
    /// <param name="package">The package, or null for the top.</param>
    /// <param name="together">The block, or null.</param>
    /// <returns>The packages and the <c>together</c> blocks around the member.</returns>
    private static int DepthIn(ClassPackage? package, SvekTogether? together)
    {
        var depth = together?.Depth ?? 0;
        for (; package is not null; package = package.Package)
        {
            depth += 1 + (package.Together?.Depth ?? 0);
        }

        return depth;
    }

    /// <summary>
    ///     Creates the error of packages nested too deeply.
    /// </summary>
    /// <param name="location">The location.</param>
    /// <returns>The exception.</returns>
    private PlantUmlException NestingError(PlantUmlLocation location) =>
        new(
            PlantUmlDiagnosticCodes.LimitExceeded,
            string.Create(CultureInfo.InvariantCulture, $"the packages nest more than {_limits.MaxNestingDepth} deep"),
            location,
            "nest fewer packages, or raise PlantUmlLimits.MaxNestingDepth when the source is trusted");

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
    ///     Declares an entity (or finds the one that the name already identifies) and makes it the last entity.
    /// </summary>
    /// <remarks>
    ///     As in PlantUML, a class changes the kind of a class that is already there, and its shown name only with a body;
    ///     an object with a body adds its fields to what is there; and an object without a body and a map are always new.
    /// </remarks>
    /// <param name="name">The name as written.</param>
    /// <param name="kind">The kind of the declaration.</param>
    /// <param name="display">The display written with <c>as</c>, or null.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="hasBody">Whether the lines of a body follow.</param>
    /// <returns>The entity.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the name is a package, a note, or an element that the declaration cannot change, or a limit is
    ///     exceeded.
    /// </exception>
    private ClassEntity Declare(SvekName name, ClassKind kind, string? display, SourceStatement statement, bool hasBody = false)
    {
        CheckLabel(display, statement.Location);

        var reuse = kind is ClassKind.Object || MixedElements.FindsTable(kind, statement);
        var place = PlaceOf(name, reuse, statement);
        if (place.Data is null)
        {
            var created = Create(place, kind, statement.Location, declaresClass: kind is not (ClassKind.Object or ClassKind.Map or ClassKind.Json));
            created.Display = display ?? (kind is ClassKind.Map or ClassKind.Json ? MixedElements.ShownName(name, kind, place, statement) : created.Display);
            return created;
        }

        var joins = place.Data is ClassEntity { IsShape: false, Kind: not (ClassKind.Map or ClassKind.Json) } known && kind switch
        {
            ClassKind.Circle or ClassKind.Diamond or ClassKind.Map or ClassKind.Json => false,
            ClassKind.Object => hasBody,
            _ => known.Kind != ClassKind.Object,
        };
        if (!joins)
        {
            throw NameUsed(name, place.Data, statement, isTable: kind is ClassKind.Map or ClassKind.Json);
        }

        var entity = (ClassEntity)place.Data;
        _guessed.Remove(entity);
        if (kind != ClassKind.Object)
        {
            entity.Kind = kind;
            entity.Display = hasBody && display is not null ? display : entity.Display;
            _lastNode = entity;
        }

        return entity;
    }

    /// <summary>
    ///     Declares an element of another kind. As in PlantUML, one without a text over several lines changes what is there
    ///     already: its text, and what it has of stereotypes and colors.
    /// </summary>
    /// <param name="element">The declaration.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="hasText">Whether it has a text over several lines.</param>
    /// <exception cref="PlantUmlException">Thrown when the name is used by something else, or a limit is exceeded.</exception>
    private void DeclareMixed(MixedElement element, SourceStatement statement, bool hasText = false)
    {
        var name = new SvekName(element.Name, SvekNameKind.Plain);
        var place = PlaceOf(name, reuse: true, statement);
        if (place.Data is ClassNote || (hasText && place.Data is not null))
        {
            throw NameUsed(name, place.Data, statement);
        }

        var display = element.Display ?? element.Name;
        var hasStereotype = element.Stereotype.Labels.Count > 0 || element.Stereotype.Spot is not null;
        if (place.Data is ClassPackage package)
        {
            package.Tags.AddRange(element.Tags);
            package.Title = display;
            package.Stereotypes = hasStereotype ? element.Stereotype.Labels : package.Stereotypes;
            package.Colors = package.Colors?.With(element.Colors) ?? element.Colors;
            return;
        }

        var entity = (ClassEntity?)place.Data ?? Create(place, element.Symbol is null ? ClassKind.State : ClassKind.Element, statement.Location, symbol: element.Symbol);
        _guessed.Remove(entity);
        if (entity is { Symbol: DescriptionSymbol.Port or DescriptionSymbol.PortOut, Package: null })
        {
            // (PlantUML draws its square above everything)
            throw Unsupported("a port outside a container is not drawn; declare it inside one, such as 'component C {' ... '}'", statement.Location);
        }

        entity.Tags.AddRange(element.Tags);
        entity.Display = display;
        if (hasStereotype)
        {
            (entity.Stereotypes, entity.SpotCharacter, entity.SpotColor) = element.Stereotype;
        }

        entity.Colors = entity.Colors?.With(element.Colors) ?? element.Colors;
    }

    /// <summary>
    ///     Resolves the name of a link end, a note target, or a member owner: a floating note, an entity, or a package
    ///     it identifies (see <see cref="NameTree{T}.Find"/>), or a new class, which only a note does not create.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="ofNote">Whether the name is the target of a note.</param>
    /// <returns>The node.</returns>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the name is an element of another diagram type, a note names no element, or a limit is exceeded.
    /// </exception>
    private ClassNode ResolveEnd(SvekName name, SourceStatement statement, bool ofNote = false)
    {
        var (what, example) = name.Kind switch
        {
            // (as in PlantUML, a note may write any name in the marks of another diagram type)
            SvekNameKind.Parenthesized or SvekNameKind.Bracketed or SvekNameKind.Colon when ofNote => (null, null),
            SvekNameKind.Parenthesized => ("a use case", "(" + name.Text + ")"),
            SvekNameKind.Bracketed => ("a component", "[" + name.Text + "]"),
            SvekNameKind.Colon => ("an actor", ":" + name.Text + ":"),
            SvekNameKind.Star or SvekNameKind.History or SvekNameKind.DeepHistory => ("a state", "[*]"),
            SvekNameKind.Interface when ofNote => ("a circle", "() " + name.Text),
            _ => (null, null),
        };
        if (what is not null && example is not null)
        {
            throw SvekSyntax.Error($"'{Shorten(example)}' is {what}, not an element of a class diagram", statement.Location, MixingHint, nextKindMayDraw: ofNote);
        }

        if (name.Kind == SvekNameKind.Interface)
        {
            throw Unsupported($"the circle '() {Shorten(name.Text)}' at the end of a link is not drawn", statement.Location);
        }

        var place = PlaceOf(name, reuse: true, statement);
        if (ofNote && place.Data is null)
        {
            throw name.Kind == SvekNameKind.Plain && SplitMember(name.Text).Member is not null ? SvekSyntax.NoNoteOnMember(name.Text, statement.Location) : SvekSyntax.NothingToNote(name, statement.Location);
        }

        return place.Data ?? Create(place, ClassKind.Class, statement.Location);
    }

    /// <summary>
    ///     Resolves the end of a link, which can be a member of an element (<c>A::member</c>). A name in quotes is one only
    ///     when the diagram has that element: <c>"std::string"</c> is a name of its own, where PlantUML loses the last part.
    /// </summary>
    /// <param name="name">The name as written.</param>
    /// <param name="statement">The statement.</param>
    /// <returns>The node, and the member or null.</returns>
    private (ClassNode Node, string? Member) ResolveLinkEnd(SvekName name, SourceStatement statement)
    {
        // (as in PlantUML, the whole text is the name when something has it)
        if (name.Kind is SvekNameKind.Plain or SvekNameKind.Quoted && !_names.IsKnown(name.Text) && SplitMember(name.Text) is { Member: { } member, Owner: var owner })
        {
            var known = _names.Get(CurrentPlace, owner);
            if (name.Kind == SvekNameKind.Plain || known is not null || _quotedMembers?.Contains(name.Text) != false)
            {
                var node = ResolveEnd(name with { Text = owner }, statement);
                if (name.Kind == SvekNameKind.Plain)
                {
                    _guessed.Remove(node);
                }
                else if (known is null)
                {
                    _guessed.Add(node);
                }

                return (node, member);
            }

            _wholeNames.Add((CurrentPlace, owner, name.Text));
        }

        var end = ResolveEnd(name, statement);
        _guessed.Remove(end);
        return (end, null);
    }

    /// <summary>
    ///     Splits a name into an element and its member at the last <c>::</c>, unless that separates the parts of names.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The element and the member, or the name and null.</returns>
    private (string Owner, string? Member) SplitMember(string name)
    {
        var at = _names.Separator.Text == "::" ? -1 : name.LastIndexOf("::", StringComparison.Ordinal);
        return at > 0 ? (name[..at], name[(at + 2)..]) : (name, null);
    }

    /// <summary>
    ///     Finds the place of a name (see <see cref="NameTree{T}.Find"/>).
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="reuse">Whether the statement uses the name; false when it declares it.</param>
    /// <param name="statement">The statement.</param>
    /// <returns>The place.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is too long or cannot be split.</exception>
    private NamePlace<ClassNode> PlaceOf(SvekName name, bool reuse, SourceStatement statement)
    {
        CheckLabel(name.Text, statement.Location);
        return _names.Find(CurrentPlace, name.Text, reuse, statement.Location);
    }

    /// <summary>
    ///     Creates an entity at a place, and the packages around it that no statement declared.
    /// </summary>
    /// <param name="place">The place, which holds nothing.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="declaresClass">Whether the statement is the declaration of a class.</param>
    /// <param name="symbol">The symbol of an element of a description diagram, or null for another kind.</param>
    /// <returns>The entity.</returns>
    private ClassEntity Create(NamePlace<ClassNode> place, ClassKind kind, PlantUmlLocation location, bool declaresClass = false, DescriptionSymbol? symbol = null)
    {
        var package = EnsurePackage(place.Parent!, location, declaresClass: declaresClass);
        CountNode(location);
        var entity = new ClassEntity(place.Id, place.Name, kind, location) { Package = package, Together = CurrentTogether, KnownName = place.KnownName, Name = place.Name, Symbol = symbol };
        _entities.Add(entity);
        place.Data = entity;
        _lastNode = entity;
        if (kind is not (ClassKind.Object or ClassKind.Map or ClassKind.Json) && !entity.IsShape)
        {
            _untitled.Clear();
        }

        return entity;
    }

    /// <summary>
    ///     Declares the package at a place in the current block. As in PlantUML, the statement that creates it gives it the
    ///     title, and an element that has the name already becomes the package.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="title">The title, or null for the name.</param>
    /// <param name="location">The location of the statement.</param>
    /// <returns>The package.</returns>
    private ClassPackage DeclarePackage(NamePlace<ClassNode> place, string? title, PlantUmlLocation location)
    {
        CheckLabel(title, location);
        return EnsurePackage(place, location, SvekSyntax.Guillemets(title ?? place.Name))!;
    }

    /// <summary>
    ///     Gets the package at a place, creating it and the packages around it when they do not exist.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="title">The title that the statement gives the package, or null when it only names it.</param>
    /// <param name="declaresClass">Whether the statement is the declaration of a class.</param>
    /// <returns>The package, or null at the top of the diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown when the name is a class or a note, or the packages nest too deeply.</exception>
    private ClassPackage? EnsurePackage(NamePlace<ClassNode> place, PlantUmlLocation location, string? title = null, bool declaresClass = false)
    {
        if (place.Parent is null || place.Data is ClassPackage)
        {
            if (title is not null && place.Data is ClassPackage existing && _untitled.Remove(existing))
            {
                existing.Title = title;
            }

            return place.Data as ClassPackage;
        }

        var leaf = title is null ? null : place.Data as ClassEntity;
        if (leaf is { Body.Count: > 0 } or { Entries.Count: > 0 } or { Json: not null } or { Generic: not null } or { Visibility: not MemberVisibility.None })
        {
            throw Unsupported($"'{Shorten(place.Name)}' becomes a package here, and the members, type parameters, or visibility it has are not drawn", location);
        }

        if (leaf is null && place.Data is { } other)
        {
            // PlantUML's class diagram refuses a class in an element, and any name in an element at the top that an earlier
            // statement made. It draws the others without one of the two elements, so no other kind is tried for them
            throw SvekSyntax.Error(
                $"the name '{Shorten(place.Name)}' is already used by {(other is ClassNote ? "a note" : "an element")}; a package cannot have it",
                location,
                "give the package another name",
                nextKindMayDraw: title is null && (declaresClass || (place.Depth == 1 && !_entities.Skip(_earlier).Contains(other))));
        }

        var parent = EnsurePackage(place.Parent, location, declaresClass: declaresClass);
        var together = title is null ? null : leaf is null ? CurrentTogether : leaf.Together;
        if (DepthIn(parent, together) >= _limits.MaxNestingDepth)
        {
            throw NestingError(location);
        }

        var package = new ClassPackage(place.Id, leaf?.Display ?? title ?? place.Name, location)
        {
            Package = parent,
            Together = together,
            Stereotypes = leaf?.Stereotypes ?? [],
            KnownName = place.KnownName,
        };
        _packages.Add(package);
        place.Data = package;
        if (leaf is not null)
        {
            leaf.OpenedAs = package;
            _guessed.Remove(leaf);
        }
        else if (title is null)
        {
            _untitled.Add(package);
        }

        return package;
    }

    /// <summary>
    ///     Creates the error of a name that is already used by another kind of node.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="node">The node that uses it.</param>
    /// <param name="statement">The statement.</param>
    /// <param name="isTable">Whether the statement declares a map or a table of json.</param>
    /// <returns>The exception.</returns>
    private PlantUmlException NameUsed(SvekName name, ClassNode node, SourceStatement statement, bool isTable = false)
    {
        var what = node switch
        {
            ClassPackage => "a package",
            ClassNote => "a note",
            _ => "an element",
        };
        return SvekSyntax.Error(
            $"'{Shorten(name.Text)}' is already {what}",
            statement.Location,
            node is ClassNote ? "give the element or the note another name" : isTable ? MixedElements.TableHint : "give the element another name",
            nextKindMayDraw: !IsUntitled(node));
    }

    /// <summary>
    ///     Decides whether a node is a package that only a dotted name made. When another element takes its name, PlantUML
    ///     draws a class diagram without what is in the package, so no other kind of diagram is tried.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>True when it is.</returns>
    private bool IsUntitled(ClassNode node) => node is ClassPackage package && _untitled.Contains(package);

    /// <summary>
    ///     Gets the id of the next link.
    /// </summary>
    /// <returns>The id.</returns>
    private string NextLinkId() => "link#" + (++_linkCount).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     Gets the id of the next note without an alias: <c>note"k</c>, with a quote that no name or alias can hold, so
    ///     that it never takes the id of an element or of a floating note.
    /// </summary>
    /// <returns>The id.</returns>
    private string NextNoteId() => "note\"" + (++_noteCount).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     Gets the whole name of a note without one: PlantUML's, but without the number after it, which counts all that
    ///     the program has made so far.
    /// </summary>
    /// <returns>The whole name.</returns>
    private string UnnamedNote() => _names.PrefixIn(CurrentPlace) + "GMN";

    /// <summary>
    ///     An open block: a package, a namespace, a frame, or a <c>together</c> group.
    /// </summary>
    /// <param name="Package">The package, or for a group the package it stands in (null at the top).</param>
    /// <param name="Place">The place of its name.</param>
    /// <param name="Together">The <c>together</c> group, or null for another block.</param>
    /// <param name="Location">The location of the opening statement.</param>
    /// <param name="Keyword">What the block is, for the error of an unclosed block.</param>
    private sealed record OpenBlock(ClassPackage? Package, NamePlace<ClassNode> Place, SvekTogether? Together, PlantUmlLocation Location, string Keyword);
}

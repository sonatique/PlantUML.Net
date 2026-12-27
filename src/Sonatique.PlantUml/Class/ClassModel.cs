// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml.Class;

/// <summary>
///     A parsed class or object diagram: its entities, packages, notes, links, <c>hide</c> and <c>show</c> rules, page
///     texts, layout settings, and look.
/// </summary>
/// <remarks>
///     <para>
///         The model is what <see cref="ClassParser"/> produces. At every layout it is lowered to a
///         <see cref="SvekDiagram"/> (<see cref="Lower"/>): every entity gets a <see cref="ClassRenderer"/> image
///         measured with the text layout of the call, every package a cluster image, and the notes and links their
///         Svek counterparts; the Svek engine lays the diagram out and draws it, and the page texts are placed around
///         it.
///     </para>
///     <para>
///         For the document's facts, the nodes are the entities (classes and their kin, objects, and maps) and the
///         packages that hold nothing (notes are not counted), the edges are the links that do not touch a note (hidden
///         links counted), and the subgraphs are the packages and namespaces that hold something. The model is not
///         changed after parsing and is safe for concurrent use.
///     </para>
/// </remarks>
internal sealed class ClassModel : IPlantUmlDiagram
{
    /// <summary>Says which labels of stereotypes the rules show.</summary>
    private readonly Func<string, bool> _showsLabel;

    /// <summary>
    ///     Initializes a model.
    /// </summary>
    /// <param name="entities">The entities in order of declaration.</param>
    /// <param name="packages">The packages in order of declaration (a parent before its children).</param>
    /// <param name="notes">The notes in order.</param>
    /// <param name="links">The links in order.</param>
    /// <param name="rules">The hide and show rules in order.</param>
    /// <param name="page">The page texts.</param>
    /// <param name="theme">The look, with the diagram's skin parameters applied.</param>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    public ClassModel(
        IReadOnlyList<ClassEntity> entities,
        IReadOnlyList<ClassPackage> packages,
        IReadOnlyList<ClassNote> notes,
        IReadOnlyList<ClassLink> links,
        IReadOnlyList<ClassHideRule> rules,
        PageTexts page,
        SkinTheme theme,
        PlantUmlLocation keywordLocation)
    {
        ArgumentNullException.ThrowIfNull(entities);
        ArgumentNullException.ThrowIfNull(packages);
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(theme);
        (Entities, Packages, Notes, Links, Rules) = (entities, packages, notes, links, rules);
        (Page, Theme, KeywordLocation) = (page, theme, keywordLocation);
        SubgraphCount = packages.Count(p => p.HasMembers);
        NodeCount = entities.Count + packages.Count - SubgraphCount;

        // (a link with a point in its middle is two links, and what keeps two points apart is none)
        EdgeCount = links.Count(l => !l.TouchesNote && l is not { From: ClassPoint, To: ClassPoint, Style: LinkStyle.Hidden })
            - links.SelectMany(l => new[] { l.From, l.To }).OfType<ClassPoint>().Distinct().Count();
        _showsLabel = SvekPortionStatement.ShownLabels(rules.Where(r => r.Portion == SvekPortion.Stereotype).Select(r => (r.Show, r.Package is null && !r.EmptyOnly ? r.Gender : null)));
        foreach (var package in packages)
        {
            package.ShownStereotypes = package.Stereotypes.Where(_showsLabel).Select(Stereotype.Shown).ToList();
        }
    }

    /// <summary>Gets the entities in order of declaration.</summary>
    public IReadOnlyList<ClassEntity> Entities { get; }

    /// <summary>Gets the packages in order of declaration, a parent before its children.</summary>
    public IReadOnlyList<ClassPackage> Packages { get; }

    /// <summary>Gets the notes in order.</summary>
    public IReadOnlyList<ClassNote> Notes { get; }

    /// <summary>Gets the links in order.</summary>
    public IReadOnlyList<ClassLink> Links { get; }

    /// <summary>Gets the points in the middle of links, in order. A link with one is two links here, and one in the count.</summary>
    public IReadOnlyList<ClassPoint> Points { get; init; } = [];

    /// <summary>Gets the constraints between links, in order.</summary>
    public IReadOnlyList<ClassConstraint> Constraints { get; init; } = [];

    /// <summary>Gets the hide and show rules in order.</summary>
    public IReadOnlyList<ClassHideRule> Rules { get; }

    /// <summary>Gets the visibilities whose fields (false) or methods (true) are not shown, or null for none.</summary>
    public IReadOnlySet<(MemberVisibility Visibility, bool IsMethod)>? HiddenMembers { get; init; }

    /// <summary>Gets the statements that hide and remove elements.</summary>
    public SvekVisibility Visibility { get; init; } = new();

    /// <summary>Gets the page texts.</summary>
    public PageTexts Page { get; }

    /// <summary>Gets the look, with the diagram's skin parameters applied.</summary>
    public SkinTheme Theme { get; }

    /// <summary>Gets the location the diagram type was detected at (where layout failures are located).</summary>
    public PlantUmlLocation KeywordLocation { get; }

    /// <summary>Gets the rank direction (<c>left to right direction</c>); top to bottom by default.</summary>
    public SvekRankDir RankDir { get; init; }

    /// <summary>Gets the space between neighbors (<c>skinparam nodesep</c>), or null.</summary>
    public double? NodeSep { get; init; }

    /// <summary>Gets the space between ranks (<c>skinparam ranksep</c>), or null.</summary>
    public double? RankSep { get; init; }

    /// <summary>
    ///     Gets how the links are drawn.
    /// </summary>
    public LineType LineType { get; init; }

    /// <summary>Gets the diagram's own scale (its <c>scale</c> statement), or null.</summary>
    public SceneScale? Scale { get; init; }

    /// <inheritdoc/>
    public string? Title => Page.Title?.Text;

    /// <inheritdoc/>
    public int NodeCount { get; }

    /// <inheritdoc/>
    public int EdgeCount { get; }

    /// <inheritdoc/>
    public int SubgraphCount { get; }

    /// <inheritdoc/>
    public Scene Layout(DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var diagram = Lower(context);
        var body = SvekRenderer.Render(diagram, context, Page);
        var scene = ScenePage.Decorate(body, Page, Theme, context.Text, PageMetrics.Svek);
        return (scene with { Background = Theme.Background }).Scaled(Scale);
    }

    /// <summary>
    ///     Gets what is shown of an entity once the hide and show rules are applied in order.
    /// </summary>
    /// <param name="entity">The entity.</param>
    /// <returns>The portions.</returns>
    public ClassPortions PortionsOf(ClassEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var (fields, methods) = entity.IsObjectLike
            ? (ClassBody.Shown(entity.Body, HiddenMembers), (IReadOnlyList<string>)[])
            : ClassBody.Split(entity.Body, HiddenMembers);
        var result = ClassPortions.All with { HiddenMembers = HiddenMembers };
        foreach (var rule in Rules.Where(r => Matches(r, entity)))
        {
            switch (rule.Portion)
            {
                case SvekPortion.Circle:
                    result = result with { Circle = rule.Show };
                    break;
                case SvekPortion.Stereotype:
                    result = result with { Stereotype = rule.Show };
                    break;
                default:
                    var applyFields = rule.Portion is SvekPortion.Members or SvekPortion.Fields && (!rule.EmptyOnly || fields.Count == 0);
                    var applyMethods = rule.Portion is SvekPortion.Members or SvekPortion.Methods && (!rule.EmptyOnly || methods.Count == 0);
                    result = result with
                    {
                        Fields = applyFields ? rule.Show : result.Fields,
                        Methods = applyMethods ? rule.Show : result.Methods,
                    };
                    break;
            }
        }

        if (entity.IsObjectLike)
        {
            return result;
        }

        // An object shows all its stereotypes or none; those of other elements are hidden one by one, in the whole diagram
        var labels = entity.Stereotypes.Where(s => !string.IsNullOrWhiteSpace(s)).ToHashSet(StringComparer.Ordinal);
        var hidden = labels.Where(l => !_showsLabel(l)).ToHashSet(StringComparer.Ordinal);
        return result with
        {
            Stereotype = hidden.Count == 0 || hidden.Count < labels.Count,
            HiddenLabels = hidden.Count == 0 || hidden.Count == labels.Count ? null : hidden,
        };
    }

    /// <summary>
    ///     Lowers the diagram for the Svek engine, measuring its entities with the text layout of a call.
    /// </summary>
    /// <param name="context">The context of the call.</param>
    /// <returns>The lowered diagram.</returns>
    public SvekDiagram Lower(DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var nodes = new Dictionary<ClassNode, SvekNode>(ReferenceEqualityComparer.Instance);
        var meter = new PlantUmlLayoutWorkMeter(context.Limits.MaxLayoutWork, KeywordLocation, context.CancellationToken);
        var clusters = new List<SvekCluster>();
        var together = new SvekTogetherClusters();
        foreach (var node in Packages.Concat<ClassNode>(Entities.Where(e => e.Border is null)).Concat(Points).Concat(Notes))
        {
            together.Count(node.Together, node.Package);
        }

        SvekCluster? ParentOf(ClassNode node) =>
            together.ParentOf(node.Together, node.Package, node.Package is null ? null : (SvekCluster)nodes[node.Package], clusters);

        static SvekHandle HandleOf(ClassNode node, IReadOnlyList<string> stereotypes) => new(node.KnownName, node.Tags, stereotypes);

        var entities = new List<SvekEntity>();
        foreach (var package in Packages)
        {
            meter.Charge(Rules.Count + 1);
            if (!package.HasMembers)
            {
                var box = new SvekEntity(package.Id, ClassRenderer.EmptyPackageImage(package, ShowsStereotypes(package), Theme, context.Text))
                {
                    Parent = ParentOf(package),
                    Handle = HandleOf(package, package.Stereotypes),
                    IsEmptyGroup = true,
                };
                nodes[package] = box;
                entities.Add(box);
                continue;
            }

            var cluster = new SvekCluster(package.Id)
            {
                Parent = ParentOf(package),
                Handle = HandleOf(package, package.Stereotypes),
                Image = ClassRenderer.PackageImage(package, Theme, context.Text),
                EmptiedImage = () => new EmptiedContainerImage(ClassRenderer.EmptyPackageImage(package, ShowsStereotypes(package), Theme, context.Text)),
            };
            nodes[package] = cluster;
            clusters.Add(cluster);
        }

        var qualifiers = QualifierRoom(context.Text);
        foreach (var entity in Entities)
        {
            meter.Charge(Rules.Count + 1);
            var svek = new SvekEntity(entity.Id, ClassRenderer.Image(entity, PortionsOf(entity), Theme, context.Text, qualifiers.GetValueOrDefault(entity)))
            {
                // (a port stands on the border of its container, also when a 'together' block declares it)
                Parent = entity.Border is null ? ParentOf(entity) : (SvekCluster)nodes[entity.Package!],
                Handle = HandleOf(entity, entity.Stereotypes),
                Border = entity.Border,
                Name = ClassRenderer.NameBeside(entity, Theme, context.Text),
            };
            nodes[entity] = svek;
            entities.Add(svek);
        }

        foreach (var point in Points)
        {
            var svek = new SvekPointNode(point.Id, Theme) { Parent = ParentOf(point), Handle = HandleOf(point, []) };
            nodes[point] = svek;
            entities.Add(svek);
        }

        // Floating notes first (links may end at them), then the links, then the notes attached to entities or links
        var notes = new List<SvekNote>();
        foreach (var note in Notes.Where(n => n.IsFloating))
        {
            var svek = new SvekNote(note.Id, note.Text) { Colors = note.Colors, Parent = ParentOf(note), Handle = HandleOf(note, note.Stereotypes), Location = note.Location };
            nodes[note] = svek;
            notes.Add(svek);
        }

        var shownWhole = new Dictionary<ClassNode, ISvekRows?>(ReferenceEqualityComparer.Instance);
        var rows = RowsOfLinks(nodes, shownWhole, meter, context.Text);
        SceneRect? RowAt(ClassNode node, string? member) => member is not null && rows[node].TryGetValue(member, out var row) ? row : null;
        var links = new Dictionary<ClassLink, SvekLink>(ReferenceEqualityComparer.Instance);
        foreach (var link in Links)
        {
            links[link] = new SvekLink(link.Id, nodes[link.From], nodes[link.To])
            {
                TailDecor = link.TailDecor,
                HeadDecor = link.HeadDecor,
                Middle = link.Middle,
                Style = link.Style,
                Thickness = link.Thickness,
                Color = link.Color,
                Colors = link.Colors,
                TextColor = link.TextColor,
                Length = link.Length,
                Direction = link.Direction,
                NoRank = link.NoRank,
                Label = link.Label,
                LabelArrow = link.LabelArrow,
                TailLabel = link.TailLabel,
                HeadLabel = link.HeadLabel,
                TailRole = link.TailRole,
                HeadRole = link.HeadRole,
                FromRow = RowAt(link.From, link.FromMember),
                ToRow = RowAt(link.To, link.ToMember),
                TailQualifier = link.TailQualifier,
                HeadQualifier = link.HeadQualifier,
                Weight = link.Weight,
                Stereotypes = link.Stereotypes,
                Location = link.Location,
            };
        }

        foreach (var note in Notes.Where(n => !n.IsFloating))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var target = note.Target is null ? null : nodes[note.Target];
            var row = note.Member is null ? null : ((target as SvekEntity)?.Image as ISvekRows)?.RowOf(note.Member);

            // As in PlantUML, the note on a member that 'hide' took is not drawn either
            var isOnMember = note.Member is not null && (row is not null || ShownWhole(note.Target!, shownWhole, context.Text)?.RowOf(note.Member) is not null);
            if (note.Member is not null && !isOnMember && note.Whole is null)
            {
                throw NoMember(note.Member, note.Target!, note.Location, "name a member that the element shows, or attach the note to the whole element");
            }

            target = isOnMember || note.Whole is null ? target : nodes[note.Whole];
            var svek = new SvekNote(note.Id, note.Text)
            {
                Colors = note.Colors,
                Parent = ParentOf(note),
                Handle = isOnMember ? new SvekHandle(NameOnMember(note), [], []) : HandleOf(note, note.Stereotypes),
                Target = target,
                Row = row,
                IsOnMember = isOnMember,
                Link = note.OnLink is null ? null : links[note.OnLink],
                Position = note.Position,
                Location = note.Location,
            };
            nodes[note] = svek;
            notes.Add(svek);
        }

        // Keep the notes in text order, as the layout expects
        var order = Notes.Select((n, i) => (n.Id, i)).ToDictionary(p => p.Id, p => p.i, StringComparer.Ordinal);
        return Visibility.Apply(new SvekDiagram
        {
            Entities = entities,
            Clusters = clusters,
            Notes = notes.OrderBy(n => order[n.Id]).ToList(),
            Links = Links.Select(l => links[l]).ToList(),
            Constraints = Constraints.Select(c => new SvekConstraint(links[c.First], links[c.Second], c.Text, c.Location)).ToList(),
            RankDir = RankDir,
            NodeSep = NodeSep,
            RankSep = RankSep,
            LineType = LineType,
            SquaresUnlinked = true,
            Theme = Theme,
            Location = KeywordLocation,
        }, context);
    }

    /// <summary>
    ///     Gets the image of an element with all its members, which tells a member that <c>hide</c> took from one that the
    ///     element does not have. As in PlantUML, the note on a hidden member is not drawn, and a link to one ends at the
    ///     element.
    /// </summary>
    /// <param name="node">The element.</param>
    /// <param name="images">The images of the elements asked for before.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The rows, or null when the node has none.</returns>
    private ISvekRows? ShownWhole(ClassNode node, Dictionary<ClassNode, ISvekRows?> images, TextLayout text)
    {
        if (!images.TryGetValue(node, out var image))
        {
            images[node] = image = node is ClassEntity entity ? ClassRenderer.Image(entity, ClassPortions.All, Theme, text) as ISvekRows : null;
        }

        return image;
    }

    /// <summary>
    ///     Creates the error of a member that the element does not have.
    /// </summary>
    /// <param name="member">The member.</param>
    /// <param name="node">The element.</param>
    /// <param name="location">The location of the statement.</param>
    /// <param name="hint">The hint.</param>
    /// <returns>The exception.</returns>
    private static PlantUmlException NoMember(string member, ClassNode node, PlantUmlLocation location, string hint) =>
        SvekSyntax.Error($"no member '{DiagramDetector.Shorten(member)}' is drawn in '{DiagramDetector.Shorten(node.Id)}'", location, hint);

    /// <summary>
    ///     Finds the rows that the links to members end at.
    /// </summary>
    /// <param name="nodes">The lowered nodes.</param>
    /// <param name="images">The images of the elements with all their members.</param>
    /// <param name="meter">The work meter of the call.</param>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The rows of every element that such a link names, by member; without those that <c>hide</c> took.</returns>
    /// <exception cref="PlantUmlException">Thrown when an element has no such member: PlantUML links the element without a word.</exception>
    private Dictionary<ClassNode, IReadOnlyDictionary<string, SceneRect>> RowsOfLinks(Dictionary<ClassNode, SvekNode> nodes, Dictionary<ClassNode, ISvekRows?> images, PlantUmlLayoutWorkMeter meter, TextLayout text)
    {
        var ends = Links.SelectMany(l => new (ClassNode Node, string? Member, PlantUmlLocation Location)[] { (l.From, l.FromMember, l.Location), (l.To, l.ToMember, l.Location) }).Where(e => e.Member is not null).ToList();
        var rows = new Dictionary<ClassNode, IReadOnlyDictionary<string, SceneRect>>(ReferenceEqualityComparer.Instance);
        var all = new Dictionary<ClassNode, IReadOnlyDictionary<string, SceneRect>>(ReferenceEqualityComparer.Instance);
        IReadOnlyDictionary<string, SceneRect> none = System.Collections.ObjectModel.ReadOnlyDictionary<string, SceneRect>.Empty;
        foreach (var group in ends.GroupBy(e => e.Node, ReferenceEqualityComparer.Instance).Select(g => g.ToList()))
        {
            var node = group[0].Node;
            var members = group.Select(e => e.Member!).ToHashSet(StringComparer.Ordinal);
            meter.Charge((long)members.Count * ((node as ClassEntity)?.Body.Count ?? 0));
            rows[node] = ((nodes[node] as SvekEntity)?.Image as ISvekRows)?.RowsOfLinks(members) ?? none;
            if (rows[node].Count < members.Count)
            {
                all[node] = ShownWhole(node, images, text)?.RowsOfLinks(members) ?? none;
            }
        }

        foreach (var (node, member, location) in ends)
        {
            if (!rows[node].ContainsKey(member!) && !all[node].ContainsKey(member!))
            {
                throw NoMember(member!, node, location, "name a member that the element shows, or write 'set separator ::' before names with '::'");
            }
        }

        return rows;
    }

    /// <summary>
    ///     Gets the name by which <c>hide</c> and <c>remove</c> find a note on a member: PlantUML names it after the
    ///     element and the side.
    /// </summary>
    /// <param name="note">The note.</param>
    /// <returns>The name.</returns>
    private static string NameOnMember(ClassNote note) => note.Target!.KnownName + "$$$" + note.Rank.ToString().ToUpperInvariant();

    /// <summary>
    ///     Gets the room that the qualifiers at a node need along its sides. Above or below it PlantUML makes a class 1.3
    ///     times as wide as they are (<c>EntityImageClass.getKalWidth</c>); beside it the node is as high as their column.
    /// </summary>
    /// <param name="text">The text layout of the call.</param>
    /// <returns>The least sizes of the nodes that have qualifiers.</returns>
    private Dictionary<ClassNode, (double Width, double Height)> QualifierRoom(TextLayout text)
    {
        var sums = new Dictionary<(ClassNode Node, NotePosition Side), double>();
        foreach (var link in Links)
        {
            var loop = ReferenceEquals(link.From, link.To);
            var beside = loop || link.Length > 1 == (RankDir == SvekRankDir.LeftToRight);
            var (before, after) = beside ? (NotePosition.Left, NotePosition.Right) : (NotePosition.Top, NotePosition.Bottom);
            var (tail, head) = link.Direction is LinkDirection.Up or LinkDirection.Left ? (before, after) : (after, before);
            foreach (var (node, qualifier, side) in new[] { (link.From, link.TailQualifier, loop ? NotePosition.Right : tail), (link.To, link.HeadQualifier, loop ? NotePosition.Right : head) })
            {
                if (qualifier is not null)
                {
                    var (width, height) = SvekLayout.QualifierSize(SvekLayout.QualifierText(qualifier, Theme, text, link.Location));
                    sums[(node, side)] = sums.GetValueOrDefault((node, side)) + (beside ? height + (2 * SvekLayout.QualifierGap) : 1.3 * width);
                }
            }
        }

        return sums.GroupBy(s => s.Key.Node).ToDictionary(
            g => g.Key,
            g => (g.Where(s => s.Key.Side is NotePosition.Top or NotePosition.Bottom).Select(s => s.Value).DefaultIfEmpty().Max(),
                g.Where(s => s.Key.Side is NotePosition.Left or NotePosition.Right).Select(s => s.Value).DefaultIfEmpty().Max()));
    }

    /// <summary>
    ///     Decides whether a package without members and without a symbol shows its stereotypes. PlantUML shows all of them
    ///     or none, by the last rule about the package itself: <c>empty</c> changes nothing for stereotypes, and a package
    ///     is of no kind.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <returns>True when it does.</returns>
    private bool ShowsStereotypes(ClassPackage package)
    {
        var labels = package.Stereotypes.Select(SvekPortionStatement.Bracketed).ToHashSet(StringComparer.Ordinal);
        return Rules.LastOrDefault(r => r.Portion == SvekPortion.Stereotype
            && (r.Package is null || r.Package == package.Package)
            && (r.Gender is null || r.Element == package || labels.Contains(r.Gender)))?.Show ?? true;
    }

    /// <summary>
    ///     Decides whether a rule applies to an entity.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <param name="entity">The entity.</param>
    /// <returns>True when it does.</returns>
    private static bool Matches(ClassHideRule rule, ClassEntity entity)
    {
        if (rule.Package is not null && rule.Package != entity.Package)
        {
            return false;
        }

        if (rule.Gender is not { } gender)
        {
            return true;
        }

        if (gender.StartsWith("<<", StringComparison.Ordinal))
        {
            return entity.Stereotypes.Any(s => SvekPortionStatement.Bracketed(s) == gender);
        }

        return gender.ToLowerInvariant() switch
        {
            "class" => entity.Kind == ClassKind.Class,
            "abstract" => entity.Kind == ClassKind.AbstractClass,
            "interface" => entity.Kind == ClassKind.Interface,
            "enum" => entity.Kind == ClassKind.Enum,
            "annotation" => entity.Kind == ClassKind.Annotation,
            "exception" => entity.Kind == ClassKind.Exception,
            "struct" => entity.Kind == ClassKind.Struct,
            "protocol" => entity.Kind == ClassKind.Protocol,
            "metaclass" => entity.Kind == ClassKind.Metaclass,
            "stereotype" => entity.Kind == ClassKind.Stereotype,
            "record" => entity.Kind == ClassKind.Record,
            "dataclass" => entity.Kind == ClassKind.DataClass,
            "object" => entity.Kind == ClassKind.Object,
            _ => rule.Portion == SvekPortion.Methods ? gender == entity.Name : rule.Element == entity,
        };
    }
}

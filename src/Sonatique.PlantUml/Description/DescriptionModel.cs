// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.Description;

/// <summary>
///     A parsed description diagram (a use case, component, or deployment diagram): its elements (leaves and
///     containers), notes, links, page texts, layout settings, and look.
/// </summary>
/// <remarks>
///     <para>
///         The model is what <see cref="DescriptionParser"/> produces. At every layout it is lowered to a
///         <see cref="SvekDiagram"/> (<see cref="Lower"/>): every leaf element gets a <see cref="DescriptionRenderer"/>
///         image measured with the text layout of the call, every container a cluster with the image of its symbol, and
///         the notes and links their Svek counterparts; the Svek engine lays the diagram out and draws it, and the page
///         texts are placed around it.
///     </para>
///     <para>
///         For the document's facts, which also count what <c>hide</c> and <c>remove</c> take away, the nodes are the
///         leaf elements (actors, use cases, components, interfaces, ports, and the leaf symbols), the edges are the
///         links (the hidden ones included, the links of notes not), and the subgraphs are the containers. The model is
///         not changed after parsing and is safe for concurrent use.
///     </para>
/// </remarks>
internal sealed class DescriptionModel : IPlantUmlDiagram
{
    /// <summary>
    ///     Initializes a model.
    /// </summary>
    /// <param name="elements">The elements (leaves and containers) in order of creation.</param>
    /// <param name="notes">The notes in order.</param>
    /// <param name="links">The links in order.</param>
    /// <param name="page">The page texts.</param>
    /// <param name="theme">The look, with the diagram's skin parameters applied.</param>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    public DescriptionModel(
        IReadOnlyList<DescriptionElement> elements,
        IReadOnlyList<DescriptionNote> notes,
        IReadOnlyList<DescriptionLink> links,
        PageTexts page,
        SkinTheme theme,
        PlantUmlLocation keywordLocation)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(theme);
        (Elements, Notes, Links, Page, Theme, KeywordLocation) = (elements, notes, links, page, theme, keywordLocation);
        NodeCount = elements.Count(e => !e.HasMembers);
        EdgeCount = links.Count(l => !l.TouchesNote);
        SubgraphCount = elements.Count(e => e.HasMembers);
    }

    /// <summary>Gets the elements (leaves and containers) in order of creation.</summary>
    public IReadOnlyList<DescriptionElement> Elements { get; }

    /// <summary>Gets the notes in order.</summary>
    public IReadOnlyList<DescriptionNote> Notes { get; }

    /// <summary>Gets the links in order.</summary>
    public IReadOnlyList<DescriptionLink> Links { get; }

    /// <summary>Gets the page texts.</summary>
    public PageTexts Page { get; }

    /// <summary>Gets the look, with the diagram's skin parameters applied.</summary>
    public SkinTheme Theme { get; }

    /// <summary>Gets the location the diagram type was detected at (where layout failures are located).</summary>
    public PlantUmlLocation KeywordLocation { get; }

    /// <summary>Gets the statements that hide and remove elements.</summary>
    public SvekVisibility Visibility { get; init; } = new();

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
    ///     Lowers the diagram for the Svek engine, measuring its elements with the text layout of a call.
    /// </summary>
    /// <param name="context">The context of the call.</param>
    /// <returns>The lowered diagram.</returns>
    public SvekDiagram Lower(DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var nodes = new Dictionary<DescriptionNode, SvekNode>(ReferenceEqualityComparer.Instance);
        var clusters = new List<SvekCluster>();
        var together = new SvekTogetherClusters();
        foreach (var node in Elements.Where(e => e.Border is null).Concat<DescriptionNode>(Notes))
        {
            together.Count(node.Together, node.Container);
        }

        SvekCluster? ClusterOf(DescriptionNode node) =>
            together.ParentOf(node.Together, node.Container, node.Container is null ? null : (SvekCluster)nodes[node.Container], clusters);

        static SvekHandle HandleOf(DescriptionNode node) => new(node.KnownName, node.Tags, node is DescriptionElement element ? element.Stereotypes : ((DescriptionNote)node).Stereotypes);

        // The containers, parents first
        foreach (var container in Elements.Where(e => e.HasMembers).OrderBy(e => e.Depth))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var cluster = new SvekCluster(container.Id)
            {
                Parent = ClusterOf(container),
                Handle = HandleOf(container),
                Image = DescriptionRenderer.ContainerImage(container, Theme, context.Text),
                EmptiedImage = () => new EmptiedContainerImage(DescriptionRenderer.Image(container, Theme, context.Text)),
            };
            nodes[container] = cluster;
            clusters.Add(cluster);
        }

        var entities = new List<SvekEntity>();
        foreach (var element in Elements.Where(e => !e.HasMembers))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var image = element.Table is { } table
                ? ClassRenderer.Image(table, ClassPortions.All with { Stereotype = element.ShownStereotypes.Count > 0 }, Theme, context.Text)
                : DescriptionRenderer.Image(element, Theme, context.Text);
            var entity = new SvekEntity(element.Id, image)
            {
                // (a port stands on the border of its container, also when a 'together' block declares it)
                Parent = element.Border is null ? ClusterOf(element) : (SvekCluster)nodes[element.Container!],
                Handle = HandleOf(element),
                IsEmptyGroup = element.IsContainer,
                Border = element.Border,
                Name = DescriptionRenderer.NameBeside(element, Theme, context.Text),
            };
            nodes[element] = entity;
            entities.Add(entity);
        }

        // Floating notes first (links may end at them), then the links, then the attached notes
        var notes = new List<SvekNote>();
        foreach (var note in Notes.Where(n => n.IsFloating))
        {
            var svek = new SvekNote(note.Id, note.Text) { Colors = note.Colors, Parent = ClusterOf(note), Handle = HandleOf(note), Location = note.Location };
            nodes[note] = svek;
            notes.Add(svek);
        }

        var links = new Dictionary<DescriptionLink, SvekLink>(ReferenceEqualityComparer.Instance);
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
                Weight = link.Weight,
                Stereotypes = link.Stereotypes,
                Location = link.Location,
            };
        }

        foreach (var note in Notes.Where(n => !n.IsFloating))
        {
            var svek = new SvekNote(note.Id, note.Text)
            {
                Colors = note.Colors,
                Parent = ClusterOf(note),
                Handle = HandleOf(note),
                Target = note.Target is null ? null : nodes[note.Target],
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
            RankDir = RankDir,
            NodeSep = NodeSep,
            RankSep = RankSep,
            LineType = LineType,
            SquaresUnlinked = true,
            Theme = Theme,
            Location = KeywordLocation,
        }, context);
    }
}

// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;
using Sonatique.PlantUml.Svek;

namespace Sonatique.PlantUml.State;

/// <summary>
///     A parsed state diagram: its states and pseudo-states (composite states with their regions), notes, transitions,
///     page texts, layout settings, and look.
/// </summary>
/// <remarks>
///     <para>
///         The model is what <see cref="StateParser"/> produces. At every layout it is lowered to a
///         <see cref="SvekDiagram"/> (<see cref="Lower"/>): every simple state and pseudo-state gets a
///         <see cref="StateRenderer"/> image measured with the text layout of the call, every composite state a cluster
///         with its image (and, when it has concurrent regions, one cluster without image per region, stacked or side
///         by side by the engine with dashed separators, which PlantUML does not draw in a frame or in a composite
///         state with a point on its border or that a transition or the line of a note enters or leaves), and the notes
///         and transitions their Svek
///         counterparts; the Svek engine lays the diagram out and draws it, and the page texts are placed around it.
///     </para>
///     <para>
///         For the document's facts, the nodes are the simple states, the composite states and frames that hold nothing,
///         and the pseudo-states (start, end, choice, fork, join, junction, and history), the edges are the transitions
///         (not the links of notes), and the subgraphs are the other composite states and frames. The model is not
///         changed after parsing and is safe for concurrent use.
///     </para>
/// </remarks>
internal sealed class StateModel : IPlantUmlDiagram
{
    /// <summary>
    ///     Initializes a model.
    /// </summary>
    /// <param name="elements">The states and pseudo-states in order of creation.</param>
    /// <param name="notes">The notes in order.</param>
    /// <param name="transitions">The transitions in order.</param>
    /// <param name="page">The page texts.</param>
    /// <param name="theme">The look, with the diagram's skin parameters applied.</param>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    public StateModel(
        IReadOnlyList<StateElement> elements,
        IReadOnlyList<StateNote> notes,
        IReadOnlyList<StateTransition> transitions,
        PageTexts page,
        SkinTheme theme,
        PlantUmlLocation keywordLocation)
    {
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(transitions);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(theme);
        (Elements, Notes, Transitions, Page, Theme, KeywordLocation) = (elements, notes, transitions, page, theme, keywordLocation);
        NodeCount = elements.Count(e => !e.IsCluster);
        EdgeCount = transitions.Count(t => !t.TouchesNote);
        SubgraphCount = elements.Count(e => e.IsCluster);
    }

    /// <summary>Gets the states and pseudo-states in order of creation.</summary>
    public IReadOnlyList<StateElement> Elements { get; }

    /// <summary>Gets the notes in order.</summary>
    public IReadOnlyList<StateNote> Notes { get; }

    /// <summary>Gets the transitions in order.</summary>
    public IReadOnlyList<StateTransition> Transitions { get; }

    /// <summary>Gets the page texts.</summary>
    public PageTexts Page { get; }

    /// <summary>Gets the look, with the diagram's skin parameters applied.</summary>
    public SkinTheme Theme { get; }

    /// <summary>Gets the location the diagram type was detected at (where layout failures are located).</summary>
    public PlantUmlLocation KeywordLocation { get; }

    /// <summary>Gets the statements that hide and remove states.</summary>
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

    /// <summary>Gets a value indicating whether states without descriptions are drawn without their line (<c>hide empty description</c>).</summary>
    public bool HideEmptyDescription { get; init; }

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
    ///     Gets the id of the cluster that stands for a region of a composite state with concurrent regions, or of the
    ///     diagram.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <returns>The id (never the id of an element or a note: it holds a quote, which no name can hold).</returns>
    public static string RegionClusterId(StateRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        return region.Owner?.Id + "\"region" + region.Index.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Lowers the diagram for the Svek engine, measuring its elements with the text layout of a call.
    /// </summary>
    /// <param name="context">The context of the call.</param>
    /// <returns>The lowered diagram.</returns>
    public SvekDiagram Lower(DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var nodes = new Dictionary<StateNode, SvekNode>(ReferenceEqualityComparer.Instance);
        var regions = new Dictionary<StateRegion, SvekCluster>(ReferenceEqualityComparer.Instance);
        SvekCluster? ClusterOf(StateNode node) => node.Region is { } region ? regions[region] : null;
        static SvekHandle HandleOf(StateNode node) => new(node.KnownName, node.Tags, node is StateElement element ? element.Table?.Stereotypes ?? element.Stereotypes : ((StateNote)node).Stereotypes);
        static SvekCluster RegionCluster(StateRegion region, SvekCluster? parent) => new(RegionClusterId(region))
        {
            Parent = parent,
            Handle = region.KnownName is { } name ? new SvekHandle(name, [], []) : null,
            IsState = true,
            IsRegion = true,
            Autonomous = parent is null,
            EmptiedImage = () => EmptiedRegionImage.Instance,
        };

        // As in PlantUML, a composite state that a transition or the line of a note enters or leaves is one box with all
        // its regions, and so is one with a point or a pin on its border
        static IEnumerable<StateElement> Around(StateNode node)
        {
            for (var owner = node.Region?.Owner; owner is not null; owner = owner.Region?.Owner)
            {
                yield return owner;
            }
        }

        var bordered = Elements.Where(e => e.Border is not null).Select(e => e.Region!).ToHashSet();
        var crossed = Transitions.Select(t => (t.From, t.To))
            .Concat(Notes.Where(n => n.Target is not null).Select(n => (From: (StateNode)n, To: n.Target!)))
            .SelectMany(l => Around(l.From).Except(Around(l.To)).Concat(Around(l.To).Except(Around(l.From))))
            .Concat(bordered.Select(r => r.Owner!))
            .ToHashSet();

        // PlantUML draws every other composite state as a picture of its own, without its text color
        bool IsAlone(StateElement composite) => !composite.IsFrame && !crossed.Contains(composite);
        bool LooksLikeAFrame(StateElement composite) => composite.IsFrame || (composite.WasFrame && !IsAlone(composite));

        // The regions at the top of the diagram, each laid out on its own; then the composite states, parents first, with a
        // cluster per region when the regions are concurrent
        var clusters = new List<SvekCluster>();
        foreach (var region in Elements.Concat<StateNode>(Notes).Select(n => n.Region).OfType<StateRegion>().Where(r => r.Owner is null).Distinct())
        {
            regions[region] = RegionCluster(region, parent: null);
            clusters.Add(regions[region]);
        }

        foreach (var composite in Elements.Where(e => e.IsCluster).OrderBy(e => e.Depth))
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var concurrent = composite.Regions.Count > 1;
            var cluster = new SvekCluster(composite.Id)
            {
                Parent = ClusterOf(composite),
                Handle = HandleOf(composite),
                IsState = !composite.IsFrame,
                TakesPointers = IsAlone(composite),
                Image = LooksLikeAFrame(composite)
                    ? StateRenderer.FrameImage(composite, Theme, context.Text)
                    : StateRenderer.CompositeImage(composite, !IsAlone(composite), Theme, context.Text),
                EmptiedImage = () => LooksLikeAFrame(composite)
                    ? new EmptiedContainerImage(StateRenderer.EmptyFrameImage(composite, Theme, context.Text))
                    : StateRenderer.CompositeImage(composite, !IsAlone(composite), Theme, context.Text, emptied: true),
                Concurrency = concurrent && !composite.IsFrame && !crossed.Contains(composite) ? composite.Concurrency : ClusterConcurrency.None,
            };
            nodes[composite] = cluster;
            clusters.Add(cluster);
            foreach (var region in composite.Regions)
            {
                if (!concurrent || bordered.Contains(region))
                {
                    regions[region] = cluster;
                    continue;
                }

                regions[region] = RegionCluster(region, cluster);
                clusters.Add(regions[region]);
            }
        }

        var entities = new List<SvekEntity>();
        foreach (var element in Elements.Where(e => !e.IsCluster))
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            // (as in PlantUML, 'hide empty description' does not change a composite state without members)
            var image = element switch
            {
                { Table: { } table } => ClassRenderer.Image(table, ClassPortions.All, Theme, context.Text),
                { IsFrame: true } => StateRenderer.EmptyFrameImage(element, Theme, context.Text),
                _ => StateRenderer.Image(element, HideEmptyDescription && !element.IsComposite, RankDir, Theme, context.Text),
            };
            var entity = new SvekEntity(element.Id, image)
            {
                Parent = ClusterOf(element),
                Handle = HandleOf(element),
                IsEmptyGroup = element.IsFrame,
                Border = element.Border,
                Name = StateRenderer.NameBeside(element, Theme, context.Text),
            };
            nodes[element] = entity;
            entities.Add(entity);
        }

        // Floating notes first (transitions may end at them), then the transitions, then the attached notes
        var notes = new List<SvekNote>();
        foreach (var note in Notes.Where(n => n.IsFloating))
        {
            var svek = new SvekNote(note.Id, note.Text) { Colors = note.Colors, Parent = ClusterOf(note), Handle = HandleOf(note), Location = note.Location };
            nodes[note] = svek;
            notes.Add(svek);
        }

        var links = new Dictionary<StateTransition, SvekLink>(ReferenceEqualityComparer.Instance);
        foreach (var transition in Transitions)
        {
            links[transition] = new SvekLink(transition.Id, nodes[transition.From], nodes[transition.To])
            {
                TailDecor = transition.TailDecor,
                HeadDecor = transition.HeadDecor,
                Style = transition.Style,
                Thickness = transition.Thickness,
                Color = transition.Color,
                Colors = transition.Colors,
                TextColor = transition.TextColor,
                Length = transition.Length,
                Direction = transition.Direction,
                NoRank = transition.NoRank,
                Label = transition.Label,
                Location = transition.Location,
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
            Links = Transitions.Select(t => links[t]).ToList(),
            RankDir = RankDir,
            NodeSep = NodeSep,
            RankSep = RankSep,
            LineType = LineType,
            Theme = Theme,
            Location = KeywordLocation,
        }, context);
    }
}

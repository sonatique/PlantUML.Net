// Portions derived from PlantUML (MIT); see NOTICES.md
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Styling;

namespace Sonatique.PlantUml.Sequence;

/// <summary>
///     A parsed sequence diagram: its participants in drawing order, its boxes, its events from top to bottom, its page
///     texts, and its look.
/// </summary>
/// <remarks>
///     <para>
///         The model is what <see cref="SequenceParser"/> produces and what <see cref="SequenceLayout"/> and
///         <see cref="SequenceRenderer"/> draw. Participants are sorted by their <c>order</c> values (declaration order
///         otherwise) and every event refers to them by index. The life changes that happen on a message's arrow
///         (<c>++</c>, <c>--</c>, <c>!!</c>, or an <c>activate</c> right after it) belong to that message.
///     </para>
///     <para>
///         For the document's facts, the nodes are the participants, the edges are the messages, and the subgraphs are
///         the boxes. The model is immutable and safe for concurrent use; every <see cref="Layout"/> call lays the
///         diagram out afresh under the limits of the call.
///     </para>
/// </remarks>
internal sealed class SequenceModel : IPlantUmlDiagram
{
    /// <summary>
    ///     Initializes a model.
    /// </summary>
    /// <param name="participants">The participants in drawing order.</param>
    /// <param name="boxes">The boxes.</param>
    /// <param name="events">The events from top to bottom.</param>
    /// <param name="page">The page texts.</param>
    /// <param name="theme">The look, with the diagram's skin parameters applied.</param>
    /// <param name="keywordLocation">The location the diagram type was detected at.</param>
    public SequenceModel(
        IReadOnlyList<SequenceParticipant> participants,
        IReadOnlyList<SequenceBox> boxes,
        IReadOnlyList<SequenceEvent> events,
        PageTexts page,
        SkinTheme theme,
        PlantUmlLocation keywordLocation)
    {
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(boxes);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(theme);
        Participants = participants;
        Boxes = boxes;
        Events = events;
        Page = page;
        Theme = theme;
        KeywordLocation = keywordLocation;
        EdgeCount = events.OfType<SequenceArrow>().Sum(a => a is SequenceMessage message ? 1 + message.MoreReceivers.Length : 1);
    }

    /// <summary>
    ///     Gets the participants in drawing order.
    /// </summary>
    public IReadOnlyList<SequenceParticipant> Participants { get; }

    /// <summary>
    ///     Gets the boxes.
    /// </summary>
    public IReadOnlyList<SequenceBox> Boxes { get; }

    /// <summary>
    ///     Gets the events from top to bottom.
    /// </summary>
    public IReadOnlyList<SequenceEvent> Events { get; }

    /// <summary>
    ///     Gets the page texts.
    /// </summary>
    public PageTexts Page { get; }

    /// <summary>
    ///     Gets the look, with the diagram's skin parameters applied.
    /// </summary>
    public SkinTheme Theme { get; }

    /// <summary>
    ///     Gets the location the diagram type was detected at (where layout failures are located).
    /// </summary>
    public PlantUmlLocation KeywordLocation { get; }

    /// <summary>
    ///     Gets the diagram's own scale (its <c>scale</c> statement), or null.
    /// </summary>
    public SceneScale? Scale { get; init; }

    /// <inheritdoc/>
    public string? Title => Page.Title?.Text;

    /// <inheritdoc/>
    public int NodeCount => Participants.Count;

    /// <inheritdoc/>
    public int EdgeCount { get; }

    /// <inheritdoc/>
    public int SubgraphCount => Boxes.Count;

    /// <inheritdoc/>
    public Scene Layout(DiagramRenderContext context) => ScenePages.Stack(LayoutPages(context));

    /// <inheritdoc/>
    /// <remarks>
    ///     As in PlantUML, every page has the page texts, apart from the title: that of the diagram is on the first page, and
    ///     each page after it has the one of its <c>newpage</c>. A scale counts for each page.
    /// </remarks>
    public IReadOnlyList<Scene> LayoutPages(DiagramRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var geometry = SequenceLayout.Run(this, context);
        var pages = SequenceRenderer.Render(this, geometry).Zip(geometry.Pages, (body, page) =>
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var scene = ScenePage.Decorate(body, Page with { Title = page.Title }, Theme, context.Text);

            // (what is on every page, the heads and the page texts, can be large)
            context.Charge(page == geometry.Pages[0] ? 0 : SequenceLayout.PartWork * scene.Items.Count, page.Location);
            return (scene with { Background = Theme.Background }).Scaled(Scale);
        });
        return ScenePages.Fitting(pages, [.. geometry.Pages.Skip(1).Select(page => page.Location)]);
    }
}

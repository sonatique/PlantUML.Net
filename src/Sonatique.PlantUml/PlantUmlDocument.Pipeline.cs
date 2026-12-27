using System.Globalization;
using Sonatique.PlantUml.Activity;
using Sonatique.PlantUml.Class;
using Sonatique.PlantUml.Description;
using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Sequence;
using Sonatique.PlantUml.State;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml;

/// <summary>
///     A parsed diagram: its metadata and the layout that turns it into a scene.
/// </summary>
/// <remarks>
///     <para>
///         This is the seam between <see cref="PlantUmlDocument"/> and the diagram subsystems: a diagram parser
///         (registered in <see cref="DiagramRegistry"/>) produces it once when the document is parsed, and every
///         layout asks it for a scene under the limits of the call.
///     </para>
///     <para>
///         Implementations are immutable and safe for concurrent use; <see cref="Layout"/> keeps no state between calls.
///     </para>
/// </remarks>
internal interface IPlantUmlDiagram
{
    /// <summary>
    ///     Gets the title of the diagram, or null.
    /// </summary>
    string? Title { get; }

    /// <summary>
    ///     Gets the number of nodes.
    /// </summary>
    int NodeCount { get; }

    /// <summary>
    ///     Gets the number of edges.
    /// </summary>
    int EdgeCount { get; }

    /// <summary>
    ///     Gets the number of subgraphs.
    /// </summary>
    int SubgraphCount { get; }

    /// <summary>
    ///     Lays the diagram out under the limits of a call and describes it as a scene, whose view box is the natural
    ///     size.
    /// </summary>
    /// <param name="context">The context of the call: limits, text layout and cancellation.</param>
    /// <returns>The scene.</returns>
    /// <exception cref="PlantUmlException">Thrown when a limit is exceeded, a text uses markup that is not supported, or the layout fails.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the call is canceled.</exception>
    Scene Layout(DiagramRenderContext context);

    /// <summary>
    ///     Lays the diagram out as <see cref="Layout"/> does, and describes each of its pages as a scene.
    /// </summary>
    /// <param name="context">The context of the call.</param>
    /// <returns>The pages from top to bottom, at least one.</returns>
    /// <exception cref="PlantUmlException">Thrown as by <see cref="Layout"/>, and when the pages are too high for one picture.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the call is canceled.</exception>
    IReadOnlyList<Scene> LayoutPages(DiagramRenderContext context) => [Layout(context)];
}

/// <summary>
///     Where a page of a graph diagram starts.
/// </summary>
/// <param name="Index">The index of its first statement.</param>
/// <param name="Closers">How many blocks of the pages before it may still be closed.</param>
/// <param name="Location">The location of its <c>newpage</c>, or that of the diagram.</param>
internal sealed record PageStart(int Index, int Closers, PlantUmlLocation Location);

/// <summary>
///     A graph diagram with <c>newpage</c>. As in PlantUML, each page is a diagram of its own: it has no element, setting
///     or page text of the pages before it.
/// </summary>
internal sealed class PagedDiagram : IPlantUmlDiagram
{
    /// <summary>The pages from top to bottom.</summary>
    private readonly List<IPlantUmlDiagram> _pages = [];

    /// <summary>Where each page after the first one starts.</summary>
    private readonly List<PlantUmlLocation> _starts = [];

    /// <summary>
    ///     Gets the pages from top to bottom.
    /// </summary>
    public IReadOnlyList<IPlantUmlDiagram> Pages => _pages;

    /// <inheritdoc/>
    public string? Title => _pages[0].Title;

    /// <inheritdoc/>
    public int NodeCount => _pages.Sum(p => p.NodeCount);

    /// <inheritdoc/>
    public int EdgeCount => _pages.Sum(p => p.EdgeCount);

    /// <inheritdoc/>
    public int SubgraphCount => _pages.Sum(p => p.SubgraphCount);

    /// <summary>
    ///     Reads the pages of a diagram.
    /// </summary>
    /// <param name="location">The location of the diagram.</param>
    /// <param name="limits">The limits of the call, which count for all pages together.</param>
    /// <param name="readPage">Reads the page from a start on, and finds the start of the next one, or null.</param>
    /// <returns>The pages, or the diagram itself when it has no <c>newpage</c>.</returns>
    /// <exception cref="PlantUmlException">Thrown when a page cannot be read, or a limit is exceeded.</exception>
    public static IPlantUmlDiagram Read(PlantUmlLocation location, PlantUmlLimits limits, Func<PageStart, (IPlantUmlDiagram Page, PageStart? Next)> readPage)
    {
        ArgumentNullException.ThrowIfNull(limits);
        ArgumentNullException.ThrowIfNull(readPage);
        var (page, next) = readPage(new PageStart(0, 0, location));
        if (next is null)
        {
            return page;
        }

        var diagram = new PagedDiagram { _pages = { page } };
        var (nodes, edges) = (page.NodeCount, page.EdgeCount);
        while (next is { } start)
        {
            (page, next) = readPage(start);
            (nodes, edges) = (nodes + page.NodeCount, edges + page.EdgeCount);
            if (nodes > limits.MaxNodes || edges > limits.MaxEdges)
            {
                throw new PlantUmlException(
                    PlantUmlDiagnosticCodes.LimitExceeded,
                    string.Create(CultureInfo.InvariantCulture, $"the pages up to this one have more than {limits.MaxNodes} elements and notes or {limits.MaxEdges} links"),
                    start.Location,
                    "draw some of the pages as a diagram of their own");
            }

            diagram._pages.Add(page);
            diagram._starts.Add(start.Location);
        }

        return diagram;
    }

    /// <inheritdoc/>
    public Scene Layout(DiagramRenderContext context) => ScenePages.Stack(LayoutPages(context));

    /// <inheritdoc/>
    public IReadOnlyList<Scene> LayoutPages(DiagramRenderContext context) => ScenePages.Fitting(_pages.Select(page => page.Layout(context)), _starts);
}

/// <summary>
///     The context of one layout, handed to <see cref="IPlantUmlDiagram.Layout"/>.
/// </summary>
/// <param name="Limits">The limits of the call.</param>
/// <param name="Text">The text layout of the call.</param>
/// <param name="CancellationToken">The token that stops the work.</param>
internal sealed record DiagramRenderContext(
    PlantUmlLimits Limits,
    TextLayout Text,
    CancellationToken CancellationToken)
{
    /// <summary>
    ///     Gets how deep the diagram is nested in the texts of others; 0 for the one that is drawn.
    /// </summary>
    public int Depth { get; init; }

    /// <summary>
    ///     Gets the work of the picture so far, which the diagrams in its texts share.
    /// </summary>
    public LayoutWork Work { get; init; } = new();
}

/// <summary>
///     What a picture has used of its limits: its diagram and all the ones in its texts. One picture is drawn on one
///     thread.
/// </summary>
internal sealed class LayoutWork
{
    /// <summary>
    ///     Gets or sets the units of work.
    /// </summary>
    public long Used { get; set; }

    /// <summary>
    ///     Gets or sets the number of nodes.
    /// </summary>
    public int Nodes { get; set; }

    /// <summary>
    ///     Gets or sets the number of edges.
    /// </summary>
    public int Edges { get; set; }
}

/// <summary>
///     The registry of the diagram parsers: which subsystem parses which supported diagram type.
/// </summary>
/// <remarks>
///     <para>
///         The registry is the one place a new diagram type is wired in. The class is stateless and safe for concurrent
///         use.
///     </para>
/// </remarks>
internal static class DiagramRegistry
{
    /// <summary>
    ///     Parses the diagram of a detected type.
    /// </summary>
    /// <param name="detected">The detected type.</param>
    /// <param name="source">The preprocessed text.</param>
    /// <param name="limits">The limits of the call.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The parsed diagram.</returns>
    /// <exception cref="PlantUmlException">Thrown when the type is not drawn or the diagram does not follow its syntax.</exception>
    public static IPlantUmlDiagram Parse(DetectedDiagram detected, PreprocessedSource source, PlantUmlLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(detected);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(limits);
        return detected.DiagramType switch
        {
            "sequence" => SequenceParser.Parse(source, detected, limits, cancellationToken),
            "activity" => ActivityParser.Parse(source, detected, limits, cancellationToken),
            "class" or "object" => ClassParser.Parse(source, detected, limits, cancellationToken),
            "state" => StateParser.Parse(source, detected, limits, cancellationToken),
            "usecase" or "component" or "deployment" => DescriptionParser.Parse(source, detected, limits, cancellationToken),
            _ => throw new PlantUmlException(
                PlantUmlDiagnosticCodes.DiagramUnsupported,
                $"'{detected.DiagramType}' diagrams are not drawn by this version",
                detected.Location,
                DiagramDetector.UnsupportedHint(detected)),
        };
    }
}

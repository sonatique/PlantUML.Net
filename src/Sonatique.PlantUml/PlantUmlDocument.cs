using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml;

/// <summary>
///     A parsed PlantUML diagram: the validated result of reading PlantUML text, ready to be laid out.
/// </summary>
/// <remarks>
///     <para>
///         <b>Reading.</b> The first <c>@startuml</c> ... <c>@enduml</c> block of the text is the diagram (a text without
///         an <c>@start</c> tag is one diagram, as PlantUML reads a piped text). It is preprocessed (comments, continued
///         lines, and the supported subset of the preprocessor: <c>!define</c>, <c>!undef</c> and <c>!$variable</c>),
///         its diagram type is detected as PlantUML detects it, and the diagram is parsed. Reading is fail-fast and
///         fail-closed: text that holds no diagram, a type that is not drawn, or a statement that cannot be read or
///         drawn throws a <see cref="PlantUmlException"/> with the line and column in the original text. Reading opens
///         no file and no connection.
///     </para>
///     <para>
///         <b>Thread safety.</b> A document is immutable and safe for concurrent use: it can be laid out from
///         several threads at once and every call returns a new scene.
///     </para>
/// </remarks>
internal sealed class PlantUmlDocument
{
    /// <summary>The limits the document was read with, which bound its layout too.</summary>
    private readonly PlantUmlLimits _limits;

    /// <summary>
    ///     Initializes a document.
    /// </summary>
    /// <param name="diagramType">The detected diagram type.</param>
    /// <param name="diagram">The parsed diagram.</param>
    /// <param name="limits">The limits of the call.</param>
    private PlantUmlDocument(string diagramType, IPlantUmlDiagram diagram, PlantUmlLimits limits)
    {
        DiagramType = diagramType;
        Diagram = diagram;
        _limits = limits;
    }

    /// <summary>
    ///     Gets the diagram type: <c>sequence</c>, <c>activity</c>, <c>class</c>, <c>object</c>, <c>state</c>, <c>usecase</c>,
    ///     <c>component</c> or <c>deployment</c>.
    /// </summary>
    public string DiagramType { get; }

    /// <summary>
    ///     Gets the title of the diagram (its <c>title</c> statement, the lines of a multi-line title joined with line
    ///     feeds, a doubled backslash as the one that is drawn), or <see langword="null"/> when it has none.
    /// </summary>
    public string? Title => Diagram.Title?.Replace("\\\\", "\\", StringComparison.Ordinal);

    /// <summary>
    ///     Gets the number of nodes of the diagram (the participants of a sequence diagram).
    /// </summary>
    public int NodeCount => Diagram.NodeCount;

    /// <summary>
    ///     Gets the number of edges of the diagram (the messages of a sequence diagram).
    /// </summary>
    public int EdgeCount => Diagram.EdgeCount;

    /// <summary>
    ///     Gets the number of subgraphs of the diagram (the boxes of a sequence diagram).
    /// </summary>
    public int SubgraphCount => Diagram.SubgraphCount;

    /// <summary>
    ///     Gets the parsed diagram.
    /// </summary>
    internal IPlantUmlDiagram Diagram { get; }

    /// <summary>
    ///     Parses PlantUML text.
    /// </summary>
    /// <remarks>
    ///     Parsing is deterministic and does not depend on the culture or the current directory.
    /// </remarks>
    /// <param name="text">The diagram text. Must not be null.</param>
    /// <param name="limits">The limits; <see langword="null"/> uses the defaults.</param>
    /// <param name="cancellationToken">A token that stops the reading.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="PlantUmlException">Thrown when the text holds no diagram that can be drawn, or exceeds a limit.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    public static PlantUmlDocument Parse(string text, PlantUmlLimits? limits = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        limits ??= PlantUmlLimits.Default;

        // The pipeline of PlantUML's reading: frame and preprocess, detect the type, then parse it
        var source = Preprocessor.Run(text, limits, cancellationToken);
        var detected = DiagramDetector.Detect(source, cancellationToken);
        try
        {
            return Read(detected);
        }
        catch (PlantUmlException reason) when (reason.NextKindMayDraw)
        {
            foreach (var next in DiagramDetector.DetectNext(source, cancellationToken))
            {
                try
                {
                    return Read(next);
                }
                catch (PlantUmlException)
                {
                    // The reason of the first kind is the one to give when no other draws the text
                }
            }

            throw;
        }

        PlantUmlDocument Read(DetectedDiagram kind) =>
            new(kind.DiagramType, DiagramRegistry.Parse(kind, source, limits, cancellationToken), limits);
    }

    /// <summary>
    ///     Lays the diagram out and returns its scene.
    /// </summary>
    /// <remarks>
    ///     The result is the same for every call and on every machine, because text is measured with a table of widths.
    /// </remarks>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The scene, whose view box is the natural size.</returns>
    /// <exception cref="PlantUmlException">Thrown when a limit is exceeded, a text uses markup that is not supported, or the layout fails.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    internal Scene LayoutScene(CancellationToken cancellationToken = default) => ScenePages.Stack(LayoutPages(cancellationToken));

    /// <summary>
    ///     Lays the diagram out and returns the scene of each page.
    /// </summary>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The pages from top to bottom.</returns>
    /// <exception cref="PlantUmlException">Thrown as by <see cref="LayoutScene"/>.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    internal IReadOnlyList<Scene> LayoutPages(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Diagram.LayoutPages(new DiagramRenderContext(_limits, new TextLayout(), cancellationToken));
    }
}

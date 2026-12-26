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
///         its diagram type is detected as PlantUML detects it, and a supported diagram is parsed. Reading is fail-fast
///         and fail-closed: text that holds no diagram, an unknown <c>@start</c> tag, or a statement the diagram cannot
///         read throws a <see cref="PlantUmlSyntaxException"/> with the line and column in the original text, a
///         stable code and a hint; text longer than <see cref="PlantUmlLimits.MaxTextSize"/> allows is an
///         <see cref="InvalidDataException"/>. Reading opens no file and no connection.
///     </para>
///     <para>
///         <b>Diagram types.</b> Every diagram type that PlantUML knows is recognized (<see cref="DiagramType"/>), but
///         only the supported ones are drawn (<see cref="IsSupported"/>). Any other known type is read without error;
///         laying it out reports the unsupported feature
///         <see cref="PlantUmlDiagnosticCodes.DiagramUnsupported"/> and gives an empty, transparent scene of 20 by 20
///         (twice PlantUML's document margin), or throws <see cref="PlantUmlUnsupportedFeatureException"/> in
///         strict mode.
///     </para>
///     <para>
///         <b>Thread safety.</b> A document is immutable and safe for concurrent use: it can be laid out from
///         several threads at once and every call returns a new scene.
///     </para>
/// </remarks>
internal sealed partial class PlantUmlDocument
{
    /// <summary>
    ///     Initializes a document from its preprocessed text and its detected type.
    /// </summary>
    /// <param name="source">The preprocessed text.</param>
    /// <param name="detected">The detected diagram type.</param>
    /// <param name="diagram">The parsed diagram of a supported type, or null for a type that is not drawn.</param>
    private PlantUmlDocument(PreprocessedSource source, DetectedDiagram detected, IPlantUmlDiagram? diagram)
    {
        Source = source;
        Detected = detected;
        Diagram = diagram;
    }

    /// <summary>
    ///     Gets the diagram type: <c>sequence</c>, <c>activity</c>, <c>class</c>, <c>object</c>, <c>state</c>, <c>usecase</c>,
    ///     <c>component</c>, <c>deployment</c>, or the name of another PlantUML type such as
    ///     <c>timing</c>, <c>activity-legacy</c>, <c>mindmap</c>, <c>gantt</c>, <c>wbs</c>, <c>json</c>, <c>yaml</c> or
    ///     <c>salt</c>.
    /// </summary>
    public string DiagramType => Detected.DiagramType;

    /// <summary>
    ///     Gets a value indicating whether this version draws the diagram type; when it does not, the layout reports
    ///     <see cref="PlantUmlDiagnosticCodes.DiagramUnsupported"/> and draws nothing.
    /// </summary>
    public bool IsSupported => Detected.IsSupported;

    /// <summary>
    ///     Gets the title of the diagram (its <c>title</c> statement, the lines of a multi-line title joined with line
    ///     feeds), or <see langword="null"/> when it has none or its type is not supported.
    /// </summary>
    public string? Title => Diagram?.Title;

    /// <summary>
    ///     Gets the number of nodes of the diagram (the participants of a sequence diagram); zero for a type that is not
    ///     supported.
    /// </summary>
    public int NodeCount => Diagram?.NodeCount ?? 0;

    /// <summary>
    ///     Gets the number of edges of the diagram (the messages of a sequence diagram); zero for a type that is not
    ///     supported.
    /// </summary>
    public int EdgeCount => Diagram?.EdgeCount ?? 0;

    /// <summary>
    ///     Gets the number of subgraphs of the diagram (the boxes of a sequence diagram); zero for a type that is not
    ///     supported or has none.
    /// </summary>
    public int SubgraphCount => Diagram?.SubgraphCount ?? 0;

    /// <summary>
    ///     Gets the preprocessed text (consumed by every layout).
    /// </summary>
    internal PreprocessedSource Source { get; }

    /// <summary>
    ///     Gets the detected diagram type.
    /// </summary>
    internal DetectedDiagram Detected { get; }

    /// <summary>
    ///     Gets the parsed diagram of a supported type, or null.
    /// </summary>
    internal IPlantUmlDiagram? Diagram { get; }

    /// <summary>
    ///     Parses PlantUML text.
    /// </summary>
    /// <remarks>
    ///     Parsing is deterministic and does not depend on the culture or the current directory.
    /// </remarks>
    /// <param name="text">The diagram text. Must not be null.</param>
    /// <param name="limits">The limits; <see langword="null"/> uses the defaults.</param>
    /// <returns>The parsed document.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="PlantUmlSyntaxException">Thrown, located, when the text holds no diagram, its tag is unknown, a structural limit is exceeded, it includes a file, or a statement cannot be read.</exception>
    /// <exception cref="InvalidDataException">Thrown when the text is longer than <see cref="PlantUmlLimits.MaxTextSize"/> allows.</exception>
    public static PlantUmlDocument Parse(string text, PlantUmlLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        limits ??= PlantUmlLimits.Default;

        // The pipeline of PlantUML's reading: frame and preprocess, detect the type, then parse a supported type
        var source = Preprocessor.Run(text, null, limits);
        var detected = DiagramDetector.Detect(source);
        var diagram = detected.IsSupported ? DiagramRegistry.Parse(detected, source, limits) : null;
        return new PlantUmlDocument(source, detected, diagram);
    }
}

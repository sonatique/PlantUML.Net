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
    CancellationToken CancellationToken);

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

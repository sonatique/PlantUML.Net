using Sonatique.PlantUml.Scenegraph;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml;

/// <content>
///     The layout of the document and the pipeline behind it.
/// </content>
/// <remarks>
///     Pipeline of one call: the reports found while reading are recorded first; the diagram of a supported type is laid
///     out into a scene by its subsystem (<see cref="IPlantUmlDiagram.Layout"/>), whose view box is the natural size; a
///     type that is not drawn reports <see cref="PlantUmlDiagnosticCodes.DiagramUnsupported"/> and gets an empty,
///     transparent scene of 20 by 20. The reports of the call are buffered and delivered once, on the calling thread,
///     after the work.
/// </remarks>
internal sealed partial class PlantUmlDocument
{
    /// <summary>The side of the empty picture of a type that is not drawn: twice PlantUML's document margin of 10.</summary>
    internal const int UnsupportedDiagramSize = 20;

    /// <summary>
    ///     Lays the diagram out and returns its scene.
    /// </summary>
    /// <remarks>
    ///     The result is the same for every call and on every machine, because text is measured with a table of widths.
    ///     The reports are delivered exactly once. After a failure the reports recorded before it are still delivered, but
    ///     a failing handler cannot hide the failure; after success a failing handler propagates.
    /// </remarks>
    /// <param name="options">Optional options; <see langword="null"/> uses the defaults.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The scene, whose view box is the natural size.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled before or during the work.</exception>
    /// <exception cref="PlantUmlRenderException">Thrown, located, when a limit is exceeded or the layout fails.</exception>
    /// <exception cref="PlantUmlUnsupportedFeatureException">Thrown when <see cref="PlantUmlRenderOptions.ThrowOnUnsupportedFeature"/> is set and the diagram uses an unsupported feature (or its type is not drawn).</exception>
    internal Scene LayoutScene(PlantUmlRenderOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new PlantUmlRenderOptions();
        cancellationToken.ThrowIfCancellationRequested();
        var sink = new PlantUmlReportSink(options.Limits.MaxDiagnostics, options.ThrowOnUnsupportedFeature);
        Scene scene;
        try
        {
            scene = BuildScene(new DiagramRenderContext(options, sink, new TextLayout(), cancellationToken));
        }
        catch
        {
            sink.DeliverIgnoringHandlerFailures(options.WarningHandler, options.UnsupportedFeatureHandler);
            throw;
        }

        sink.Deliver(options.WarningHandler, options.UnsupportedFeatureHandler);
        return scene;
    }

    /// <summary>
    ///     Builds the scene of the call: the reports found while reading, then the layout of a supported diagram, or the
    ///     empty scene of a type that is not drawn after its report.
    /// </summary>
    /// <remarks>
    ///     The layout is fail-closed: an exception that the layout does not document (a defect) becomes a
    ///     <see cref="PlantUmlRenderException"/> with the code <see cref="PlantUmlDiagnosticCodes.RenderFailed"/>, located at
    ///     the construct the type was detected by, with the original exception as its inner exception. Cancellation, limit
    ///     and unsupported-feature failures pass unchanged.
    /// </remarks>
    /// <param name="context">The context of the call.</param>
    /// <returns>The scene.</returns>
    /// <exception cref="PlantUmlRenderException">Thrown, located, when a limit is exceeded or the layout fails.</exception>
    private Scene BuildScene(DiagramRenderContext context)
    {
        // The reports of reading come first: the preprocessor's, then the parser's, each in text order (strict mode
        // throws at the first unsupported one)
        foreach (var report in Source.Reports.Concat(Diagram?.Reports ?? []))
        {
            report.Replay(context.Sink);
        }

        if (Diagram is not null)
        {
            try
            {
                return Diagram.Layout(context);
            }
            catch (Exception ex) when (IsLayoutDefect(ex))
            {
                throw new PlantUmlRenderException(
                    PlantUmlDiagnosticCodes.RenderFailed,
                    $"the layout failed unexpectedly ({ex.GetType().Name}: {ex.Message})",
                    Detected.Location,
                    "simplify the construct the diagram fails at, and report the diagram at https://github.com/sonatique/PlantUML.Net/issues",
                    ex);
            }
        }

        // A known type that is not drawn: one report (strict mode throws here) and nothing to draw
        context.Sink.Unsupported(
            PlantUmlDiagnosticCodes.DiagramUnsupported,
            $"'{Detected.DiagramType}' diagrams are not drawn by this version; the picture is empty",
            Detected.Location,
            DiagramDetector.UnsupportedHint(Detected));
        return new Scene(new SceneRect(0, 0, UnsupportedDiagramSize, UnsupportedDiagramSize), []);
    }

    /// <summary>
    ///     Decides whether an exception that escaped the layout is a defect to report as a located render failure: one of
    ///     the runtime's programming-error exceptions, never the documented failures
    ///     (<see cref="PlantUmlRenderException"/>, <see cref="PlantUmlUnsupportedFeatureException"/>) nor
    ///     <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="ex">The exception.</param>
    /// <returns>True when the exception is a defect of the layout.</returns>
    internal static bool IsLayoutDefect(Exception ex) =>
        ex is NullReferenceException
            or IndexOutOfRangeException
            or KeyNotFoundException
            or InvalidCastException
            or ArgumentException
            or ArithmeticException
            or (InvalidOperationException and not PlantUmlRenderException and not ObjectDisposedException);
}

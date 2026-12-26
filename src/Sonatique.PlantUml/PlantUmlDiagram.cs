using Sonatique.PlantUml.Scenegraph;

namespace Sonatique.PlantUml;

/// <summary>
///     Draws PlantUML diagrams.
/// </summary>
public static class PlantUmlDiagram
{
    /// <summary>
    ///     Draws a diagram as SVG.
    /// </summary>
    /// <remarks>
    ///     Sequence, activity (the new syntax), class, object, state, use case, component and deployment diagrams are
    ///     drawn. A diagram is drawn as a whole or not at all: one that cannot be read, that uses something this library
    ///     does not draw, or that is too large, ends in a <see cref="PlantUmlException"/> that says why and where. Only
    ///     some details of the look are passed over, such as shadows or a <c>skinparam</c> that this library does not
    ///     know. The drawing does not depend on the culture, the machine or the installed fonts, and several threads can
    ///     draw at once. Nothing opens a file or a connection.
    /// </remarks>
    /// <param name="source">The PlantUML text.</param>
    /// <param name="cancellationToken">A token that stops the work, from the reading of the text to the writing of the SVG.</param>
    /// <returns>
    ///     The SVG document as text, without an XML declaration: the diagram at its natural size, times its own
    ///     <c>scale</c>, over its own background. It holds no script and no reference to anything outside it.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="PlantUmlException">Thrown when the diagram cannot be drawn.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    public static string ToSvg(string source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        return WrapDefects(() =>
        {
            var document = PlantUmlDocument.Parse(source, cancellationToken: cancellationToken);
            return SceneSvgWriter.Write(document.LayoutScene(cancellationToken), document.Title, cancellationToken);
        });
    }

    /// <summary>
    ///     Draws, and turns an exception that says nothing about the diagram into the one kind a caller has to show.
    /// </summary>
    /// <param name="draw">The work.</param>
    /// <returns>What the work returns.</returns>
    /// <exception cref="PlantUmlException">Thrown by the work, or around another exception of the work.</exception>
    internal static string WrapDefects(Func<string> draw)
    {
        try
        {
            return draw();
        }
        catch (Exception ex) when (ex is not (PlantUmlException or OperationCanceledException))
        {
            // A defect of this library: the caller shows one kind of exception, and the inner one tells it apart
            throw new PlantUmlException(
                PlantUmlDiagnosticCodes.RenderFailed,
                $"the drawing failed unexpectedly ({ex.GetType().Name}: {ex.Message}); report the diagram at https://github.com/sonatique/PlantUML.Net/issues",
                default,
                innerException: ex);
        }
    }
}

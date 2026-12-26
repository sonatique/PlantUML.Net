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
    ///     drawn. A diagram that cannot be read or laid out, that uses something this library does not support, or that is
    ///     too large, ends in an exception. The drawing does not
    ///     depend on the culture, the machine or the installed fonts, and several threads can draw at once. Nothing opens a
    ///     file or a connection.
    /// </remarks>
    /// <param name="source">The PlantUML text.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>
    ///     The SVG document as text, without an XML declaration: the diagram at its natural size, times its own
    ///     <c>scale</c>, over its own background. It holds no script and no reference to anything outside it.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is canceled.</exception>
    public static string ToSvg(string source, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        var document = PlantUmlDocument.Parse(source);
        var scene = document.LayoutScene(new PlantUmlRenderOptions { ThrowOnUnsupportedFeature = true }, cancellationToken);
        return SceneSvgWriter.Write(scene, document.Title, cancellationToken);
    }
}

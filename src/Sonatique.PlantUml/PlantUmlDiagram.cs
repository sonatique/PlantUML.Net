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
    ///     draw at once. Nothing opens a file or a connection: a text that includes a file is refused. The function with the
    ///     same name that takes an <c>include</c> gets the files from its caller.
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
        return Draw(source, null, cancellationToken);
    }

    /// <summary>
    ///     Draws a diagram as SVG, with the files that its <c>!include</c> and <c>!includesub</c> lines name.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The library opens no file. It asks <paramref name="include"/> for the text of each one, and draws as
    ///         <see cref="ToSvg(string, CancellationToken)"/> does.
    ///     </para>
    ///     <para>
    ///         <b>The name is written by the author of the diagram, so treat it as input from a stranger.</b> It is a path
    ///         relative to the folder of the diagram, also for a file that another file includes: an
    ///         <c>!include ../b.puml</c> in <c>sub/a.puml</c> asks for <c>b.puml</c>. It has <c>/</c> between the folders,
    ///         and no <c>.</c> as a folder. A <c>..</c> stands only at its start, and then the file is outside the folder of
    ///         the diagram: return null for a name that starts with <c>../</c>, unless the author may read what is there.
    ///         Compare with <see cref="StringComparison.Ordinal"/>: a comparison by the rules of a language does not find the
    ///         <c>../</c> before some characters. A link in the folder can lead out of it too; the library cannot see that.
    ///     </para>
    ///     <para>
    ///         <b>The author can read each file that the function gives</b>, whatever it is: its text stands in the drawing, or
    ///         in the message of a refusal. So give the files of a folder that holds nothing else.
    ///     </para>
    ///     <para>
    ///         Never asked for, but refused, are an address, a path from the root, a drive, a name with a <c>:</c>, a control
    ///         character or a character for private use, one that starts with <c>~</c>, one in <c>&lt;&gt;</c> or <c>[]</c>, a
    ///         device of Windows such as <c>NUL</c>, a part of a path that ends with a blank or a full stop, and more than
    ///         1,000 characters. All others can come: a name can have <c>*</c>, <c>?</c>, <c>|</c>, <c>"</c> and <c>%</c>, and
    ///         characters that nobody sees or that turn the direction of the writing, such as U+200B and U+202E. So do not
    ///         search with it, escape it before it becomes a part of an address or a command, and take care where you show it.
    ///     </para>
    ///     <para>
    ///         <b>Each name is asked for once in a call</b>, one after the other on the thread of the call, and at most 100
    ///         names. Large and small letters make two names. The names that the function got are the files that the result
    ///         depends on, also one that was not there: who keeps a drawing compares their texts to see whether it is still
    ///         good. The diagram and all its files have at most 200,000 characters together.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     This function gives each file in one folder and in those below it, whatever it is, and follows the links there,
    ///     also out of the folder. So choose a folder that holds nothing else, and no link that you do not know. It reads
    ///     UTF-8, or what a byte order mark says, and gives no file of more than 200,000 characters. Call it with
    ///     <c>PlantUmlDiagram.ToSvg(source, name =&gt; ReadInFolder(folder, name))</c>.
    ///     <code>
    ///     static string? ReadInFolder(string folder, string? name)
    ///     {
    ///         if (name is null || name.StartsWith("../", StringComparison.Ordinal))
    ///         {
    ///             return null;
    ///         }
    ///
    ///         // The folder ends with a separator, so that "docs" does not stand for "docs-old" too
    ///         var root = Path.GetFullPath(folder);
    ///         root = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
    ///         var path = Path.GetFullPath(Path.Join(root, name));
    ///         if (!path.StartsWith(root, StringComparison.Ordinal) || !File.Exists(path))
    ///         {
    ///             return null;
    ///         }
    ///
    ///         // One character more than a diagram and its files can have: some files, such as a device, never end
    ///         using var file = File.OpenText(path);
    ///         var text = new char[200_001];
    ///         var length = file.ReadBlock(text);
    ///         return length &lt; text.Length ? new string(text, 0, length) : null;
    ///     }
    ///     </code>
    /// </example>
    /// <param name="source">The PlantUML text.</param>
    /// <param name="include">
    ///     Gets the name of a file and returns its text, or null when there is no such file or it may not be read, which
    ///     refuses the diagram. It may draw another diagram. It has to watch <paramref name="cancellationToken"/> itself.
    /// </param>
    /// <param name="cancellationToken">A token that stops the work, from the reading of the text to the writing of the SVG.</param>
    /// <returns>The SVG document as text, as <see cref="ToSvg(string, CancellationToken)"/> returns it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> or <paramref name="include"/> is null.</exception>
    /// <exception cref="PlantUmlException">
    ///     Thrown when the diagram cannot be drawn, or a file is not there. When <paramref name="include"/> throws, its
    ///     exception is the inner one, and the message says only that the file cannot be read: that of the inner one can hold
    ///     a path of the computer. The place is always one in <paramref name="source"/>: for a reason in a file it is that of
    ///     the <c>!include</c>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when the token is canceled, also when <paramref name="include"/> then ends in another way, or by
    ///     <paramref name="include"/>.
    /// </exception>
    public static string ToSvg(string source, Func<string, string?> include, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(include);
        return Draw(source, include, cancellationToken);
    }

    /// <summary>
    ///     Draws a text.
    /// </summary>
    /// <param name="source">The text.</param>
    /// <param name="include">Gives the files, or null when every include is refused.</param>
    /// <param name="cancellationToken">A token that stops the work.</param>
    /// <returns>The SVG document.</returns>
    private static string Draw(string source, Func<string, string?>? include, CancellationToken cancellationToken) => WrapDefects(() =>
    {
        var document = PlantUmlDocument.Parse(source, cancellationToken: cancellationToken, include: include);
        return SceneSvgWriter.Write(document.LayoutScene(cancellationToken), document.Title, cancellationToken);
    });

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

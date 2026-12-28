using System.Globalization;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml;

/// <summary>
///     A position in PlantUML diagram text, used to point an exception at the construct it describes.
/// </summary>
/// <remarks>
///     <para>
///         The position is always one in the <b>original</b> text as the caller supplied it, including the lines before
///         <c>@startuml</c>, the comment lines and the preprocessor directives, so an author can go straight to the
///         character in an editor even though the preprocessor removes those parts before the diagram is parsed.
///     </para>
///     <para>
///         Lines and columns are one-based. A column counts UTF-16 code units and a tab counts as one column, so
///         locations are deterministic and independent of the platform and of editor tab width. A line ends at
///         <c>\n</c>, at <c>\r\n</c> or at a lone <c>\r</c> (the three line endings PlantUML accepts).
///     </para>
///     <para>
///         <c>default(PlantUmlLocation)</c> has <see cref="Line"/> equal to zero and means "unknown".
///     </para>
///     <para>
///         A place is no identity: a loop or a procedure makes many statements of one line, and the lines of the statements
///         have no order then. What needs an order or an identity takes the index of the statement.
///     </para>
/// </remarks>
/// <param name="Line">The one-based line number, or zero when the position is unknown.</param>
/// <param name="Column">The one-based column number in UTF-16 code units, or zero when the position is unknown.</param>
internal readonly record struct PlantUmlLocation(int Line, int Column)
{
    /// <summary>
    ///     Gets the place in the included file that has the construct, or null when the original text has it. The line and
    ///     the column are then those of the <c>!include</c> in the original text.
    /// </summary>
    public FilePlace? InFile { get; init; }

    /// <summary>
    ///     Gets the line in words, for the message of a mistake at another place: <c>line 5</c>,
    ///     <c>line 3 of 'parts/a.puml'</c>, or <c>line 5 of the diagram</c> when the mistake is in a file, so that nobody looks
    ///     for the line there.
    /// </summary>
    /// <param name="mistake">The place of the mistake.</param>
    /// <returns>The words.</returns>
    public string NameFor(PlantUmlLocation mistake) => InFile is { } place
        ? string.Create(CultureInfo.InvariantCulture, $"line {place.Line} of '{DiagramDetector.Shorten(place.Name)}'")
        : string.Create(CultureInfo.InvariantCulture, $"line {Line}{(mistake.InFile is null ? null : " of the diagram")}");
}

/// <summary>
///     A position in an included file.
/// </summary>
/// <param name="Name">The name of the file.</param>
/// <param name="Line">The one-based line number.</param>
/// <param name="Column">The one-based column number in UTF-16 code units.</param>
internal sealed record FilePlace(string Name, int Line, int Column);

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
/// </remarks>
/// <param name="Line">The one-based line number, or zero when the position is unknown.</param>
/// <param name="Column">The one-based column number in UTF-16 code units, or zero when the position is unknown.</param>
internal readonly record struct PlantUmlLocation(int Line, int Column);

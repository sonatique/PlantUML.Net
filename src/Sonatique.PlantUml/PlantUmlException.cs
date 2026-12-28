using System.Globalization;
using Sonatique.PlantUml.Preprocessing;
using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml;

/// <summary>
///     A diagram that cannot be drawn. The message is the reason, in words that can be shown to a reader.
/// </summary>
/// <remarks>
///     The text is not PlantUML, it uses something this library does not draw, or it is too large. The place is one in
///     the text that was given, the lines before <c>@startuml</c> and the comments included. For a reason in an included
///     file it is that of the <c>!include</c>, and the message starts with the file and the place in it. An inner exception
///     is that of the caller's function for the files, or it means a defect of this library. The message then says that the
///     file cannot be read, without the words of the inner one, which can hold a path; or it asks to report the defect.
/// </remarks>
public sealed class PlantUmlException : Exception
{
    /// <summary>
    ///     Initializes the exception.
    /// </summary>
    /// <param name="code">The <c>plantuml-*</c> code (<see cref="PlantUmlDiagnosticCodes"/>).</param>
    /// <param name="reason">The reason, without its place.</param>
    /// <param name="location">The place of the reason, or <c>default</c> when it has none.</param>
    /// <param name="hint">The suggested fix, or null.</param>
    /// <param name="innerException">What ended the drawing: an exception of the caller's function for the files, or a defect; or null.</param>
    internal PlantUmlException(string code, string reason, PlantUmlLocation location, string? hint = null, Exception? innerException = null)
        : base(PlaceInFile(location) + LineMarks.Shown(NestedDiagrams.Shown(reason)), innerException)
    {
        Code = code;
        Reason = reason;
        Location = location;
        Line = location.Line;
        Column = location.Column;
        Hint = hint;
    }

    /// <summary>
    ///     Gets the line of the reason, counted from 1, or 0 when the reason has no place in the text.
    /// </summary>
    public int Line { get; }

    /// <summary>
    ///     Gets the column of the reason, counted from 1 in UTF-16 code units, or 0 when the reason has no place in the
    ///     text.
    /// </summary>
    public int Column { get; }

    /// <summary>
    ///     Gets the <c>plantuml-*</c> code of the reason.
    /// </summary>
    internal string Code { get; }

    /// <summary>
    ///     Gets the reason without its place.
    /// </summary>
    internal string Reason { get; }

    /// <summary>
    ///     Gets the place of the reason with that in an included file, for a message that names it again.
    /// </summary>
    internal PlantUmlLocation Location { get; }

    /// <summary>
    ///     Gets the suggested fix, or null.
    /// </summary>
    internal string? Hint { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether the reason is a name that this kind of diagram cannot read. PlantUML then
    ///     tries its next kind, and so does <see cref="PlantUmlDocument.Parse"/>.
    /// </summary>
    internal bool NextKindMayDraw { get; set; }

    /// <summary>
    ///     Gets the start of the message of a reason in an included file.
    /// </summary>
    /// <param name="location">The place of the reason.</param>
    /// <returns>The file and the place in it, or nothing for a place in the text that was given.</returns>
    private static string PlaceInFile(PlantUmlLocation location) => location.InFile is { } place
        ? string.Create(CultureInfo.InvariantCulture, $"in '{DiagramDetector.Shorten(place.Name)}', line {place.Line}, column {place.Column}: ")
        : string.Empty;
}

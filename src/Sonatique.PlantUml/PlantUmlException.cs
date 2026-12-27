using Sonatique.PlantUml.Syntax;

namespace Sonatique.PlantUml;

/// <summary>
///     A diagram that cannot be drawn. The message is the reason, in words that can be shown to a reader.
/// </summary>
/// <remarks>
///     The text is not PlantUML, it uses something this library does not draw, or it is too large. The place is one in
///     the text that was given, the lines before <c>@startuml</c> and the comments included. An inner exception means a
///     defect of this library.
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
    /// <param name="innerException">The defect that ended the drawing, or null.</param>
    internal PlantUmlException(string code, string reason, PlantUmlLocation location, string? hint = null, Exception? innerException = null)
        : base(NestedDiagrams.Shown(reason), innerException)
    {
        Code = code;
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
    ///     Gets the suggested fix, or null.
    /// </summary>
    internal string? Hint { get; }

    /// <summary>
    ///     Gets or sets a value indicating whether the reason is a name that this kind of diagram cannot read. PlantUML then
    ///     tries its next kind, and so does <see cref="PlantUmlDocument.Parse"/>.
    /// </summary>
    internal bool NextKindMayDraw { get; set; }
}

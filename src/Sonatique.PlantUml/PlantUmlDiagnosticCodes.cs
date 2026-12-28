namespace Sonatique.PlantUml;

/// <summary>
///     The stable <c>plantuml-*</c> codes of the reasons a <see cref="PlantUmlException"/> gives.
/// </summary>
/// <remarks>
///     A code tells the kinds of reasons apart without parsing the message, which is written for a reader and may change.
/// </remarks>
internal static class PlantUmlDiagnosticCodes
{
    /// <summary>
    ///     The text holds no diagram, or a statement does not follow the syntax of its diagram type.
    /// </summary>
    public const string SyntaxError = "plantuml-syntax-error";

    /// <summary>
    ///     The text starts a diagram with an <c>@start</c> tag that PlantUML does not define; the hint names the nearest
    ///     known tag.
    /// </summary>
    public const string UnknownDiagram = "plantuml-unknown-diagram";

    /// <summary>
    ///     A resource limit of <see cref="PlantUmlLimits"/> is exceeded while the text is read or the diagram is laid
    ///     out; the message says what was too much.
    /// </summary>
    public const string LimitExceeded = "plantuml-limit-exceeded";

    /// <summary>
    ///     The diagram was read, but it cannot be laid out or its drawing has a size that cannot be written; with an
    ///     inner exception, the library has a defect.
    /// </summary>
    public const string RenderFailed = "plantuml-render-failed";

    /// <summary>
    ///     The diagram type is a known PlantUML type that this version does not draw.
    /// </summary>
    public const string DiagramUnsupported = "plantuml-diagram-unsupported";

    /// <summary>
    ///     The text holds more than one <c>@start</c> ... <c>@end</c> block.
    /// </summary>
    public const string MultipleDiagrams = "plantuml-multiple-diagrams";

    /// <summary>
    ///     A built-in function of the preprocessor whose result is not that of the text alone (<c>%date()</c>, ...).
    /// </summary>
    public const string PreprocessorUnsupported = "plantuml-preprocessor-unsupported";

    /// <summary>
    ///     The text includes a file that cannot be read: the caller gives no files or not this one, or its name is none
    ///     that the caller is asked for.
    /// </summary>
    public const string IncludeUnsupported = "plantuml-include-unsupported";

    /// <summary>
    ///     A <c>!theme</c> directive.
    /// </summary>
    public const string ThemeUnsupported = "plantuml-theme-unsupported";

    /// <summary>
    ///     A <c>&lt;style&gt;</c> block.
    /// </summary>
    public const string StyleUnsupported = "plantuml-style-unsupported";

    /// <summary>
    ///     A statement that PlantUML defines and this version does not draw, for example <c>ref over</c> in a sequence
    ///     diagram.
    /// </summary>
    public const string StatementUnsupported = "plantuml-statement-unsupported";

    /// <summary>
    ///     Creole markup outside the supported subset (tables, images, sprites, icons, formulas).
    /// </summary>
    public const string MarkupUnsupported = "plantuml-markup-unsupported";
}
